namespace Harbor;

internal sealed partial class MainWindow
{
    FrameworkElement Preferences()
    {
        var dl=Box(prefs.Downloader,bins.Downloader==""?"Not found":bins.Downloader).Named("Downloader path");
        var ff=Box(prefs.FFmpeg,bins.FFmpeg==""?"Not found":bins.FFmpeg).Named("FFmpeg path");
        var probe=Box(prefs.FFprobe,bins.Probe==""?"Not found":bins.Probe).Named("FFprobe path");
        var fork=Choice(["yt-dlp","youtube-dl","yt-dlc"],prefs.Fork);
        var language=Choice(["English","Español"],prefs.Language);
        var folder=Box(output.Text).Named("Default output");
        TextBox rate=Box(prefs.Rate,"Unlimited"),retries=Box(prefs.Retries),proxy=Box(prefs.Proxy,"http://host:port");
        var ip=Choice(["Automatic","IPv4","IPv6"],prefs.IP);
        var extensions=Box(prefs.Extensions,"mxf, mpg, mts");
        var site=Check("Group by website",prefs.BySite);
        var sub=Check("Keep subdomains",prefs.Subdomain);
        var type=Check("Separate video and audio",prefs.ByMode);
        var group=Check("Separate batch folder",prefs.ByBatch);
        var date=Check("Date batch folders",prefs.Dated);
        var update=Check("Keep a private copy of yt-dlp up to date on launch and for site fixes",prefs.AutoUpdate);
        var reddit=Check("Prefer FFmpeg for v.redd.it HLS",prefs.Reddit);
        var prefer=Check("Prefer FFmpeg for all HLS",prefs.PreferFFmpeg);
        var clear=Check("Clear link after queuing",prefs.ClearUrl);
        var clearFiles=Check("Clear media files after queuing",prefs.ClearInputs);
        var hover=Check("Paste on hover if URL is empty",prefs.HoverPaste);
        var remember=Check("Remember download and encoding choices",prefs.Remember);
        var inspectFirst=Check("Inspect formats before download",prefs.InspectFirst);
        updateStatus=Text(updateMessage,13,Muted);
        void Apply()=>Guard(()=>{
            var next=prefs with {
                Output=Input.Folder(folder.Text.Trim()),Fork=fork.Value(),Downloader=dl.Text.Trim(),FFmpeg=ff.Text.Trim(),FFprobe=probe.Text.Trim(),
                Rate=rate.Text.Trim(),Retries=retries.Text.Trim(),Proxy=proxy.Text.Trim(),IP=ip.Value(),Language=language.Value(),
                Extensions=extensions.Text.Trim(),AutoUpdate=update.On(),Reddit=reddit.On(),PreferFFmpeg=prefer.On(),ClearUrl=clear.On(),
                ClearInputs=clearFiles.On(),Remember=remember.On(),HoverPaste=hover.On(),InspectFirst=inspectFirst.On(),
                BySite=site.On(),ByMode=type.On(),ByBatch=group.On(),Subdomain=sub.On(),Dated=date.On()};
            Input.Network(next);
            foreach(var path in new[]{next.Downloader,next.FFmpeg,next.FFprobe})
                if(path!="" && (!Path.IsPathFullyQualified(path)|| !File.Exists(path) || !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("Select existing .exe files or leave the path blank.");
            if(next.Extensions.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Any(ext=>!Regex.IsMatch(ext,"^[a-zA-Z0-9]{1,12}$")))
                throw new ArgumentException("Enter extensions separated by commas, without dots.");
            store.Save(next);prefs=next;bins=Resolve();
            output.Text=next.Output; pages.Clear();mediaStarts.Clear();mediaFolders.Clear();mediaInputs.Clear();
            Notify("Settings saved. Language and automatic updates apply at next launch.");
        });
        submit=Apply;
        var engineBlock=Stack(Text("Engines",18,Ink,true),
            Text("Leave a path empty for automatic detection. Explicit paths stay pinned and skip updates.",13,Muted).Space(6),
            Field("Downloader",FileField(dl)),Field("FFmpeg",FileField(ff)),Field("FFprobe",FileField(probe)),
            update.Space(12),updateStatus.Space(4));
        return Card(Stack(AppearancePicker(),Rule(),Split(Field("Downloader family",fork,0),Field("Interface language",language,0),true),
            Field("Default save folder",FileField(folder,true)),Wrap(site,sub,type,group,date).Space(12),
            Rule(),engineBlock,Rule(),
            Text("Connection",18,Ink,true),Split(Field("Rate limit (800K, 2M)",rate),Field("Retries per request",retries),true),
            Split(Field("IP version",ip),Field("Proxy",proxy),true),Wrap(reddit,prefer).Space(12),
            Rule(),Text("Workflow",18,Ink,true),Wrap(clear,clearFiles,remember,inspectFirst,hover).Space(12),
            Field("Custom conversion extensions",extensions),
            Rule(),Split(Button("Discard changes",()=>Navigate("Settings")),Button("Save settings",Apply,"check","primary"))));
    }

    FrameworkElement Help()
    {
        var list=Box("","Select List sites to query the installed downloader.",true);list.IsReadOnly=true; list.Height=184;
        var search=Box("","Filter sites");
        string[] sites=[];
        void Filter()=>list.Text=string.Join(Environment.NewLine,sites.Where(x=>x.Contains(search.Text,StringComparison.OrdinalIgnoreCase)));
        search.TextChanged+=(_,_)=>Filter();
        async void ShowSites()
        {
            try
            {
                list.Text="Reading supported sites…";
                if(bins.Downloader=="")throw new ArgumentException("Set a downloader path in Settings.");
                var cmd=new Command(bins.Downloader,["--ignore-config","--list-extractors"],AppContext.BaseDirectory);
                var raw=await Task.Run(()=>engine.Execute(cmd,_=>{},lifetime.Token,capture:true));
                sites=raw.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries);Filter();
            }
            catch(Exception e){list.Text=e.Message;}
        }
        return Card(Stack(
            Split(Row(Art.Mark(),Stack(Text("About Harbor",20,Ink,true),Text("Designed by Ashish",14,Muted)).Space(0,14)),
                Text("© Ashish. All rights reserved.",13,Muted)),
            Rule(),Text("Keyboard shortcuts",18,Ink,true),
            Text("Ctrl + L     Focus the link\nCtrl + Enter     Start the current task or save settings\nCtrl + 1 – 5     Switch workspaces\nCtrl + J     Activity\nCtrl + ,     Settings",14,Muted).Space(12),
            Rule(),Text("Supported sites",18,Ink,true),Split(search,Button("List sites",ShowSites)).Space(12),list.Space(10),
            Rule(),Text("About the tools",18,Ink,true),
            Text("A Windows interface for yt-dlp and FFmpeg. Third-party tools retain their own licenses. Only download content you have permission to use. Use trusted custom arguments and executables.",14,Muted).Space(8),
            Wrap(Button("Downloader project",()=>Open(prefs.Fork switch{"youtube-dl"=>"https://github.com/ytdl-org/youtube-dl","yt-dlc"=>"https://github.com/blackjack4494/yt-dlc",_=>"https://github.com/yt-dlp/yt-dlp"}),"","plain"),
                Button("Naming templates",()=>Open("https://github.com/yt-dlp/yt-dlp#output-template"),"","plain"),
                Button("FFmpeg",()=>Open("https://ffmpeg.org/"),"","plain")).Space(12)));
    }
}

internal static class Language
{
    public static string Current="English";
    static readonly Dictionary<string,string> Spanish=new()
    {
        ["Download"]="Descargar",["Batch"]="Lote",["Merge"]="Unir",["Convert"]="Convertir",["Tools"]="Herramientas",
        ["Activity"]="Actividad",["Settings"]="Ajustes",["Help"]="Ayuda",["New download"]="Nueva descarga",
        ["Media URL"]="Enlace",["Inspect formats"]="Ver formatos",["Paste"]="Pegar",["Custom"]="Personal",
        ["Include audio"]="Con audio",["Quality"]="Calidad",["Format"]="Formato",["Save to"]="Destino",
        ["Browse"]="Buscar",["Open folder"]="Abrir carpeta",["Sign in"]="Acceder",["More options"]="Opciones",
        ["Fewer options"]="Ocultar",["View all"]="Ver todo",["Your queue is empty"]="La cola está vacía",
        ["Downloads and conversions will appear here."]="Las descargas y conversiones aparecerán aquí.",
        ["Paste a video or playlist link"]="Pega un enlace de vídeo o lista",["Batch download"]="Descarga por lotes",
        ["Convert media"]="Convertir archivos",["Merge streams"]="Unir pistas",["Media tools"]="Herramientas",
        ["Start batch"]="Iniciar lote",["Cancel"]="Cancelar",["Retry"]="Reintentar",["Save settings"]="Guardar ajustes",
        ["Import file"]="Importar",["Links"]="Enlaces",["Add files"]="Añadir",["Output format"]="Formato de salida",
        ["Engines"]="Motores",["Connection"]="Conexión",["Interface language"]="Idioma",["Help & shortcuts"]="Ayuda y atajos",
        ["Video selection"]="Selección de vídeo",["Subtitles"]="Subtítulos",["Save subtitles"]="Guardar subtítulos",
        ["Custom arguments"]="Argumentos",["Create file"]="Crear archivo",["File name template"]="Plantilla de nombre"
    };
    public static string Translate(string value)=>Current=="Español"?Spanish.GetValueOrDefault(value,value):value;
}
