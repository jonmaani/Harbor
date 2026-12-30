namespace Harbor.Core;

public sealed record Command(string Program, IReadOnlyList<string> Args, string Folder, bool Sensitive = false)
{
    public override string ToString() => Path.GetFileName(Program);
}

public interface IRunner
{
    Task<int> Run(Command command, Action<string,bool> output, CancellationToken cancel);
}

public sealed class ProcessRunner : IRunner
{
    public async Task<int> Run(Command command, Action<string,bool> output, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var info = new ProcessStartInfo(command.Program)
        {
            WorkingDirectory = Directory.Exists(command.Folder) ? command.Folder : AppContext.BaseDirectory, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var item in command.Args) info.ArgumentList.Add(item);
        using var process = Process.Start(info) ?? throw new IOException("Could not start " + command);
        process.StandardInput.Close();
        using var registration = cancel.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(true); }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        });
        async Task Read(StreamReader stream, bool error)
        {
            while (await stream.ReadLineAsync().ConfigureAwait(false) is string line)
                output(line,error);
        }
        await Task.WhenAll(Read(process.StandardOutput,false), Read(process.StandardError,true),
            process.WaitForExitAsync()).ConfigureAwait(false);
        cancel.ThrowIfCancellationRequested();
        return process.ExitCode;
    }
}

public sealed record Transfer(double? Percent = null, string Speed = "", string Eta = "", string Phase = "Starting",
    double? BytesPerSecond=null, long? Received=null, long? Total=null, bool Estimated=false)
{
    public const string Template="download:HarborProgress|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s";
    public static string Size(double bytes)
    {
        string[] units=["B","KiB","MiB","GiB","TiB"];
        int unit=0;
        while(bytes>=1024 && unit<units.Length-1){bytes/=1024;unit++;}
        return bytes.ToString(unit==0?"0":bytes>=100?"0.0":"0.00",CultureInfo.InvariantCulture)+" "+units[unit];
    }
}

public static partial class Output
{
    private static readonly Regex DownloadLine = new(@"\[download\]\s+([\d.]+)%(?:.*?\bat\s+(\S+))?(?:\s+ETA\s+(\S+))?", RegexOptions.CultureInvariant);

    public static Transfer? Parse(string line, Transfer last, double duration)
    {
        if(line.StartsWith("HarborProgress|",StringComparison.Ordinal))
        {
            var parts=line.Split('|');
            if(parts.Length!=6)return null;
            static long? Count(string value)=>long.TryParse(value,CultureInfo.InvariantCulture,out var count)&&count>=0?count:null;
            var received=Count(parts[1]);
            var total=Count(parts[2]);
            bool estimate=total is not >0;
            if(estimate)total=Count(parts[3]);
            double? speed=double.TryParse(parts[4],CultureInfo.InvariantCulture,out var rate)&&double.IsFinite(rate)&&rate>=0?rate:null;
            double? percent=total>0 && received!=null?Math.Min(100,100d*received.Value/total.Value):null;
            string eta=Count(parts[5]) is long seconds && seconds<864000
                ?TimeSpan.FromSeconds(seconds).ToString(seconds<3600?@"mm\:ss":@"h\:mm\:ss"):"";
            return new(percent,speed.HasValue?Transfer.Size(speed.Value)+"/s":"",eta,"Downloading",speed,received,total,estimate);
        }
        var m = DownloadLine.Match(line);
        if (m.Success && double.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, out double pct))
            return new(pct, m.Groups[2].Value, m.Groups[3].Value, "Downloading");
        if (line.StartsWith("out_time_us=", StringComparison.Ordinal) &&
            long.TryParse(line.AsSpan(12), out long us) && duration > 0)
            return last with { Percent = Math.Clamp(us / 10000d / duration, 0, 100), Phase = "Processing" };
        if (line.StartsWith("speed=", StringComparison.Ordinal))
        {
            string speed = line[6..].Trim();
            string eta = "";
            if (last.Percent is double percent && double.TryParse(speed.TrimEnd('x'), CultureInfo.InvariantCulture, out double factor) && factor > 0)
                eta = TimeSpan.FromSeconds(Math.Min(864000,duration * (1 - percent / 100) / factor)).ToString(@"hh\:mm\:ss");
            return last with { Speed = speed, Eta = eta, Phase = "Processing" };
        }
        if (line.StartsWith("[Merger]") || line.StartsWith("[ExtractAudio]") || line.StartsWith("[Embed") || line.StartsWith("[VideoRemuxer]"))
            return new(Phase:"Finishing media");
        return null;
    }

}
public sealed class Engine(IRunner runner)
{
    public async Task<string> Execute(Command command, Action<Transfer> report, CancellationToken token,
        double duration = 0, bool capture = false, Action<string>? file = null)
    {
        var result = new StringBuilder();
        Transfer state = new();
        Problem? reason = null;
        bool definitive=false;
        bool missingSubs = false;
        int code = await runner.Run(command, (line,error) =>
        {
            lock (result)
            {
                if (!error && capture) { result.AppendLine(line); return; }
                if (line.StartsWith("HarborFile=", StringComparison.Ordinal)) { file?.Invoke(line[11..]); return; }
                if (Output.Parse(line, state, duration) is Transfer t) { state = t; report(t); return; }
                if (Problem.Read(line) is Problem hint)
                {
                    bool primary=line.StartsWith("ERROR",StringComparison.OrdinalIgnoreCase);
                    if(primary || !definitive && (reason==null || hint.Remedy!=Remedy.Subtitles))reason=hint;
                    definitive|=primary;
                    if (hint.Remedy==Remedy.Subtitles) missingSubs=true;
                }
            }
        }, token);
        if (code != 0 || (missingSubs && command.Args.Contains("--skip-download")))
            throw new ToolFailure(reason??Problem.Unknown,code);
        return result.ToString().Trim();
    }
}

public enum Status { Waiting, Running, Completed, Failed, Canceled }

public sealed record Work(string Name, string Folder, Func<Action<Transfer>, Action<string>, CancellationToken, Task> Run)
{
    public string MemberLink {get;init;}="";
    public Func<Session,Work>? WithSession {get;init;}
    public Func<Work>? UpdateAndRetry {get;init;}
    public static Work Download(Engine engine, Command cmd, string name, bool verify=false,
        Recovery? recovery=null,bool updateFirst=false) =>
        new(name, cmd.Folder, async (progress,file,token) =>
        {
            if (!verify) Directory.CreateDirectory(cmd.Folder);
            var result = recovery==null
                ?await engine.Execute(cmd,progress,token,capture:verify,file:file)
                :await recovery.Execute(engine,cmd,progress,token,verify,file,updateFirst);
            if (verify && result.Length == 0) throw new IOException("No playable media found.");
        }){UpdateAndRetry=recovery?.Check==null?null:()=>Download(engine,cmd,name,verify,recovery,true)};
}

public sealed class Job(Work work)
{
    public Work Work { get; internal set; } = work;
    public volatile Status State = Status.Waiting;
    public volatile Transfer Progress = new();
    public string Message = "";
    public Problem? Issue;
    public int? ExitCode;
    public int Attempt=1;
    public string FilePath = "";
    public CancellationTokenSource Stop {get;internal set;} = new();
    public bool Active => State is Status.Waiting or Status.Running;
    public Task Completion { get; internal set; } = Task.CompletedTask;
    public void Cancel()
    {
        if (State == Status.Waiting) State = Status.Canceled;
        _ = Stop.CancelAsync();
    }
}

public sealed class JobQueue
{
    private Task tail = Task.CompletedTask;
    // Enqueue on the UI thread. One worker keeps batches ordered and avoids encoding contention.
    public Job Add(Work work)
    {
        var job = new Job(work);
        Schedule(job,work);
        return job;
    }
    public bool Retry(Job job,bool update=false,Session? session=null)
    {
        if(job.Active || !job.Completion.IsCompleted || job.State==Status.Completed)return false;
        if(session!=null && job.Work.WithSession!=null)job.Work=job.Work.WithSession(session);
        var work=update?job.Work.UpdateAndRetry?.Invoke():job.Work;
        if(work==null)return false;
        job.Stop.Dispose();job.Stop=new();
        job.Progress=new();job.Message=job.FilePath="";job.Issue=null;job.ExitCode=null;
        job.State=Status.Waiting;job.Attempt++;
        Schedule(job,work);
        return true;
    }
    void Schedule(Job job,Work work)
    {
        var previous = tail;
        job.Completion = tail = Task.Run(async () =>
        {
            await previous;
            try
            {
                job.Stop.Token.ThrowIfCancellationRequested();
                job.State = Status.Running;
                await work.Run(t => job.Progress = t, path => job.FilePath = path, job.Stop.Token);
                job.State = Status.Completed;
            }
            catch (OperationCanceledException) when (job.Stop.IsCancellationRequested) { job.State = Status.Canceled; }
            catch (Exception ex)
            {
                if(job.Stop.IsCancellationRequested){job.State=Status.Canceled;return;}
                if(ex is ToolFailure failed)job.ExitCode=failed.ExitCode;
                job.Issue=ex switch {
                    ToolFailure failure=>failure.Issue,
                    UnauthorizedAccessException=>new("Harbor cannot write to the folder.","Choose a writable location and start a new job."),
                    System.ComponentModel.Win32Exception=>new("The media tool could not start.","Verify the executable paths in Settings and submit the job again."),
                    IOException io when (io.HResult & 65535)==112=>new("The drive is full.","Free space and retry."),
                    IOException io when (io.HResult & 65535) is 80 or 183=>new("The output already exists.","Choose a different file name and submit the job again."),
                    _=>new("The job could not finish.","Check the source, destination and selected options before retrying.")
                };
                job.Message=job.Issue.ToString();
                job.State=Status.Failed;
            }
        });
    }
}
