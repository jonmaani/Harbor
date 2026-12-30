namespace Harbor.Core;

public sealed record Conversion
{
    public string Mode { get; init; } = "Automatic";
    public string VideoRate { get; init; } = "";
    public string AudioRate { get; init; } = "192";
    public string Preset { get; init; } = "medium";
    public string Profile { get; init; } = "Automatic";
    public string Crf { get; init; } = "21";
    public bool FastStart { get; init; } = true;
    public string Extension { get; init; } = "mp4";
}

public static class Media
{
    public static void Validate(Conversion c)
    {
        foreach (var rate in new[] { c.AudioRate, c.VideoRate })
            if (rate != "" && (!int.TryParse(rate, out int n) || n < 1)) throw new ArgumentException("Enter a positive bitrate in kbps.");
        if (c.Crf != "" && (!int.TryParse(c.Crf, out int crf) || crf is < 0 or > 51))
            throw new ArgumentException("CRF must be between 0 and 51.");
        if (!Regex.IsMatch(c.Extension, "^[a-zA-Z0-9]{1,12}$")) throw new ArgumentException("Select a file extension without a dot.");
    }

    public static Command Build(Binaries b, string input, string dest, Conversion c, string extra = "", string second = "")
    {
        Validate(c);
        if (b.FFmpeg == "") throw new ArgumentException("Choose ffmpeg.exe in Settings.");
        if (!File.Exists(input) || !Path.IsPathFullyQualified(input)) throw new ArgumentException("Select an existing input file.");
        var ext = Path.GetExtension(dest).TrimStart('.').ToLowerInvariant();
        if (!Path.IsPathFullyQualified(dest) || ext == "") throw new ArgumentException("Specify a full output path including an extension.");
        var args = new List<string> { "-hide_banner","-nostdin","-n","-progress","pipe:1","-nostats","-i",input };
        void Pair(string flag, string value) { if (value != "") args.AddRange([flag,value]); }
        bool audio = ext is "mp3" or "aac" or "m4a" or "wav" or "opus" or "ogg" or "flac" or "wma" or "aiff";
        var mode = c.Mode == "Automatic" ? (audio ? "Audio" : ext is "mp4" or "mkv" or "mov" or "webm" ? "Video" : "Auto FFmpeg") : c.Mode;
        switch (mode)
        {
            case "Merge": case "Mix audio":
                if (!File.Exists(second) || !Path.IsPathFullyQualified(second)) throw new ArgumentException("Choose a second input containing audio.");
                Pair("-i",second);
                if (mode == "Merge") args.AddRange(["-map","0:v:0","-map","1:a:0","-c","copy"]);
                else
                {
                    args.AddRange(["-filter_complex","[0:a:0][1:a:0]amix=inputs=2:duration=longest[mix]"]);
                    if (!audio) args.AddRange(["-map","0:v:0?","-c:v","copy"]);
                    Pair("-map","[mix]");
                }
                break;
            case "Remove audio": args.AddRange(["-map","0:v:0","-an","-c:v","copy"]); break;
            case "Extract audio": args.AddRange(["-map","0:a:0","-vn","-c:a","copy"]); break;
            case "GIF":
                Pair("-filter_complex","[0:v]fps=15,scale='min(640,iw)':-1:flags=lanczos,split[x][y];[x]palettegen[p];[y][p]paletteuse");
                args.AddRange(["-an","-loop","0"]);
                break;
            case "Video":
                if (audio) throw new ArgumentException("Choose a video container or switch to Audio.");
                args.AddRange(["-map","0:v:0","-map","0:a:0?"]);
                if (ext == "webm") args.AddRange(["-c:v","libvpx-vp9","-c:a","libopus"]);
                else
                {
                    args.AddRange(["-c:v","libx264","-pix_fmt","yuv420p","-c:a","aac"]);
                    if (c.Preset != "Automatic") Pair("-preset",c.Preset);
                    if (c.Profile != "Automatic") Pair("-profile:v",c.Profile);
                }
                if (c.VideoRate != "") Pair("-b:v",c.VideoRate+"k");
                else if (c.Crf != "") { Pair("-crf",c.Crf); if (ext == "webm") Pair("-b:v","0"); }
                if (c.FastStart && ext is "mp4" or "mov") Pair("-movflags","+faststart");
                goto case "Audio";
            case "Audio":
                if (mode == "Audio") args.AddRange(["-map","0:a:0","-vn"]);
                if (c.AudioRate != "" && ext is not ("wav" or "flac" or "aiff")) Pair("-b:a",c.AudioRate+"k");
                break;
            case "Custom" when string.IsNullOrWhiteSpace(extra): throw new ArgumentException("Enter FFmpeg arguments or choose Auto FFmpeg.");
            case "Custom": case "Auto FFmpeg": break;
            default: throw new ArgumentException("Unknown media operation.");
        }
        args.AddRange(Input.Arguments(extra));
        args.Add(dest);
        return new(b.FFmpeg,args,Input.Folder(Path.GetDirectoryName(dest)!),extra != "");
    }

    public static Work Plan(Engine engine, Binaries b, string input, string dest, Conversion c, string extra = "", string second = "")
    {
        var command = Build(b,input,dest,c,extra,second);
        if (File.Exists(dest)) throw new ArgumentException("That file already exists. Choose another output name.");
        return new(c.Mode + "  ·  " + Path.GetFileName(input), command.Folder, async (report,file,token) =>
        {
            Directory.CreateDirectory(command.Folder);
            var temp = Path.Combine(command.Folder,".harbor-" + Guid.NewGuid().ToString("N") + Path.GetExtension(dest));
            double duration = 0;
            if (b.Probe != "")
            {
                var probe = new Command(b.Probe,["-v","error","-show_entries","format=duration","-of","csv=p=0",input],command.Folder);
                try { double.TryParse(await engine.Execute(probe,report,token,capture:true),CultureInfo.InvariantCulture,out duration); }
                catch (IOException) { /* A stream may lack duration. FFmpeg can still process it. */ }
            }
            try
            {
                await engine.Execute(command with { Args = command.Args.SkipLast(1).Append(temp).ToArray() },report,token,duration);
                token.ThrowIfCancellationRequested();
                if (!File.Exists(temp) || new FileInfo(temp).Length == 0) throw new IOException("FFmpeg produced no media.");
                File.Move(temp,dest,false);
                file(dest);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        });
    }
}
