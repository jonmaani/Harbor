namespace Harbor.Core;

public sealed record Download
{
    public string Mode { get; init; } = "Video";
    public string Quality { get; init; } = "Best available";
    public string Format { get; init; } = "Automatic";
    public bool Sound { get; init; } = true;
    public string Template { get; init; } = "%(title)s [%(id)s].%(ext)s";
    public bool Subs { get; init; }
    public bool AutoSubs { get; init; }
    public bool EmbedSubs { get; init; }
    public string Languages { get; init; } = "en";
    public string SubFormat { get; init; } = "best";
    public bool Metadata { get; init; }
    public bool Info { get; init; }
    public bool Thumbnail { get; init; }
    public bool EmbedArt { get; init; }
    public bool Description { get; init; }
    public bool Keep { get; init; }
    public bool Annotations { get; init; }
}

public sealed class Session
{
    public string User = "", Password = "", Factor = "", VideoPassword = "", Cookies = "", Browser = "";
    public bool Netrc;
    public bool YouTubeOnly { get; private init; }
    public static Session YouTube(string browser,string profile,string file)
    {
        if(browser=="File")
        {
            if(!File.Exists(file))throw new ArgumentException("Select your existing YouTube cookies file.");
            return new(){Cookies=file,YouTubeOnly=true};
        }
        if(browser is not ("Chrome" or "Edge" or "Firefox" or "Brave" or "Opera" or "Vivaldi"))
            throw new ArgumentException("Choose the browser you signed into.");
        if(profile.IndexOfAny(['\r','\n','\0'])>=0)throw new ArgumentException("Invalid profile name.");
        return new(){Browser=browser.ToLowerInvariant()+(profile==""?"":":"+profile),YouTubeOnly=true};
    }
    public static bool IsYouTube(string link)=>Uri.TryCreate(link,UriKind.Absolute,out var site) &&
        site.Scheme=="https" && site.UserInfo=="" && site.IsDefaultPort &&
        site.IdnHost is "youtube.com" or "www.youtube.com" or "m.youtube.com" or "music.youtube.com" or "youtu.be";
    public bool Active => Netrc || new[] { User, Password, Factor, VideoPassword, Cookies, Browser }.Any(x => x != "");
}

public sealed record Request(string Url, Download Options, Session Auth, string Extra = "",
    string Selection = "Single video", string Items = "", string FormatId = "", string Batch = "", bool Archive = false);

public static class Input
{
    public static Uri Url(string raw)
    {
        if (raw.Any(char.IsWhiteSpace) || !Uri.TryCreate(raw, UriKind.Absolute, out var url) ||
            url.Scheme is not ("http" or "https") || url.UserInfo != "" || url.Host.Length == 0)
            throw new ArgumentException("Enter a complete http or https link without spaces or credentials.");
        return url;
    }

    public static string ArchiveId(string raw)
    {
        if (Regex.IsMatch(raw, @"^[\w-]{11}$", RegexOptions.ECMAScript)) return raw;
        var u = Url(raw);
        string id = u.Host switch
        {
            "youtu.be" => u.AbsolutePath.Trim('/'),
            "youtube.com" or "www.youtube.com" or "m.youtube.com" => Regex.Match(u.PathAndQuery,
                @"(?:[?&]v=|/shorts/|/embed/|/live/)([a-zA-Z0-9_-]{11})(?:[&/?]|$)").Groups[1].Value,
            _ => ""
        };
        if (!Regex.IsMatch(id, "^[a-zA-Z0-9_-]{11}$")) throw new ArgumentException("Use a YouTube video link or 11-character ID.");
        return id;
    }

    public static string Folder(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\.\") ||
            path.IndexOfAny(['*','?','"','<','>','|']) >= 0 || File.Exists(path))
            throw new ArgumentException("Choose an absolute output folder, for example C:\\Media.");
        return Path.GetFullPath(path);
    }

    public static IEnumerable<string> Arguments(string line)
    {
        var token = new StringBuilder();
        char quote = '\0';
        bool started = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quote == '\0' && char.IsWhiteSpace(c))
            {
                if (started) yield return token.ToString();
                started = false;
                token.Clear();
                continue;
            }
            started = true;
            if (quote == c) quote = '\0';
            else if (quote == '\0' && c is '\'' or '"') quote = c;
            else if (c == '\\' && i + 1 < line.Length && line[i + 1] == quote) token.Append(line[++i]);
            else token.Append(c);
        }
        if (quote != '\0') throw new ArgumentException("Close the quoted argument.");
        if (started) yield return token.ToString();
    }

    public static void Network(Settings s)
    {
        if (s.Rate != "" && !Regex.IsMatch(s.Rate, @"^[1-9]\d*(?:\.\d+)?[KMGTkmgt]?$"))
            throw new ArgumentException("Use a positive rate such as 800K or 2M.");
        if (!int.TryParse(s.Retries, out int n) || n < 0) throw new ArgumentException("Retries must be zero or a positive integer.");
        if (s.Proxy != "" && (!Uri.TryCreate(s.Proxy, UriKind.Absolute, out var u) ||
            u.Scheme is not ("http" or "https" or "socks4" or "socks5" or "socks5h") ||
            u.Host == "" || u.UserInfo != "" || u.Query != "" || u.Fragment != "" || u.AbsolutePath != "/"))
            throw new ArgumentException("Use a proxy like socks5://localhost:1080 without credentials.");
    }
}

public static class YtDlp
{
    public static Command AccessCheck(Settings settings,Binaries tools,string target,Session session)
    {
        if(!session.YouTubeOnly || !Session.IsYouTube(target))
            throw new ArgumentException("Choose a YouTube session and paste an HTTPS YouTube video link.");
        return Build(settings,tools,new(target,new(),session),verify:true,access:true);
    }

    public static string AccessReport(string output)
    {
        var match=Regex.Match(output,@"(?m)^HarborAccess\|[A-Za-z0-9_-]{11}\|([a-zA-Z_]+)\r?$");
        if(!match.Success)throw new InvalidDataException("No playable YouTube video was found. Check the video link and profile.");
        return match.Groups[1].Value switch
        {
            "subscriber_only" or "premium_only" or "needs_auth" or "private"=>"yt-dlp found a restricted video stream with this session.",
            "public" or "unlisted"=>"This video is accessible without membership. Check a members-only link to test your account.",
            _=>"yt-dlp can read this link. The site did not confirm whether it requires a membership."
        };
    }

    public static Command Build(Settings s, Binaries b, Request r, bool inspect = false, bool verify = false, bool access=false)
    {
        Input.Network(s);
        if (b.Downloader == "") throw new ArgumentException("Choose the downloader executable in Settings.");
        var o = r.Options;
        var url = r.Archive ? "ytarchive:" + Input.ArchiveId(r.Url) : r.Url;
        var host = r.Archive ? "web.archive.org" : Input.Url(url).Host;
        bool modern = s.Fork == "yt-dlp";
        var auth = r.Auth.YouTubeOnly && (r.Archive || !Session.IsYouTube(url)) ? new Session() : r.Auth;
        if(auth.YouTubeOnly && !modern)throw new ArgumentException("Select yt-dlp in Settings for your YouTube session.");
        if(auth.YouTubeOnly && !inspect && !verify && !string.IsNullOrWhiteSpace(r.Extra))
            throw new ArgumentException("Clear extra commands while using a YouTube session.");
        if (!modern && (r.Archive || auth.Browser != "")) throw new ArgumentException("Choose yt-dlp for archives or browser cookies.");
        var a = new List<string> { "--ignore-config", "--no-cache-dir", "--no-color", "--encoding", "utf-8" };
        void Pair(string key, string value) { if (value != "") a.AddRange([key, value]); }
        void Flag(bool on, string flag) { if (on) a.Add(flag); }
        var deno=Path.Combine(AppContext.BaseDirectory,"deno.exe");
        if(modern && File.Exists(deno))Pair("--js-runtimes","deno:"+deno);
        Pair("--limit-rate", s.Rate);
        Pair("--retries", s.Retries);
        Pair("--proxy", s.Proxy);
        Flag(s.IP == "IPv4", "--force-ipv4");
        Flag(s.IP == "IPv6", "--force-ipv6");
        if (b.FFmpeg != "") Pair("--ffmpeg-location", b.FFmpeg);
        if (s.PreferFFmpeg || (s.Reddit && host == "v.redd.it" && b.FFmpeg != "")) a.Add("--hls-prefer-ffmpeg");
        if (Session.IsYouTube(url) && auth.Active && !auth.YouTubeOnly)
            throw new ArgumentException("Use Sign in → YouTube. Enter your Google password only in your browser.");
        if (auth.User != "" && auth.Password == "") throw new ArgumentException("Enter the password for this account.");
        if (auth.Cookies != "" && !File.Exists(auth.Cookies)) throw new ArgumentException("Select an existing cookies file.");
        Pair("--username", auth.User);
        Pair("--password", auth.Password);
        Pair("--twofactor", auth.Factor);
        Pair("--video-password", auth.VideoPassword);
        Pair("--cookies", auth.Cookies);
        Pair("--cookies-from-browser", auth.Browser);
        Flag(auth.Netrc, "--netrc");
        string folder = Input.Folder(s.Output);
        if (inspect || verify)
        {
            a.AddRange(["--no-playlist", "--playlist-end", "1", "--simulate"]);
            if(access)a.AddRange(["--no-plugin-dirs","--print","HarborAccess|%(id)s|%(availability)s"]);
            else a.Add(inspect ? "--dump-single-json" : "--get-id");
        }
        else
        {
            a.AddRange(["--newline", "--no-overwrites"]);
            Flag(modern, "--windows-filenames");
            if (modern) a.AddRange(["--progress","--progress-template",Transfer.Template,"--print","after_move:HarborFile=%(filepath)s", "--no-simulate"]);
            if (s.ByBatch && r.Batch != "") folder = Path.Combine(folder, s.Dated ? "Batch " + r.Batch : "Batch");
            if (s.BySite)
            {
                var site = s.Subdomain ? host : Regex.Replace(host, @"^(?:www\.|[^.]+\.(?=[^.]+\.[^.]+$))", "");
                folder = Path.Combine(folder, site.Replace(':','_'));
            }
            if (s.ByMode) folder = Path.Combine(folder, o.Mode);
            if (string.IsNullOrWhiteSpace(o.Template) || o.Template.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || o.Template is "." or "..")
                throw new ArgumentException("Enter a file name template without folder separators or reserved characters.");
            Pair("-o", Path.Combine(folder.Replace("%", "%%"), o.Template));
            Selection(a, r);
            if (b.FFmpeg == "" && (o.Mode == "Audio" || o.EmbedSubs || o.EmbedArt || o.Metadata ||
                (o.Mode == "Video" && o.Format != "Automatic") || r.FormatId.Contains('+')))
                throw new ArgumentException("This choice needs FFmpeg. Set its path in Settings or use automatic video.");
            if (r.FormatId != "") Pair("-f", r.FormatId);
            else if (o.Mode == "Video")
            {
                var cap = Regex.Match(o.Quality, @"^\d+").Value;
                string filter = cap == "" ? "" : $"[height<={cap}]";
                string rank = o.Quality == "Worst" ? "worst" : "best";
                string selector = rank + "video" + filter;
                if (o.Sound)
                    selector = (b.FFmpeg == "" ? "" : selector + "+" + rank + "audio/") + rank + filter;
                Pair("-f", selector);
            }
            if (o.Mode == "Video" && o.Format != "Automatic")
            {
                var ext = o.Format.ToLowerInvariant();
                if (modern && ext is "mp4" or "mkv" or "webm") Pair("--merge-output-format", ext);
                Pair(modern ? "--remux-video" : "--recode-video", ext);
            }
            if (o.Mode == "Audio")
            {
                if (r.FormatId == "") Pair("-f", o.Quality == "Worst" ? "worstaudio/worst" : "bestaudio/best");
                a.Add("-x");
                Pair("--audio-format", o.Format == "Automatic" ? "best" : o.Format.ToLowerInvariant());
                Pair("--audio-quality", o.Quality switch {
                    "Best available" => "0", "Worst" => "9", _ => o.Quality.Replace("VBR ", "") });
            }
            Flag(o.Mode == "Subtitles", "--skip-download");
            if (o.Subs || o.AutoSubs || o.EmbedSubs || o.Mode == "Subtitles")
            {
                Flag(o.Subs || !o.AutoSubs || o.Mode == "Subtitles", modern?"--write-subs":"--write-sub");
                Flag(o.AutoSubs, modern?"--write-auto-subs":"--write-auto-sub");
                Pair(modern ? "--sub-langs" : "--sub-lang", o.Languages);
                Pair("--sub-format", o.SubFormat);
                Flag(o.EmbedSubs && o.Mode != "Subtitles", "--embed-subs");
            }
            Flag(o.Thumbnail, "--write-thumbnail");
            Flag(o.EmbedArt, "--embed-thumbnail");
            Flag(o.Info, "--write-info-json");
            Flag(o.Description, "--write-description");
            Flag(o.Metadata, "--add-metadata");
            Flag(o.Keep, "--keep-video");
            Flag(o.Annotations, "--write-annotations");
            if (o.Mode == "Custom" && string.IsNullOrWhiteSpace(r.Extra)) throw new ArgumentException("Enter custom downloader arguments.");
            a.AddRange(Input.Arguments(r.Extra));
        }
        a.AddRange(["--", url]);
        return new(b.Downloader, a, folder, auth.Active || r.Extra != "" || s.Proxy != "" || url.Contains('?'));
    }

    static void Selection(List<string> a, Request r)
    {
        string v = r.Items;
        a.Add(r.Selection == "Single video" ? "--no-playlist" : "--yes-playlist");
        switch (r.Selection)
        {
            case "Single video": case "Entire playlist": break;
            case "Range":
                var ends = v.Split('-');
                if (ends.Length != 2 || !int.TryParse(ends[0], out int start) || !int.TryParse(ends[1], out int end) ||
                    start < 1 || end < start) throw new ArgumentException("Enter a range such as 2-8.");
                a.AddRange(["--playlist-start", ends[0], "--playlist-end", ends[1]]);
                break;
            case "Items":
                if (!Regex.IsMatch(v, @"^[1-9]\d*(?:-[1-9]\d*)?(?:,[1-9]\d*(?:-[1-9]\d*)?)*$"))
                    throw new ArgumentException("Enter playlist items such as 1,3,5-8.");
                a.AddRange(["--playlist-items", v]);
                break;
            default:
                if (!DateOnly.TryParseExact(v, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    throw new ArgumentException("Use a valid date in YYYYMMDD format.");
                a.AddRange([r.Selection switch { "Before date" => "--datebefore", "After date" => "--dateafter", _ => "--date" }, v]);
                break;
        }
    }
}
