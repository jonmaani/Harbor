namespace Harbor.Core;

public readonly record struct MediaSize(double? Bytes, bool Estimated=false)
{
    public override string ToString()
    {
        if(Bytes is not double n || !double.IsFinite(n) || n<=0)return "Unknown";
        var unit=n>=1_000_000_000 ? "GB":"MB";
        double amount=n/(unit=="GB"?1_000_000_000:1_000_000);
        string value=amount<.01?"<0.01":amount.ToString("F2",CultureInfo.InvariantCulture);
        return (Estimated?"≈ ":"")+value+" "+unit;
    }

    public static MediaSize operator +(MediaSize a, MediaSize b)=>
        new(a.Bytes+b.Bytes,a.Estimated||b.Estimated);
}

public sealed record StreamOption(string Id,string Container,string Codec,string Detail,int Height,
    double Fps,double Rate,bool AudioOnly,bool Silent,MediaSize Size,string Tooltip)
{
    public string Quality => AudioOnly ? Rate>0?$"{Rate:0} kbps":"Audio" :
        Height>0?$"{Height}p": "Video";
    public string Selector(StreamOption? audio) =>
        Silent && audio?.AudioOnly==true ? Id+"+"+audio.Id : Id;
    public string Summary => $"{Quality} · {Container} · {Codec} · {Detail} · {Size}";
    public override string ToString()=>Summary;
}

public sealed record MediaFormats(string Title,string Info,string Description,StreamOption[] Video,
    StreamOption[] Audio,MediaSize Suggested)
{
    static string Get(JsonElement item,string key)=>item.ValueKind==JsonValueKind.Object &&
        item.TryGetProperty(key,out var value)?value.ToString():"";
    static double Number(JsonElement item,string key)=>double.TryParse(Get(item,key),CultureInfo.InvariantCulture,
        out var n) && double.IsFinite(n) && n>0?n:0;
    static string CodecName(string codec)=>codec.ToLowerInvariant().Split('.')[0] switch
    {
        "av01"=>"AV1","avc1" or "h264"=>"H.264","hev1" or "hvc1" or "hevc"=>"H.265",
        "vp09" or "vp9"=>"VP9","mp4a"=>"AAC","opus"=>"Opus","vorbis"=>"Vorbis",
        "" or "none"=>"—",var name=>name.ToUpperInvariant()
    };
    static MediaSize SizeOf(JsonElement f,double duration)
    {
        var exact=Number(f,"filesize");
        if(exact>0)return new(exact);
        var estimate=Number(f,"filesize_approx");
        if(estimate<=0)estimate=Bitrate(f)*1000*duration/8;
        return estimate>0?new(estimate,true):default;
    }
    static double Bitrate(JsonElement f)=>Number(f,"tbr") is >0 and var total?total:Number(f,"abr")+Number(f,"vbr");

    public static MediaFormats Parse(string json)
    {
        using var doc=JsonDocument.Parse(json);
        var media=doc.RootElement;
        if(media.TryGetProperty("entries",out var entries)&&entries.ValueKind==JsonValueKind.Array)
        {
            media=entries.EnumerateArray().FirstOrDefault(e=>e.ValueKind==JsonValueKind.Object);
            if(media.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("This playlist has no available items.");
        }
        var duration=Get(media,"is_live")=="True"?0:Number(media,"duration");
        var candidates=new List<StreamOption>();
        if(media.TryGetProperty("formats",out var formats)&&formats.ValueKind==JsonValueKind.Array)
        foreach(var f in formats.EnumerateArray())
        {
            var id=Get(f,"format_id");
            var video=Get(f,"vcodec");
            var audio=Get(f,"acodec");
            var ext=Get(f,"ext").ToUpperInvariant();
            if(id=="" || ext=="MHTML" || video=="none" && audio=="none")continue;
            bool audioOnly=video=="none" || Get(f,"resolution")=="audio only" ||
                video=="" && ext is "M4A" or "MP3" or "FLAC" or "OPUS" or "WAV" or "AAC";
            bool silent=!audioOnly && audio=="none";
            string codec=CodecName(audioOnly?audio:video);
            var rate=Bitrate(f);
            var fps=Number(f,"fps");
            int height=(int)Number(f,"height");
            if(height==0 && int.TryParse(Get(f,"resolution").Split('x').LastOrDefault(),out int parsed))height=parsed;
            var language=Get(f,"language");
            bool drc=id.EndsWith("-drc",StringComparison.OrdinalIgnoreCase)||Get(f,"format_note").Contains("DRC",StringComparison.OrdinalIgnoreCase);
            string detail=audioOnly?string.Join(" · ",new[]{language,drc?"DRC":"Standard"}.Where(s=>s!="")):
                (fps>0?$"{fps:0.##} fps · ":"")+(silent?"Video only":audio==""?"Auto":"With audio");
            var tooltip=string.Join("  ·  ",new[]{"ID "+id,Get(f,"resolution"),video,audio,
                rate>0?$"{rate:0.##} kbps":"",Get(f,"format_note")}.Where(s=>s!="" && s!="none").Distinct());
            candidates.Add(new(id,ext,codec,detail,height,fps,rate,audioOnly,silent,SizeOf(f,duration),tooltip));
        }
        var videos=candidates.Where(f=>!f.AudioOnly).OrderByDescending(f=>f.Height).ThenByDescending(f=>f.Fps)
            .ThenByDescending(f=>f.Rate).ThenBy(f=>f.Container).ThenBy(f=>f.Id).ToArray();
        var tracks=candidates.Where(f=>f.AudioOnly).OrderByDescending(f=>Math.Round(f.Rate))
            .ThenBy(f=>f.Detail.Contains("DRC")).ThenByDescending(f=>f.Rate).ThenBy(f=>f.Id).ToArray();
        var suggested=SizeOf(media,duration);
        if(media.TryGetProperty("requested_formats",out var chosen)&&chosen.ValueKind==JsonValueKind.Array && chosen.GetArrayLength()>0)
            suggested=chosen.EnumerateArray().Select(f=>SizeOf(f,duration)).Aggregate((a,b)=>a+b);
        var published=DateOnly.TryParseExact(Get(media,"upload_date"),"yyyyMMdd",CultureInfo.InvariantCulture,
            DateTimeStyles.None,out var date)?date.ToString("MMM d, yyyy",CultureInfo.InvariantCulture):"";
        var views=Number(media,"view_count");
        var info=string.Join("   ·   ",new[]{Get(media,"uploader"),Get(media,"duration_string"),published,
            views>0?views.ToString("N0",CultureInfo.InvariantCulture)+" views":""}.Where(x=>x!=""));
        return new(Get(media,"title"),info,Get(media,"description"),videos,tracks,suggested);
    }
}
