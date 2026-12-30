namespace Harbor;

internal sealed partial class MainWindow
{
    async void Inspect()
    {
        if(manual.On())return;
        if(inspection!=null) { inspection.Cancel(); return; }
        var source=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        inspection=source;
        try
        {
            Notify();
            var link=url.Text.Trim();
            var cmd=YtDlp.Build(prefs,bins,new(link,Options(),auth),inspect:true);
            ResetInspection();
            var status=Text("Reading media details…",14,Muted);
            var loading=new LiquidMeter{Width=142};
            loading.Named("Reading media details");
            loading.Show(null);
            details.Children.Add(Split(status,loading).Space(12));
            var recovery=RecoveryFor(cmd);
            var progress=new Progress<Transfer>(t=>status.Text=t.Phase);
            inspect.Content=L("Cancel inspection");
            var media=await Task.Run(async ()=>MediaFormats.Parse(await recovery.Execute(engine,cmd,((IProgress<Transfer>)progress).Report,source.Token,true)));
            source.Token.ThrowIfCancellationRequested();
            inspectedLink=link;
            ShowFormats(media);
        }
        catch(OperationCanceledException){details.Children.Clear();}
        catch(Exception e){details.Children.Clear();Notify(e is JsonException?"The downloader returned unreadable media details.":e.Message,true);}
        finally {inspection=null;source.Dispose();inspect.Content=Row(Icon("search").Space(0,0,9),Text(L("Inspect formats"),13,Ink,true));ApplyMode();}
    }

    MediaFormats? inspected;
    StreamPicker? primary,additional;
    TextBlock totalSize=null!,sizeCaption=null!;
    void ResetInspection()
    {
        inspected=null;inspectedLink=selectedFormat="";
        primary=additional=null;
        details.Children.Clear();
        ApplyMode();
    }

    void ShowFormats(MediaFormats media)
    {
        inspected=media;
        details.Children.Clear();
        bool audio=mode=="Audio";
        var items=audio?media.Audio:media.Video;
        var source=new StreamPicker(audio?"Audio track":"Video stream",items,"Automatic selection");
        var track=new StreamPicker("Audio track",media.Audio,"No audio");
        primary=source;additional=track;
        totalSize=Text("",17,Ink,true);sizeCaption=Text("",12,Muted);
        var summary=Stack(sizeCaption,totalSize);
        summary.HorizontalAlignment=HorizontalAlignment.Right;
        sizeCaption.TextAlignment=totalSize.TextAlignment=TextAlignment.Right;
        var clear=Button("",ResetInspection,"close","plain").Named("Close media details");
        clear.ToolTip="Close media details";
        var metadata=Stack(Text(media.Title,16,Ink,true),Text(media.Info,12,Muted).Space(3));
        var panel=Stack(Split(metadata,Row(summary,clear.Space(0,10)),false,18),source,track);
        if(media.Description.Length>0)
            panel.Children.Add(new Expander{Header=L("Description"),Content=Scroll(Text(media.Description,13,Muted)).WithHeight(100)}.Space(12));
        details.Children.Add(new Border{CornerRadius=new(18),Padding=new(18,14,18,16),Background=ColorOf(Well),Child=panel}.Space(16));
        source.Changed+=()=>{
            var preferred=BestTrack(media,source.Selection);
            track.Select(sound.On()?preferred:null);
        };
        track.Changed+=RefreshSelection;
        RefreshSelection();
        if(IsLoaded)Motion.Enter(details);
    }

    StreamOption? BestTrack(MediaFormats media,StreamOption? video)
    {
        if(video?.Silent!=true || bins.FFmpeg=="")return null;
        string ext=(format.Value()=="Automatic"?video.Container:format.Value()).ToUpperInvariant();
        string preferred=ext switch{"MP4" or "MOV"=>"M4A","WEBM"=>"WEBM",_=>""};
        return media.Audio.FirstOrDefault(a=>a.Container==preferred)??media.Audio.FirstOrDefault();
    }

    void RefreshSelection()
    {
        if(inspected==null || primary==null || additional==null)return;
        var source=primary.Selection;
        var track=source?.Silent==true?additional.Selection:null;
        additional.Visibility=source?.Silent==true && inspected.Audio.Length>0?Visibility.Visible:Visibility.Collapsed;
        selectedFormat=source?.Selector(track)??"";
        MediaSize size=source?.Size??default;
        if(track!=null)size+=track.Size;
        if(source==null && mode=="Video" && sound.On() && quality.SelectedIndex==0)
            size=new(inspected.Suggested.Bytes,true);
        if(source==null && mode=="Audio" && inspected.Audio.Length>0)
            size=new((quality.Value()=="Worst"?inspected.Audio[^1]:inspected.Audio[0]).Size.Bytes,true);
        totalSize.Text=size.Bytes==null?"Unknown":size.ToString();
        sizeCaption.Text=track==null?"Download size":"Video + audio";
        totalSize.ToolTip="Source size before conversion or merging. ≈ indicates an estimate.";
        ApplyMode();
    }

    void Authenticate(Job? retry=null)
    {
        Notify();
        var source=Choice(["Select a source","Chrome","Edge","Firefox","Brave","Opera","Vivaldi","File"]);
        var profile=Box("","Most recently used profile");
        var file=Box().Named("YouTube cookies file");
        if(auth.YouTubeOnly)
        {
            if(auth.Cookies!=""){source.SelectedItem="File";file.Text=auth.Cookies;}
            else
            {
                var pair=auth.Browser.Split(':',2);
                source.SelectedItem=source.Items.Cast<string>().FirstOrDefault(x=>x.Equals(pair[0],StringComparison.OrdinalIgnoreCase));
                profile.Text=pair.ElementAtOrDefault(1)??"";
            }
        }
        var profileField=Field("Profile folder (optional)",FileField(profile,true),10);
        var fileField=Field("Your YouTube cookies file",FileField(file),10);
        var link=Box(retry?.Work.MemberLink??(Session.IsYouTube(url.Text.Trim())?url.Text.Trim():""),"Paste a YouTube link");
        link.IsReadOnly=retry!=null;
        var report=Text("",13,Muted);
        var open=Button("Open Google sign-in",()=>Guard(()=>Open("https://accounts.google.com/ServiceLogin?service=youtube&continue=https%3A%2F%2Fwww.youtube.com%2F")),"next");
        open.Hint("Continue in your browser","Sign in on YouTube, then return here to choose that profile.");
        AutomationProperties.SetLiveSetting(report,System.Windows.Automation.AutomationLiveSetting.Polite);
        var consent=Check("Allow yt-dlp to use this session for YouTube links",auth.YouTubeOnly);
        CancellationTokenSource? test=null;
        Button check=null!,use=null!;
        bool verified=false;
        int revision=0;
        check=Button("Check access",CheckAccess,"check");
        void Changed()
        {
            revision++;verified=false;
            profileField.Visibility=source.SelectedIndex>0 && source.Value()!="File"?Visibility.Visible:Visibility.Collapsed;
            fileField.Visibility=source.Value()=="File"?Visibility.Visible:Visibility.Collapsed;
            report.Text="";
            if(use!=null)use.IsEnabled=test==null;
            test?.Cancel();
        }
        source.SelectionChanged+=(_,_)=>{consent.IsChecked=false;Changed();};
        profile.TextChanged+=(_,_)=>{consent.IsChecked=false;Changed();};
        file.TextChanged+=(_,_)=>{consent.IsChecked=false;Changed();};
        link.TextChanged+=(_,_)=>Changed();
        consent.Unchecked+=(_,_)=>Changed();
        Changed();
        Session Member()
        {
            var result=Session.YouTube(source.Value(),profile.Text.Trim(),file.Text.Trim());
            if(!consent.On())throw new ArgumentException("Allow this session before checking access or using it.");
            return result;
        }
        async void CheckAccess()
        {
            if(test!=null){test.Cancel();return;}
            await Verify(false);
        }
        async Task Verify(bool apply)
        {
            var snapshot=revision;
            using var token=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            test=token;token.CancelAfter(TimeSpan.FromSeconds(60));
            use.IsEnabled=false;verified=false;
            try
            {
                string target=link.Text.Trim();
                var session=Member();
                var cmd=YtDlp.AccessCheck(prefs,bins,target,session);
                report.Foreground=ColorOf(Muted);report.Text="Checking video access with yt-dlp…";
                check.Content="Cancel";
                var response=await Task.Run(()=>engine.Execute(cmd,_=>{},token.Token,capture:true));
                token.Token.ThrowIfCancellationRequested();
                var message=YtDlp.AccessReport(response);
                report.Foreground=ColorOf("Good");
                report.Text=message;
                verified=true;
                if(apply)EnableSession(session,target);
            }
            catch(OperationCanceledException){if(snapshot==revision)report.Text="Check canceled or timed out. You can try again.";}
            catch(Exception ex){if(snapshot==revision){report.Foreground=ColorOf(Ink);report.Text=ex.Message;}}
            finally{check.Content=L("Check access");test=null;use.IsEnabled=true;}
        }
        async void UseMember()
        {
            if(test!=null)return;
            var target=link.Text.Trim();
            if(!verified && target!=""){await Verify(true);return;}
            Guard(()=>EnableSession(Member(),target));
        }
        void EnableSession(Session session,string target)
        {
            if(retry!=null)RetryJob(retry,false,session);
            else if(current=="Download" && target!="")url.Text=target;
            Set(session);
        }
        use=Button(retry==null?"Use session":"Use session & retry",UseMember,"lock","primary");
        var user=Box(auth.User); var password=new PasswordBox{Password=auth.Password,Padding=new(8)};
        var factor=new PasswordBox{Password=auth.Factor,Padding=new(8)};
        var video=new PasswordBox{Password=auth.VideoPassword,Padding=new(8)};
        var cookie=Box(auth.YouTubeOnly?"":auth.Cookies).Named("Cookies file");
        var browser=Box(auth.YouTubeOnly?"":auth.Browser,"edge, chrome or firefox");
        var netrc=Check("Use .netrc",auth.Netrc);
        void Set(Session value)
        {
            revision++;inspection?.Cancel();auth=value;
            if(auth.Active)auto.IsChecked=false;
            ResetInspection();closeEditor?.Invoke();
            Notify(!auth.Active?"Session cleared for new jobs.":!auth.YouTubeOnly?"Session enabled for new jobs.":
                verified?report.Text:"YouTube session selected. Video access has not been checked yet.");
        }
        void Apply()=>Set(new(){User=user.Text,Password=password.Password,VideoPassword=video.Password,
            Factor=factor.Password,Cookies=cookie.Text,Browser=browser.Text,Netrc=netrc.On()});
        var others=new Expander{Header="Other websites",Content=Stack(
            Text("Only use credentials for the intended site. Passwords can be visible to local processes.",13,Muted).Space(10),
            Field("Cookies file",FileField(cookie)),Field("Cookies from browser",browser),netrc.Space(8),
            Field("Username",user),Field("Password",password),Split(Field("Two-factor code",factor),Field("Video password",video),true),
            Button("Use for other sites",()=>Guard(Apply)).Space(16))};
        others.IsExpanded=retry==null && auth.Active && !auth.YouTubeOnly;
        if(retry!=null)others.Visibility=Visibility.Collapsed;
        Editor("Sign in",Stack(Split(Text("YouTube membership",18,Ink,true),open),
            Text("Sign in to YouTube in your browser, then return here. Select the same browser and profile. The browser does not connect automatically.",13,Muted).Space(8),
            Field("Browser or cookies file",source),profileField,fileField,
            Text("Use a dedicated profile. yt-dlp reads browser cookies and can update a selected cookies file. YouTube may restrict automated access. If your browser blocks access, choose File to use a Netscape cookies export.",12,Muted).Space(10),
            consent.Space(8),Field("YouTube video to check (optional)",Split(link,check),10),report.Space(8),
            Split(Button("Clear session",()=>Set(new()),"close","plain"),use).Space(10),
            Text("Clearing affects new jobs. Existing jobs keep their session until you remove them or sign in again for a retry.",12,Muted).Space(10),
            Rule(),others),source,()=>{if(others.IsExpanded)Guard(Apply);else UseMember();},()=>{revision++;test?.Cancel();});
    }
}

internal static class SizeExtension
{
    public static ScrollViewer WithHeight(this ScrollViewer scroll,double height){scroll.Height=height;return scroll;}
}
