namespace Harbor.Core;

public sealed record Settings
{
    public string Output { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    public string Downloader { get; set; } = "";
    public string Fork { get; set; } = "yt-dlp";
    public string FFmpeg { get; set; } = "";
    public string FFprobe { get; set; } = "";
    public bool Glass { get; set; }
    public bool SoftenBackdrop { get; set; } = true;
    public int GlassTransparency { get; set; } = 48;
    public bool DarkMode { get; set; }
    public string Language { get; set; } = "English";
    public string Extensions { get; set; } = "";
    public string Rate { get; set; } = "";
    public string Retries { get; set; } = "10";
    public string IP { get; set; } = "Automatic";
    public string Proxy { get; set; } = "";
    public bool AutoUpdate { get; set; } = true;
    public bool PreferFFmpeg { get; set; }
    public bool Reddit { get; set; } = true;
    public bool ClearUrl { get; set; }
    public bool ClearInputs { get; set; }
    public bool HoverPaste { get; set; }
    public bool Remember { get; set; } = true;
    public bool InspectFirst { get; set; }
    public bool BySite { get; set; }
    public bool Subdomain { get; set; } = true;
    public bool ByMode { get; set; }
    public bool ByBatch { get; set; }
    public bool Dated { get; set; } = true;
    public string[] Templates { get; set; } = [];
    public Download Defaults { get; set; } = new();
    public Conversion Encoder { get; set; } = new();
}

public sealed class SettingsFile(string path)
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    public Settings Load()
    {
        if (!File.Exists(path)) return new();
        var value = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Options);
        if (value?.Defaults == null || value.Encoder == null || value.Templates == null)
            throw new InvalidDataException("Incomplete settings file.");
        return value;
    }

    public void Save(Settings value)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));
        File.Move(temp, path, true);
    }
}

public sealed record Binaries(string Downloader, string FFmpeg, string Probe)
{
    public static Binaries Find(Settings s)
    {
        var known = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "yt download", "Youtube Dowloader");
        var dirs = new[] { AppContext.BaseDirectory, Path.Combine(AppContext.BaseDirectory, "ffmpeg", "bin") }
            .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')).Append(known)
            .Select(d => d.Trim('"')).Where(Path.IsPathFullyQualified).ToArray();

        string Locate(string configured, string name, string? sibling = null)
        {
            if (configured.Length > 0)
                return Path.IsPathFullyQualified(configured) && File.Exists(configured) &&
                    configured.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? configured : "";
            return dirs.Prepend(sibling).Where(d => !string.IsNullOrEmpty(d))
                .Select(d => Path.Combine(d!, name + ".exe")).FirstOrDefault(File.Exists) ?? "";
        }
        var downloader = Locate(s.Downloader, s.Fork);
        var ffmpeg = Locate(s.FFmpeg, "ffmpeg", Path.GetDirectoryName(downloader));
        return new(downloader, ffmpeg, Locate(s.FFprobe, "ffprobe", Path.GetDirectoryName(ffmpeg)));
    }
}
