namespace Harbor.Core;

public enum Remedy { Review, RetryConnection, CheckVersion, SignIn, Subtitles }

// Only curated text crosses the boundary from process output into the UI or log.
public sealed record Problem(string Cause,string Advice,Remedy Remedy=Remedy.Review)
{
    public override string ToString()=>Cause+" "+Advice;
    public static Problem Unknown=>new("The tool stopped without a clear reason.",
        "Check the link or input file and try the default format. See the log for the exit code.");

    public static Problem? Read(string line)
    {
        bool Has(string token)=>line.Contains(token,StringComparison.OrdinalIgnoreCase);
        bool Http(int n)=>Has("HTTP Error "+n)||Has("HTTP "+n)||Has("ERROR "+n)||Has($"status code {n}");
        if(Has("members-only") || Has("members only") || Has("join this channel") || Has("members of this channel"))
            return new("This video needs a channel membership.","Use Sign in to check access with a profile on the required membership tier.",Remedy.SignIn);
        if(Has("cookie database") || Has("decrypt cookie") || Has("cookie file must") || Has("does not look like a netscape") || Has("failed to load cookies") || Has("could not copy chrome cookie"))
            return new("yt-dlp could not read the browser session.","Close the browser, check the profile or choose a valid Netscape cookies file in Sign in.",Remedy.SignIn);
        if(Has("not a bot") || Has("not a robot"))
            return new("YouTube needs a browser check.","Open the page, finish the check, then use Sign in to check access again.",Remedy.SignIn);
        if(Has("private video") || Has("login required") || Has("sign in") || Has("authentication required") || Http(401) || Has("cookies are no longer valid"))
            return new("This link needs a valid sign-in.","Check access in your browser, then use Sign in.",Remedy.SignIn);
        if(Has("copyright") || Has("has been removed") || Has("deleted by") || Has("no longer available"))
            return new("The provider has removed or restricted this media.","Check the original page. Harbor cannot restore unavailable media.");
        if(Has("drm protected") || Has("drm-protected") || Has("protected by drm"))
            return new("This stream is copy protected.","Use the provider’s official offline option if available.");
        if(Has("in your country") || Has("in your location") || Has("geo-restricted"))
            return new("The provider limits access by region.","Check availability on the provider’s site.");
        if(Http(429) || Has("too many requests") || Has("rate limit exceeded"))
            return new("The site is limiting requests.","Wait before retrying. Pause the rest of the batch if needed.");
        if(Has("proxyerror") || Has("connect to proxy") || Has("proxy authentication") || Http(407))
            return new("The proxy did not connect.","Check the proxy in Settings or clear it and start a new download.");
        if(Has("certificate verify failed") || Has("certificate has expired"))
            return new("The secure connection could not be verified.","Check your computer clock and network certificate.");
        if(Has("network is unreachable") || Has("network is down") || Has("winerror 10051") || Has("winerror 10050"))
            return new("The network is unreachable.","Reconnect to Wi-Fi or Ethernet, then retry.",Remedy.RetryConnection);
        if(Has("getaddrinfo failed") || Has("name resolution") || Has("unable to resolve") || Has("name or service not known") || Has("failed to resolve"))
            return new("The site address could not be resolved.","Check the link and your internet or DNS connection, then retry.",Remedy.RetryConnection);
        if(Has("timed out") || Has("timeout") || Http(408) || Http(504))
            return new("The connection timed out.","Check your connection. If other sites work, retry in a few minutes.",Remedy.RetryConnection);
        if(Http(500) || Http(502) || Http(503) || Has("service unavailable"))
            return new("The site is temporarily unavailable.","Give the server a few minutes, then retry.",Remedy.RetryConnection);
        if(Has("connection reset") || Has("connection aborted") || Has("remote end closed") || Has("connection refused") || Has("incomplete read") || Has("incompleteread"))
            return new("The connection was interrupted.","Check your network and retry. yt-dlp can usually resume a partial file.",Remedy.RetryConnection);
        if(Has("signature extraction failed") || Has("nsig extraction failed") || Has("unable to extract") || Has("please update") || Has("update to the latest") || Has("extractor is broken"))
            return new("yt-dlp could not read the page.","A newer yt-dlp may support this site. Check for an update.",Remedy.CheckVersion);
        if(Has("javascript runtime") || Has("challenge solving failed") || Has("challenge solver"))
            return new("The site needs a JavaScript challenge check.","Check the JavaScript runtime and challenge solver setup for yt-dlp.");
        if(Http(403) || Has("403 forbidden"))
            return new("Access denied by the site.","Check the page in your browser. Use Sign in if needed or paste a fresh link.");
        if(Has("unsupported url"))
            return new("yt-dlp does not recognize this link.","Use the original media page. Check supported sites under Help.");
        if(Has("requested format") || Has("no video formats") || Has("no formats found") || Has("only images are available"))
            return new("The selected stream is unavailable.","Inspect formats again or try Automatic with audio enabled.");
        if(Has("not available") || Http(404) || Has("video unavailable") || Has("not found on this server"))
            return new("This media is unavailable.","Check the original page and paste a current link.");
        if(Has("no space left") || Has("not enough space") || Has("disk full") || Has("winerror 112"))
            return new("The destination drive is full.","Free space and retry, or start a new job in another folder.");
        if(Has("permission denied") || Has("access is denied") || Has("winerror 5]"))
            return new("The file or folder cannot be accessed.","Close any app using the file or choose a writable output folder.");
        if(Has("file name too long") || Has("filename or extension is too long") || Has("winerror 206"))
            return new("The output path is too long.","Choose a shorter file name template or a folder closer to the drive root.");
        if(Has("ffmpeg not found") || Has("ffmpeg is not installed") || Has("ffprobe and ffmpeg not found") || Has("ffmpeg-location does not exist"))
            return new("yt-dlp could not find FFmpeg.","Set its path in Settings, then submit the job again.");
        if(Has("matches no streams") || Has("does not contain any stream"))
            return new("An audio or video track is missing.","Check that the input contains the track you chose.");
        if(Has("could not write header") || Has("not currently supported") || Has("incompatible with output codec"))
            return new("These tracks do not fit the output format.","Choose MKV or convert the tracks before merging.");
        if(Has("unknown encoder") || Has("encoder not found"))
            return new("FFmpeg lacks the requested encoder.","Choose another format or check your FFmpeg build.");
        if(Has("no such option") || Has("unrecognized option") || Has("unknown option"))
            return new("The tool does not recognize an option.","Review Expert controls and the selected engine in Settings.");
        if(Has("invalid data") || Has("invalid argument"))
            return new("The tool rejected the input or options.","Check that the source file plays and try automatic settings.");
        if(Has("no subtitles") || Has("no matching subtitles") || Has("no captions") || Has("no automatic captions"))
            return new("No matching subtitles were found.","Try another language or enable automatic captions.",Remedy.Subtitles);
        if(Has("unable to download webpage") || Has("unable to download api page") || Has("network error") || Has("unable to connect"))
            return new("The site could not be reached.","Check that the link opens in your browser and retry.",Remedy.RetryConnection);
        return null;
    }
}

public sealed class ToolFailure(Problem issue,int code):IOException(issue.ToString())
{
    public Problem Issue {get;}=issue;
    public int ExitCode {get;}=code;
}
