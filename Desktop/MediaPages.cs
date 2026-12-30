namespace Harbor;

internal sealed partial class MainWindow
{
    readonly Dictionary<string,TextBox> mediaFolders=new(),mediaInputs=new();
    readonly Dictionary<string,Action> mediaStarts=new();
    FrameworkElement MediaPage(string key)
    {
        if(pages.TryGetValue(key,out var existing)){submit=mediaStarts[key];return existing;}
        bool convert=key=="Convert",merge=key=="Merge";
        var c=prefs.Encoder;
        var input=Box("",convert?"Choose files or drop them here":"Choose a media file",convert).Named("Input files");
        if(convert)input.Height=82;
        var second=Box("","Audio or second video").Named("Audio source");
        var destination=Box(prefs.Output).Named("Output directory");
        mediaFolders[key]=destination;mediaInputs[key]=input;
        var name=Box("","Leave blank to use the source name");
        var kind=convert?Choice(["Automatic","Video","Audio","Custom","Auto FFmpeg"],c.Mode):
            merge?Choice(["Merge","Mix audio"]):Choice(["Remove audio","Extract audio","GIF"]);
        var ext=Choice([]);
        TextBox bitrate=Box(c.VideoRate,"Use CRF"), audioRate=Box(c.AudioRate,"Encoder default");
        var crf=Box(c.Crf,"Encoder default");
        var preset=Choice(["Automatic","ultrafast","superfast","veryfast","faster","fast","medium","slow","slower","veryslow","placebo"],c.Preset);
        var profile=Choice(["Automatic","baseline","main","high","high10","high422","high444"],c.Profile);
        var fast=Check("Fast start for MP4 and MOV",c.FastStart);
        var custom=Box("","Example: -vf scale=-2:720");
        var flags=new Expander{Header=L("Expert controls"),Content=Field("Extra FFmpeg options",custom,8)}.Space(12);
        var encoder=Stack(Split(Field("Video bitrate (kbps)",bitrate),Field("CRF if bitrate is blank",crf),true),
            Split(Field("Preset",preset),Field("Profile",profile),true),fast.Space(12));
        var audioField=Field("Audio bitrate (kbps)",audioRate);
        var settings=new Expander{Header=L("Encoding options"),Content=Stack(encoder,audioField)}.Space(16);
        var hint=Text("",13,Muted).Space(8);
        void UpdateFields(bool initial=false)
        {
            var operation=kind.Value();
            string[] video=["mp4","mkv","mov","webm","avi","flv","ts","m4v"];
            string[] audio=["mp3","m4a","flac","wav","aac","ogg","opus","wma","aiff"];
            string[] allowed=operation switch{
                "GIF"=>["gif"], "Audio"=>audio,"Extract audio"=>["mka",..audio],
                "Video" or "Merge" or "Remove audio"=>video,_=>[..video,..audio]};
            var types=allowed.Concat(prefs.Extensions.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)).Distinct().ToArray();
            ext.ItemsSource=types;
            ext.SelectedIndex=initial && convert?Math.Max(0,Array.IndexOf(types,c.Extension)):0;
            encoder.Visibility=operation=="Audio"?Visibility.Collapsed:Visibility.Visible;
            settings.Visibility=operation is "Automatic" or "Video" or "Audio"?Visibility.Visible:Visibility.Collapsed;
            if(operation=="Custom")flags.IsExpanded=true;
            hint.Text=operation switch{
                "Automatic"=>"Use the output extension to pick video or audio settings.",
                "Auto FFmpeg"=>"Let FFmpeg choose codecs and streams from the file extension.",
                "Custom"=>"Enter output arguments below. Harbor supplies input and output paths.",
                "Merge"=>"Keep the first file’s video and replace its sound with the second file’s audio.",
                "Mix audio"=>"Blend both audio tracks. A video output keeps the first video stream.",
                "Extract audio"=>"Copy the audio without re-encoding. MKA accepts most codecs.",
                "Remove audio"=>"Copy the first video stream without audio.",
                "GIF"=>"15 fps, up to 640 pixels wide, with an optimized palette.",
                "Audio"=>"Encode the first audio stream in the selected format.",
                _=>"Encode H.264 with AAC, or VP9 with Opus for WebM."};
        }
        kind.SelectionChanged+=(_,_)=>UpdateFields();
        UpdateFields(true);
        void AddFiles(string[] files)
        {
            if(files.Length==0)return;
            input.Text=convert?string.Join(Environment.NewLine,input.Text.Split('\n').Select(x=>x.Trim()).Concat(files).Where(x=>x!="").Distinct(StringComparer.OrdinalIgnoreCase)):files[0];
        }
        input.AllowDrop=true;
        input.PreviewDragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
        input.PreviewDrop+=(_,e)=>{if(e.Data.GetData(DataFormats.FileDrop) is string[] files) AddFiles(files);e.Handled=true;};
        var pick=Button(convert?"Add files":"Browse",()=>AddFiles(PickFiles(convert)),"folder");
        pick.VerticalAlignment=VerticalAlignment.Center;
        var inputs=Field(convert?"Input files · one per line":merge?"Video source":"Source file",Split(input,pick),0);
        void Start()=>Guard(()=>{
            var files=input.Text.Split(['\n','\r'],StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
            if(files.Length==0)throw new ArgumentException("Select at least one input.");
            if(files.Length>1 && name.Text.Trim()!="")throw new ArgumentException("Clear the output name for a batch.");
            if(name.Text.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new ArgumentException("Use a file name without folders.");
            var options=new Conversion{Mode=kind.Value(),Extension=ext.Value(),VideoRate=bitrate.Text.Trim(),AudioRate=audioRate.Text.Trim(),
                Crf=crf.Text.Trim(),Profile=profile.Value(),Preset=preset.Value(),FastStart=fast.On()};
            var tasks=new List<Work>();
            var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var f in files)
            {
                var stem=name.Text.Trim()!=""?name.Text.Trim():Path.GetFileNameWithoutExtension(f)+" - "+(convert?"converted":merge?"merged":kind.Value().ToLowerInvariant());
                var dest=Path.Combine(Input.Folder(destination.Text),stem+"."+ext.Value());
                if(!paths.Add(dest))throw new ArgumentException("Two sources would produce the same file name.");
                tasks.Add(Media.Plan(engine,bins,f,dest,options,custom.Text,second.Text));
            }
            if(convert && prefs.Remember){prefs.Encoder=options; Save();}
            Enqueue(tasks);
            if(prefs.ClearInputs){input.Clear();second.Clear();name.Clear();}
        });
        submit=mediaStarts[key]=Start;
        var stack=Stack(inputs);
        if(merge)stack.Children.Add(Field("Audio source",FileField(second)));
        stack.Children.Add(Stack(Split(Field(merge?"Audio handling":"Operation",kind),Field("Output format",ext),true),hint,
            Field("Save to",FileField(destination,true)),Field("Output name (without extension)",name),settings,
            flags,Rule(),Split(Text("Existing files are preserved.",13,Muted),
            Button(convert?"Convert":merge?"Merge":"Create file",Start,"play","primary"))));
        return pages[key]=Card(stack);
    }
    FrameworkElement Tools()
    {
        var media=MediaPage("Tools");
        if(media.Parent is Panel old)old.Children.Remove(media);
        var link=Box("","Video link or YouTube ID").Named("Tool link");
        mediaInputs["Tools"]=link;
        var languages=Box(langs.Text,"en,fr or all");
        var autoCaptions=Check("Include automatic captions",captions.On());
        var folder=Box(output.Text).Named("Tools output");
        mediaFolders["Tools"]=folder;
        void RunTool(bool archive,bool verify)
        {
            output.Text=folder.Text;
            langs.Text=languages.Text; captions.IsChecked=autoCaptions.On();
            Queue(verify,[link.Text.Trim()],archive,!archive&&!verify);
        }
        return Stack(Card(Stack(Text("Link tools",18,Ink,true),link.Space(12),Field("Save to",FileField(folder,true)),
            Split(Field("Subtitle languages",languages),autoCaptions.Space(36),true),
            Text("Uses your download options. Archive searches the Wayback Machine for a YouTube video.",13,Muted).Space(12),
            Wrap(Button("Verify link",()=>RunTool(false,true)),Button("Download subtitles",()=>RunTool(false,false)),
                Button("Find in archive",()=>RunTool(true,false))).Space(16))),
            Text("Local files",20,Ink,true).Space(24,0,0,12),media);
    }
}
