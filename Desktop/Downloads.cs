namespace Harbor;

internal sealed partial class MainWindow
{
    readonly TextBox url=Box("","Paste a video or playlist link").Named("Media URL");
    readonly TextBox batch=Box("","One link per line",true).Named("Batch links");
    readonly TextBox output=Box().Named("Download folder");
    readonly TextBox extra=Box("","Example: --write-comments").Named("Downloader arguments");
    readonly TextBox selectionItems=Box("","2-8, item list or YYYYMMDD").Named("Playlist range or date");
    readonly ComboBox selection=Choice(["Single video","Entire playlist","Range","Items","Before date","On date","After date"]).Named("Selection");
    readonly ComboBox quality=new(), format=new();
    readonly CheckBox manual=Check("Use only my yt-dlp options");
    readonly TextBlock overrideNote=Text("",12,"Good",true);
    readonly SelectorStrip segments=new(false);
    readonly CheckBox sound=Check("Include audio");
    readonly CheckBox scan=Check("Collect copied links"),auto=Check("Auto-download copied links");
    readonly TextBlock count=Text("",13,Muted);
    readonly StackPanel details=Stack();
    readonly Dictionary<string,Button> modes=new();
    readonly Dictionary<string,(string Quality,string Format)> remembered=new();
    readonly StackPanel advanced=Stack();
    readonly TextBox template=Box(), langs=Box(),subFormat=Box();
    readonly CheckBox subs=Check("Save subtitles"),captions=Check("Automatic captions"), embedSubs=Check("Embed subtitles"),
        info=Check("Info JSON"),metadata=Check("Embed metadata"),description=Check("Description"),
        art=Check("Thumbnail"),embedArt=Check("Embed artwork"), keep=Check("Keep originals"), annotations=Check("Annotations (legacy)");
    readonly ComboBox history=Choice([]);

    Session auth=new();
    string mode="", previousClipboard="";
    FrameworkElement options=null!, extraRow=null!, singleRow=null!, batchRow=null!, downloadCard=null!;
    Button authButton=null!,inspect=null!, expand=null!, go=null!;
    string selectedFormat="", inspectedLink="";
    CancellationTokenSource? inspection;
    void BuildDownload()
    {
        var d=prefs.Defaults;
        output.Text=prefs.Output;
        template.Text=d.Template; langs.Text=d.Languages; subFormat.Text=d.SubFormat;
        sound.IsChecked=d.Sound; subs.IsChecked=d.Subs; captions.IsChecked=d.AutoSubs; embedSubs.IsChecked=d.EmbedSubs;
        info.IsChecked=d.Info; metadata.IsChecked=d.Metadata; description.IsChecked=d.Description;
        art.IsChecked=d.Thumbnail; embedArt.IsChecked=d.EmbedArt; keep.IsChecked=d.Keep; annotations.IsChecked=d.Annotations;
        remembered[d.Mode]=(d.Quality,d.Format);
        url.TextChanged+=(_,_)=>{ selectedFormat=""; inspectedLink=""; inspection?.Cancel(); ResetInspection(); };
        url.MouseEnter+=(_,_)=>{if(prefs.HoverPaste && url.Text=="") Paste();};
        url.KeyDown+=(_,e)=>{if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.None){StartDownload();e.Handled=true;}};
        inspect=Button("Inspect formats",Inspect,"search","plain");
        url.Height=54; url.FontSize=15;url.Padding=new(46,12,118,12);
        var paste=Button("Paste",Paste,"paste","mode");
        paste.HorizontalAlignment=HorizontalAlignment.Right;
        paste.VerticalAlignment=VerticalAlignment.Center;
        paste.Background=ColorOf(Well);paste.Padding=new(15,6,15,6);
        var chain=Icon("link",20);
        chain.IsHitTestVisible=false;
        chain.HorizontalAlignment=HorizontalAlignment.Left;
        singleRow=Stack(new Grid{Children={url,chain.Space(0,16),paste.Space(0,0,10)}},details);
        batch.TextChanged+=(_,_)=>count.Text=$"{Lines().Length} links";
        batchRow=Stack(Split(Text("Links",15,Ink,true),Row(count,Button("Paste",Paste,"paste","plain").Space(0,12),
            Button("Import file",Import,"folder","plain"))),batch.Space(6),
            Text("Select a line to change its download options.",13,Muted).Space(8),
            Wrap(Button("Edit line",EditLine,"edit","plain"),scan,auto,Button("Verify links",()=>Queue(true),"check","plain")).Space(6));
        scan.Checked+=(_,_)=>{auto.IsChecked=false; previousClipboard=Clipboard.GetText();};
        auto.Checked+=(_,_)=>{
            scan.IsChecked=false;
            if(MessageBox.Show(this,"Download each new HTTP link you copy using the current options, even on other screens? This lasts until disabled or Harbor closes.",
                "Clipboard downloads",MessageBoxButton.YesNo)!=MessageBoxResult.Yes){auto.IsChecked=false;return;}
            previousClipboard=Clipboard.GetText();
        };
        batch.TextWrapping=TextWrapping.NoWrap;batch.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;

        foreach(var (name,icon) in new[]{("Video","video"),("Audio","audio")})
        {
            var btn=Button(name,()=>SetMode(name),icon,"mode"); btn.MinHeight=38; btn.Padding=new(22,7,22,7);
            modes[name]=btn; segments.Add(btn);
        }
        segments.HorizontalAlignment=HorizontalAlignment.Left;
        options=Split(Field("Quality",quality,0),Field("Format",format,0),true,16);
        quality.SelectionChanged+=(_,_)=>RefreshSelection();
        sound.Checked+=(_,_)=>RefreshSelection();sound.Unchecked+=(_,_)=>RefreshSelection();
        var controls=Split(options,sound,false,24).Space(18);
        sound.Space(24,0,8);
        extraRow=Field("Extra yt-dlp options",Split(extra,Button("Load file",()=>Guard(()=>{
            if(PickFiles().FirstOrDefault() is string f) extra.Text=File.ReadAllText(f).Trim();
        }))),16);
        manual.Checked+=(_,_)=>{inspection?.Cancel();ResetInspection();extra.Focus();};
        manual.Unchecked+=(_,_)=>ApplyMode();
        extra.TextChanged+=(_,_)=>ApplyMode();
        selection.SelectionChanged+=(_,_)=>selectionItems.IsEnabled=selection.SelectedIndex>1;
        selectionItems.IsEnabled=false;
        history.SelectionChanged+=(_,_)=>{if(history.SelectedIndex>=0)template.Text=history.Value();};
        history.ItemsSource=prefs.Templates;
        advanced.Children.Add(Stack(
            Split(Field("Video selection",selection),Field("Range, items or date",selectionItems),true),
            Field("File name template",template),
            Split(Field("Recent templates",history),Button("Clear history",()=>{prefs.Templates=[]; history.ItemsSource=prefs.Templates; Save();}).Space(38)),
            Text("Subtitles",16,Ink,true).Space(20),Wrap(subs,captions,embedSubs).Space(6),
            Split(Field("Languages (en,fr or all)",langs,6),Field("Format (best, vtt, srt)",subFormat,6),true),
            Text("Files & metadata",16,Ink,true).Space(20), Wrap(info,description,art,embedArt,metadata,keep,annotations).Space(6),
            new Expander{Header="Expert controls",Content=Stack(
                Text("Optional commands for yt-dlp. Leave blank for the settings above. Only use commands you trust.",13,Muted).Space(8),
                extraRow,manual.Space(8),Text("This replaces the video or audio preset. Harbor still sets the link and output path.",12,Muted))}.Space(12),
            Button("Save as defaults",()=>{RememberDownload();Save();},"","plain")));
        advanced.Visibility=Visibility.Collapsed;
        authButton=Button("Sign in",()=>Authenticate(),"lock","plain");
        expand=Button("More options",()=>{
            advanced.Visibility=advanced.IsVisible?Visibility.Collapsed:Visibility.Visible;
            ApplyMode();
            if(advanced.Visibility==Visibility.Visible)Motion.Enter(advanced);
            if(advanced.Visibility==Visibility.Visible)Dispatcher.InvokeAsync(()=>advanced.BringIntoView(new Rect(0,0,100,320)));
        },"options","plain");
        go=Button("Download",StartDownload,"download","primary");
        go.MinWidth=154;
        go.Hint("Start download","Queue the selected links with these options.","Ctrl + Enter");
        inspect.Hint("Inspect formats","Compare available streams, sizes and audio tracks.");
        authButton.Hint("Sign in","Choose a browser session or cookies file for restricted links.");
        var actions=Split(Row(expand,authButton.Space(0,12)),go);
        downloadCard=Card(Stack(Split(segments,inspect).Space(0,0,0,18),singleRow,batchRow,controls,overrideNote,
            Field("Save to",FileField(output,true)),Rule(),actions,advanced));
        SetMode(modes.ContainsKey(d.Mode)?d.Mode:"Video");
    }

    FrameworkElement DownloadPage(bool many)
    {
        inspect.Visibility=many?Visibility.Collapsed:Visibility.Visible;
        singleRow.Visibility=many?Visibility.Collapsed:Visibility.Visible;
        batchRow.Visibility=many?Visibility.Visible:Visibility.Collapsed;
        submit=StartDownload;
        ApplyMode();
        return downloadCard;
    }

    void SetMode(string value)
    {
        if(mode!="") remembered[mode]=(quality.Value(),format.Value());
        mode=value;
        selectedFormat="";
        manual.IsChecked=false;
        segments.Select(modes[value]);
        if(IsLoaded)Motion.Enter(options);
        foreach(var (key,btn) in modes)
        {
            btn.Hint(key,key=="Video"?"Save the picture with optional audio.":"Save only the sound in your preferred format.");
            btn.Named(key+(key==value?" selected":""));
        }
        bool video=mode=="Video";
        quality.ItemsSource=video?new[]{"Best available","4320p","2160p","1440p","1080p","720p","480p","360p","240p","144p","Worst"}:
            new[]{"Best available","320K","256K","192K","160K","128K","96K","64K","32K","VBR 0","VBR 1","VBR 2","VBR 3","VBR 4","VBR 5","VBR 6","VBR 7","VBR 8","VBR 9","Worst"};
        format.ItemsSource=video?new[]{"Automatic","MP4","MKV","WebM","MOV","AVI","FLV"}:
            new[]{"Automatic","MP3","M4A","AAC","Opus","FLAC","WAV","Vorbis","ALAC"};
        quality.SelectedIndex=format.SelectedIndex=0;
        if(remembered.TryGetValue(mode,out var last))
        {
            if(quality.Items.Contains(last.Quality))quality.SelectedItem=last.Quality;
            if(format.Items.Contains(last.Format))format.SelectedItem=last.Format;
        }
        if(inspected!=null)ShowFormats(inspected);
        ApplyMode();
    }

    void ApplyMode()
    {
        var exact=current=="Download" && selectedFormat!="";
        ((Grid)options.Parent).Visibility=manual.On()?Visibility.Collapsed:Visibility.Visible;
        ((Grid)options).ColumnDefinitions[0].Width=exact && mode=="Video"?new GridLength(0):new GridLength(1,GridUnitType.Star);
        ((Grid)options).ColumnDefinitions[1].Width=new GridLength(exact && mode=="Video"?0:16);
        ((Grid)options).Children[0].Visibility=exact && mode=="Video"?Visibility.Collapsed:Visibility.Visible;
        sound.Visibility=mode=="Video" && !exact?Visibility.Visible:Visibility.Collapsed;
        overrideNote.Text=manual.On()?"Expert mode is on. Preset choices are disabled.":"Extra yt-dlp options are active.";
        overrideNote.Visibility=manual.On() || extra.Text!=""?Visibility.Visible:Visibility.Collapsed;
        inspect.IsEnabled=!manual.On();
        ((TextBlock)((StackPanel)expand.Content).Children[1]).Text=L(advanced.Visibility==Visibility.Visible?"Fewer options":"More options");
        ((TextBlock)((StackPanel)go.Content).Children[1]).Text=L(current=="Batch"?"Start batch":prefs.InspectFirst && !manual.On() && inspectedLink==""?"Inspect":"Download");
        ((TextBlock)((StackPanel)authButton.Content).Children[1]).Text=L(auth.YouTubeOnly?"YouTube session":auth.Active?"Account set":"Sign in");
    }

    Download Options()=>new() {Mode=manual.On()?"Custom":mode,Quality=quality.Value(),Format=format.Value(),Sound=sound.On(),Template=template.Text.Trim(),
        Subs=subs.On(),AutoSubs=captions.On(),EmbedSubs=embedSubs.On(),Languages=langs.Text.Trim(),SubFormat=subFormat.Text.Trim(),
        Info=info.On(),Metadata=metadata.On(),Thumbnail=art.On(),EmbedArt=embedArt.On(),Description=description.On(),Keep=keep.On(),Annotations=annotations.On()};

    void RememberDownload()
    {
        prefs.Defaults=Options() with {Mode=mode};
        prefs.Output=Input.Folder(output.Text);
        prefs.Templates=prefs.Templates.Prepend(template.Text).Distinct().Take(15).ToArray();
        history.ItemsSource=prefs.Templates;
    }

    string[] Lines()=>batch.Text.Split(['\n','\r'],StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)
        .Where(s=>!s.StartsWith('#')).ToArray();
    void Paste()=>Guard(()=>{
        var value=Clipboard.GetText().Trim();
        if(value=="") throw new ArgumentException("Copy a link first.");
        if(current=="Batch" || value.Contains('\n'))
        {
            if(current!="Batch") Navigate("Batch");
            batch.AppendText((batch.Text.Length>0?"\n":"")+value);
        }
        else url.Text=value;
    });
    async void Import()
    {
        if(PickFiles().FirstOrDefault() is not string file) return;
        try {batch.AppendText("\n"+await File.ReadAllTextAsync(file));}
        catch(Exception ex){Notify(ex.Message,true);}
    }

    void WatchClipboard()
    {
        if(!auto.On() && !scan.On())return;
        try
        {
            string value=Clipboard.GetText().Trim();
            if(previousClipboard==value) return;
            previousClipboard=value;
            if(!Uri.TryCreate(value,UriKind.Absolute,out var uri) || uri.Scheme is not ("http" or "https"))return;
            Input.Url(value);
            if(auto.On() && auth.Active){auto.IsChecked=false;Notify("Clipboard downloads stopped while an account is in use.");return;}
            if(auto.On())Queue(false,[value]);
            else batch.AppendText("\n"+value);
        }
        catch(System.Runtime.InteropServices.COMException) { }
        catch(ArgumentException) { }
    }

    void EditLine()
    {
        int index=batch.GetLineIndexFromCharacterIndex(batch.CaretIndex);
        int start=batch.GetCharacterIndexFromLineIndex(index);
        string line=batch.GetLineText(index).TrimEnd('\r','\n');
        var parts=line.Split('|',3,StringSplitOptions.TrimEntries);
        var link=Box(parts[0],"https://…");
        var choice=Choice(["Video","Audio","Custom"],parts.ElementAtOrDefault(1)??mode);
        var args=Box(parts.ElementAtOrDefault(2)??extra.Text);
        var error=Text("",13,Error);
        void Apply()
        {
            try
            {
                Input.Url(link.Text.Trim());_ = Input.Arguments(args.Text).ToArray();
                var replacement=link.Text.Trim()+" | "+choice.Value()+(args.Text!=""?" | "+args.Text:"");
                batch.Select(start,line.Length);
                batch.SelectedText=replacement;
                closeEditor?.Invoke();
            }
            catch(ArgumentException ex){error.Text=ex.Message;}
        }
        Editor("Edit link",Stack(Field("Link",link,0),Field("Mode",choice),
            Field("Per-link arguments",args),error.Space(8),
            Button("Apply to link",Apply,"","primary").Space(16)),link,Apply);
    }

    void StartDownload()
    {
        if(current=="Download" && prefs.InspectFirst && !manual.On() && inspectedLink=="") Inspect();
        else Queue(false);
    }
    void Queue(bool verify,string[]? copied=null,bool archive=false,bool onlySubs=false)=>Guard(()=>{
        var many=current=="Batch" && copied==null;
        string[] lines=copied??(many?Lines():[url.Text.Trim()]);
        if(many && !verify && lines.Any(x=>x.Count(ch=>ch=='|')>1) && MessageBox.Show(this,"This list contains custom command options that can run external programs. Only continue with options you trust.","Review batch options", MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
        if(lines.Length==0)throw new ArgumentException("Add at least one link.");
        var tasks=new List<Work>();
        string group=many?DateTime.Now.ToString("yyyy-MM-dd HHmmss"):"";
        var settings=prefs with {Output=output.Text};
        var defaults=Options();
        foreach(var line in lines)
        {
            try
            {
                var parts=many?line.Split('|',3,StringSplitOptions.TrimEntries):[line];
                var d=onlySubs?defaults with {Mode="Subtitles",EmbedArt=false,Metadata=false,EmbedSubs=false}:defaults;
                if(parts.Length>1 && parts[1]!="")
                {
                    var kind=modes.Keys.Append("Custom").FirstOrDefault(m=>m.Equals(parts[1],StringComparison.OrdinalIgnoreCase)) ??
                        throw new ArgumentException("Choose Video, Audio or Custom.");
                    if(kind!=d.Mode) d=d with { Mode=kind, Quality="Best available", Format="Automatic" };
                }
                var request=new Request(parts[0],d,auth,parts.Length>2?parts[2]:extra.Text,selection.Value(),selectionItems.Text.Trim(),
                    many || copied!=null?"":selectedFormat,group,archive);
                var cmd=YtDlp.Build(settings,bins,request,verify:verify);
                var label=(verify?"Verify":archive?"Archive":d.Mode)+"  ·  "+(archive?"YouTube":Input.Url(parts[0]).Host);
                // An extra command may have side effects. Avoid automatically replaying it.
                var recovery=verify || string.IsNullOrWhiteSpace(request.Extra)?RecoveryFor(cmd):null;
                var work=Work.Download(engine,cmd,label,verify,recovery);
                if(!archive && recovery!=null && Session.IsYouTube(request.Url))
                {
                    // Keep only non-authentication options for an explicit sign-in retry.
                    var clean=request with {Auth=new Session()};
                    Work Rebuild(Session session)
                    {
                        var next=YtDlp.Build(settings,bins,clean with {Auth=session},verify:verify);
                        return Work.Download(engine,next,label,verify,RecoveryFor(next)) with {MemberLink=clean.Url,WithSession=Rebuild};
                    }
                    work=work with {MemberLink=clean.Url,WithSession=Rebuild};
                }
                tasks.Add(work);
            }
            catch(ArgumentException e){throw new ArgumentException((many?$"Link {tasks.Count+1}  ·  ":"")+e.Message);}
        }
        if(prefs.Remember && !verify && copied==null){RememberDownload(); Save();}
        Enqueue(tasks);
        if(!many && prefs.ClearUrl && copied==null)url.Clear();
    });
}
