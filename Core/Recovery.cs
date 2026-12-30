namespace Harbor.Core;

public sealed record EngineVersion(string Path,string Version,bool Changed)
{
    public override string ToString()=>(Changed?"Updated":"Up to date")+"  ·  "+Version;
}

// Only safe, repeatable downloads opt in. Keep the original argument array for every attempt.
public sealed record Recovery(Func<CancellationToken,Task<EngineVersion>>? Check=null,
    bool Automatic=true, bool RetryNetwork=true)
{
    public const int MaxRetries=3;
    public Func<TimeSpan,CancellationToken,Task> Delay {get;init;}=Task.Delay;

    public async Task<string> Execute(Engine engine,Command command,Action<Transfer> report,
        CancellationToken token,bool capture,Action<string>? file=null,bool updateFirst=false)
    {
        int retries=0;
        bool checkedVersion=false;
        async Task<bool> Update()
        {
            checkedVersion=true;
            report(new(Phase:"Checking for a yt-dlp update…"));
            try
            {
                var result=await Check!(token);
                token.ThrowIfCancellationRequested();
                bool changed=result.Changed || result.Path!=command.Program;
                command=command with {Program=result.Path};
                return changed;
            }
            catch(OperationCanceledException) when(token.IsCancellationRequested){throw;}
            catch(Exception)
            {
                throw new ToolFailure(new("The update check could not finish.",
                    "Check the connection and write access to Harbor’s folder. The previous copy is still available.",Remedy.CheckVersion),-1);
            }
        }
        if(updateFirst && Check!=null)
        {
            bool changed=await Update();
            report(new(Phase:changed?"yt-dlp updated · Retrying":"yt-dlp is current · Retrying"));
        }
        while(true)
        {
            token.ThrowIfCancellationRequested();
            try {return await engine.Execute(command,report,token,capture:capture,file:file);}
            catch(ToolFailure ex) when(ex.Issue.Remedy==Remedy.RetryConnection && RetryNetwork && retries<MaxRetries)
            {
                int seconds=2<<retries++;
                for(int left=seconds;left>0;left--)
                {
                    report(new(Phase:$"{ex.Issue.Cause} Retry {retries} of {MaxRetries} in {left}s"));
                    await Delay(TimeSpan.FromSeconds(1),token);
                }
                report(new(Phase:$"Retry {retries} of {MaxRetries} · Connecting…"));
            }
            catch(ToolFailure ex) when(ex.Issue.Remedy==Remedy.CheckVersion)
            {
                if(Check==null)
                    throw new ToolFailure(ex.Issue with {Advice="Review the downloader version in Settings. Automatic updates require auto-detected yt-dlp.",Remedy=Remedy.Review},ex.ExitCode);
                if(!checkedVersion && !Automatic)throw;
                if(!checkedVersion && await Update())
                {
                    report(new(Phase:"yt-dlp updated · Retrying"));
                    continue;
                }
                throw new ToolFailure(ex.Issue with {Advice="yt-dlp is up to date. Check the original link or try later when the site is supported.",Remedy=Remedy.Review},ex.ExitCode);
            }
        }
    }
}
