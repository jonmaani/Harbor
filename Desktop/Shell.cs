using System.Reflection;
using XamlReader = System.Windows.Markup.XamlReader;
using System.Windows.Shell;

namespace Harbor;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        var app = new Application();
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml")!;
        app.Resources=(ResourceDictionary)XamlReader.Load(stream);
        app.DispatcherUnhandledException+=(_,e)=>{
            MessageBox.Show(e.Exception.Message,"Harbor", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled=true;
        };
        var window=new MainWindow(args);
        if(args.Contains("--offline-review") && args.Contains("--check-startup"))
        {
            Console.WriteLine(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory());
            return;
        }
        app.Run(window);
    }
}

internal sealed partial class MainWindow : Window
{
    readonly SettingsFile store = new(Path.Combine(AppContext.BaseDirectory,"settings.json"));
    readonly Engine engine = new(new ProcessRunner());
    readonly CancellationTokenSource lifetime = new();
    readonly PrivateUpdater updater;
    readonly TransferPanel live=new();
    readonly StackPanel body=Stack();
    readonly TextBlock notice=Text("");
    readonly Dictionary<string,Button> nav=new();
    readonly Dictionary<string,FrameworkElement> pages=new();
    readonly ScrollViewer scroll;
    readonly DispatcherTimer clock=new() {Interval=TimeSpan.FromMilliseconds(200)};
    readonly bool offline;
    TextBlock updateStatus=Text("",13,Muted);
    readonly TextBlock health=Text("",12,Muted);
    readonly TextBlock activityTitle=Text("Activity",20,Ink,true);
    Settings prefs;
    Binaries bins;
    string current = "";
    string updateMessage = "Check on next launch";
    Action? submit;
    bool closing;
    Task updating=Task.CompletedTask;
    public MainWindow(string[] args)
    {
        // WPF requires per-pixel alpha to be selected before creating the native window.
        WindowStyle=WindowStyle.None;
        AllowsTransparency=true;
        SourceInitialized+=(_,_)=>ApplyBackdrop();
        saveTint.Tick+=(_,_)=>{saveTint.Stop();Save();};
        offline=args.Contains("--offline-review");
        updater=new(Path.Combine(AppContext.BaseDirectory,"tools"),engine);
        string warning="";
        try { prefs=store.Load(); }
        catch(Exception ex)
        {
            prefs=new(); warning="Could not load settings. " + ex.Message;
            if (File.Exists(Path.Combine(AppContext.BaseDirectory,"settings.json")))
                File.Copy(Path.Combine(AppContext.BaseDirectory,"settings.json"),Path.Combine(AppContext.BaseDirectory,$"settings-{DateTime.Now.Ticks}.bak"));
        }
        Harbor.Language.Current=prefs.Language;
        Theme(prefs.DarkMode);
        bins=Resolve();
        Title="Harbor"; FontFamily=AppFont; FontSize=13.5; Foreground=ColorOf(Ink);
        Background=ColorOf(Paper); UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
        Width=Math.Min(SystemParameters.WorkArea.Width,1120); Height=Math.Min(SystemParameters.WorkArea.Height,810);
        MinWidth=760; MinHeight=540; if(offline && args.Contains("--compact")){Width=760;Height=540;} WindowStartupLocation=WindowStartupLocation.CenterScreen;
        TaskbarItemInfo=new();
        notice.Visibility=Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(notice, System.Windows.Automation.AutomationLiveSetting.Polite);
        scroll=Scroll(body);
        body.MaxWidth=1120;
        var pane=new DockPanel();
        var top=TopBar();
        DockPanel.SetDock(top,Dock.Top);DockPanel.SetDock(notice,Dock.Top);
        pane.Children.Add(top);pane.Children.Add(notice);DockPanel.SetDock(live,Dock.Bottom);
        pane.Children.Add(live);pane.Children.Add(scroll);
        ApplyAppearance();

        root.Children.Add(titleShade);
        root.Children.Add(pane);Content=root;
        root.Resources=ThemeResources;
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=64,GlassFrameThickness=new(0),ResizeBorderThickness=new(6),UseAeroCaptionButtons=false});
        var rim=new Border{IsHitTestVisible=false,BorderThickness=new(1),BorderBrush=(Brush)Application.Current.Resources["Rim"]};
        root.Children.Add(rim);
        void Corners()
        {
            bool full=WindowState==WindowState.Maximized;
            rim.CornerRadius=new(full?0:14);
            root.Clip=full?null:new RectangleGeometry(new Rect(root.RenderSize),14,14);
        }
        root.SizeChanged+=(_,_)=>Corners();
        StateChanged+=(_,_)=>{root.Margin=WindowState==WindowState.Maximized?new(8):new(0);Corners();};
        SizeChanged+=(_,_)=>{
            bool compact=ActualWidth<930;
            double margin=compact?22:40;
            body.Margin=new(margin,compact?10:20,margin,32);
            notice.Margin=new(margin,0,margin,4);
        };
        AddHandler(System.Windows.Controls.Primitives.ToggleButton.CheckedEvent,new RoutedEventHandler(Motion.SlideSwitch));
        AddHandler(System.Windows.Controls.Primitives.ToggleButton.UncheckedEvent,new RoutedEventHandler(Motion.SlideSwitch));
        AddHandler(Expander.ExpandedEvent,new RoutedEventHandler((_,e)=>{
            if(e.OriginalSource is Expander {Content:FrameworkElement content})Motion.Enter(content);
        }));
        BuildDownload();
        Navigate("Download");
        if(warning!="") Notify(warning,true);
        if(args.FirstOrDefault(x=>x.StartsWith("http",StringComparison.OrdinalIgnoreCase)) is string link)
        {
            url.Text=link;
            if(args.Contains("-a") || args.Contains("--audio")) SetMode("Audio");
        }
        PreviewKeyDown+=Keys;
        Loaded+=async (_,_)=>{
            url.Focus();
            clock.Tick+=(_,_)=>{RefreshJobs(); WatchClipboard();};
            clock.Start();
            if(offline) updateMessage="Disabled for offline review";
            else if(prefs.AutoUpdate && prefs.Fork=="yt-dlp" && bins.Downloader!="") await (updating=Update());
        };
        Closing+=async (_,e)=>{
            if(closing) return;
            if(jobs.Any(j=>j.Active) && MessageBox.Show(this,"Cancel unfinished jobs and exit?","Harbor",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)
            { e.Cancel=true; return; }
            if(saveTint.IsEnabled){saveTint.Stop();Save();}
            e.Cancel=true; closing=true; IsEnabled=false; clock.Stop();
            await lifetime.CancelAsync();
            foreach(var j in jobs.Where(j=>j.Active)) j.Cancel();
            await Task.WhenAll(jobs.Select(j=>j.Completion));
            await updating;
            await Task.Yield(); Close();
        };
    }

    Binaries Resolve()
    {
        var found=Binaries.Find(prefs);
        if (!offline && prefs.AutoUpdate && prefs.Fork=="yt-dlp" && prefs.Downloader=="" && File.Exists(updater.Binary))
            found=found with {Downloader=updater.Binary};
        health.Text=found.Downloader==""?"Downloader missing":found.FFmpeg==""?"FFmpeg missing":"Engines ready";
        return found;
    }

    async Task Update()
    {
        if (offline || prefs.Fork!="yt-dlp" || prefs.Downloader!="") return;
        updateMessage="Checking for updates…"; updateStatus.Text=updateMessage;
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        try { updateMessage=(await Task.Run(()=>updater.Check(bins.Downloader,timeout.Token))).ToString(); bins=Resolve(); }
        catch(Exception) { updateMessage="Update unavailable. Keeping the previous version."; }
        updateStatus.Text=updateMessage;
    }

    Recovery RecoveryFor(Command cmd)
    {
        bool managed=!offline && prefs.Fork=="yt-dlp" && prefs.Downloader=="";
        async Task<EngineVersion> Repair(CancellationToken token)
        {
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token,lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            var result=await updater.Check(cmd.Program,timeout.Token,reuseRecent:true);
            await Dispatcher.InvokeAsync(()=>{
                updateStatus.Text=updateMessage=result.ToString();
                bins=Resolve();
            });
            return result;
        }
        return new(managed?Repair:null,prefs.AutoUpdate);
    }

    void Keys(object sender, KeyEventArgs e)
    {
        if(e.Key==Key.Escape && closeEditor!=null){closeEditor();e.Handled=true;return;}
        if(e.Key==Key.F1){Navigate("Help");e.Handled=true;return;}
        if(Keyboard.Modifiers!=ModifierKeys.Control) return;
        if(e.Key==Key.L) { Navigate("Download"); url.Focus(); url.SelectAll(); }
        else if(e.Key==Key.Enter) submit?.Invoke();
        else if(e.Key is >= Key.D1 and <= Key.D5) Navigate(nav.Keys.ElementAt(e.Key-Key.D1));
        else if(e.Key==Key.J) Navigate("Activity");
        else if(e.Key==Key.OemComma) Navigate("Settings");
        else return;
        e.Handled=true;
    }

    void Notify(string message="",bool error=false)
    {
        notice.Text=message;
        notice.Visibility=message==""?Visibility.Collapsed:Visibility.Visible;
        notice.Foreground=ColorOf(error?Error:"Good");
    }

    void Guard(Action action)
    {
        try { Notify(); action(); }
        catch(Exception ex) { Notify(ex.Message,true); }
    }

    readonly HarborMark logo=new();
    Button themeButton=null!;
    readonly Grid root=new();
    readonly SelectorStrip navigation=new(true);
    readonly Dictionary<string,Button> utilities=new();
    FrameworkElement TopBar()
    {
        var brandText=Stack(Text("Harbor",19,Ink,true),health);
        brandText.VerticalAlignment=VerticalAlignment.Center;
        WindowChrome.SetIsHitTestVisibleInChrome(logo,true);
        var brand=Row(logo,brandText.Space(0,10));
        foreach(var item in new[]{"Download","Batch","Convert","Merge","Tools","Activity"})
        {
            var name=item;
            var button=Button(name,()=>Navigate(name),name=="Activity"?"history":name.ToLowerInvariant(),"nav");
            button.Hint(L(name),name switch {
                "Download"=>"Save video or audio from a single link.",
                "Batch"=>"Paste a list or import links from a file.",
                "Convert"=>"Change the format of local media files.",
                "Merge"=>"Combine a video and a separate audio track.",
                "Tools"=>"Verify links, extract audio or make a GIF.",
                _=>"Monitor transfers, retry jobs and clear history."
            },name=="Activity"?"Ctrl + J":"Ctrl + "+(nav.Count+1));
            nav.Add(name,button);
            navigation.Add(button);
        }
        WindowChrome.SetIsHitTestVisibleInChrome(navigation,true);
        var tools=Row();
        Button Tool(string name,string glyph,Action click)
        {
            var button=Button("",click,glyph,"plain").Named(name);
            button.Height=button.Width=38;
            button.ToolTip=L(name); button.Background=ColorOf(Surface);button.Tag="Raised";
            tools.Children.Add(button.Space(0,6));
            return button;
        }
        themeButton=Tool("Theme","sun",()=>ChangeAppearance(!prefs.DarkMode,prefs.Glass,themeButton));
        themeButton.Content=brightness;
        themeButton.Padding=new(0);themeButton.Width=74;themeButton.Background=ColorOf(Well);themeButton.Foreground=ColorOf(Ink);
        ThemeLabel();
        utilities.Add("Help",Tool("Help","help",()=>Navigate("Help")));
        utilities.Add("Settings",Tool("Settings","settings",()=>Navigate("Settings")));
        utilities["Help"].Hint("Help & shortcuts","Browse supported websites and learn about Harbor.","F1");
        utilities["Settings"].Hint("Settings","Choose a theme, manage tools and change defaults.","Ctrl + ,");
        tools.Children.Add(new Border{Background=ColorOf("Edge"),Height=22,Width=1}.Space(0,14,6));
        Button SystemButton(string name,string glyph,Action action)
        {
            var button=Button("",action,"","plain").Named(name);
            button.Content=Icon(glyph,16);button.ToolTip=name;
            button.Height=button.Width=36;button.Padding=new(0);
            tools.Children.Add(button);
            return button;
        }
        SystemButton("Minimize","minimize",()=>SystemCommands.MinimizeWindow(this));
        var maximize=SystemButton("Maximize","maximize",()=>{
            if(WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(this);
            else SystemCommands.MaximizeWindow(this);
        });
        StateChanged+=(_,_)=>{
            bool full=WindowState==WindowState.Maximized;
            maximize.Content=Icon(full?"restore":"maximize",16);
            maximize.ToolTip=full?"Restore":"Maximize";maximize.Named(maximize.ToolTip.ToString()!);
        };
        SystemButton("Close","close",Close);
        WindowChrome.SetIsHitTestVisibleInChrome(tools,true);
        navigation.VerticalAlignment=VerticalAlignment.Center;
        navigation.HorizontalAlignment=HorizontalAlignment.Center;
        var bar=Split(Split(brand,navigation,false,8,true),tools,false,8);
        bar.Height=76;
        bar.Background=Brushes.Transparent;
        bar.SizeChanged+=(_,_)=>{
            var width=bar.ActualWidth;
            brandText.Visibility=width<1002?Visibility.Collapsed:Visibility.Visible;
            foreach(var button in nav.Values)
            {
                var children=((StackPanel)button.Content).Children;
                children[0].Visibility=width<1080?Visibility.Collapsed:Visibility.Visible;
                children[1].Visibility=width<840?Visibility.Collapsed:Visibility.Visible;
                if(width<840){children[0].Visibility=Visibility.Visible;((FrameworkElement)children[0]).Margin=new(0);}
                else ((FrameworkElement)children[0]).Margin=new(0,0,7,0);
                button.Padding=new(width<1080?9:12,7,width<1080?9:12,7);
            }
        };
        return bar.Space(0,24,16);
    }

    Action? closeEditor;
    void Editor(string title,FrameworkElement content,Control focus,Action apply,Action? onDismiss=null)
    {
        var prior=Keyboard.FocusedElement;
        var previous=submit;
        var panel=Stack();
        void Dismiss()
        {
            onDismiss?.Invoke();
            scroll.Content=body;
            closeEditor=null;submit=previous;
            if(prior!=null)Keyboard.Focus(prior);
        }
        closeEditor=Dismiss;
        submit=apply;
        var back=Button("Back",Dismiss);
        back.Hint("Back","Close this panel without applying changes.","Esc");
        panel.Children.Add(Split(Text(title,26,Ink,true),back).Space(0,0,0,16));
        panel.Children.Add(Card(content));
        panel.MaxWidth=680;
        panel.Margin=new(24,12,24,24);
        scroll.Content=panel;
        scroll.ScrollToTop();
        Motion.Enter(panel);
        focus.Focus();
    }

    void Navigate(string key)
    {
        closeEditor?.Invoke();
        current=key; submit=null; Notify();
        navigation.Select(nav.GetValueOrDefault(key));
        foreach(var (id,btn) in utilities)
        {
            btn.Background=ColorOf(id==key?Accent:Surface);
            btn.Foreground=ColorOf(id==key?"Reverse":Ink);
        }
        body.Children.Clear(); scroll.ScrollToTop();
        var title=key switch { "Download"=>"New download", "Batch"=>"Batch download", "Convert"=>"Convert media",
            "Merge"=>"Merge streams", "Tools"=>"Media tools", "Help"=>"Help & shortcuts", _=>key };
        var heading=Text(title,30,Ink,true);
        var head=new Grid { HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center };

        head.Children.Add(heading);
        var open=Button("Open folder",()=>Guard(()=>Open(Input.Folder(mediaFolders.TryGetValue(key,out var field)?field.Text:output.Text))),"folder");
        body.Children.Add((key is "Settings" or "Help" ? (FrameworkElement)head:Split(head,open)).Space(0,0,0,key=="Activity"?10:20));
        if(key!="Activity")
        {
            var content=key switch
            {
                "Download"=>DownloadPage(false),
                "Batch"=>DownloadPage(true),
                "Convert" or "Merge"=>MediaPage(key),
                "Tools"=>Tools(),
                "Settings"=>Preferences(),
                _=>Help()
            };
            body.Children.Add(content);
        }
        if(key is not ("Settings" or "Help"))
        {
            body.Children.Add(Activity(key=="Activity"));
            DrawJobs();
        }
        Motion.Enter(body);
        if(key=="Batch")batch.Focus();
        else if(key=="Download")url.Focus();
        else if(mediaInputs.TryGetValue(key,out var input))input.Focus();
    }
    void Save()
    {
        try { store.Save(prefs); }
        catch(Exception e){ Notify("Could not save preferences. " + e.Message,true); }
    }
}
