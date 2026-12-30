namespace Harbor.Core;

public sealed class PrivateUpdater(string directory, Engine engine)
{
    public string Binary => Path.Combine(directory,"yt-dlp.exe");

    readonly SemaphoreSlim gate=new(1,1);
    DateTime checkedAt;

    // A startup check and a failed job can overlap. Never publish two staged binaries at once.
    public async Task<EngineVersion> Check(string source,CancellationToken token,bool reuseRecent=false)
    {
        await gate.WaitAsync(token);
        try
        {
            if(reuseRecent && recent!=null && DateTime.UtcNow-checkedAt<TimeSpan.FromMinutes(5) && File.Exists(Binary))
                return recent with {Changed=false};
            var result=await Stage(source,token);
            checkedAt=DateTime.UtcNow;
            return recent=result;
        }
        finally {gate.Release();}
    }
    EngineVersion? recent;
    async Task<EngineVersion> Stage(string source, CancellationToken token)
    {
        Directory.CreateDirectory(directory);
        var staging = Directory.CreateDirectory(Path.Combine(directory,Guid.NewGuid().ToString("N"))).FullName;
        var staged = Path.Combine(staging,"yt-dlp.exe");
        async Task<string> Version(string path) => await engine.Execute(
            new(path,["--ignore-config","--no-plugin-dirs","--version"],staging),_=>{},token,capture:true);
        try
        {
            File.Copy(File.Exists(Binary) ? Binary : source, staged);
            var before = await Version(staged);
            await engine.Execute(new(staged,["--ignore-config","--no-plugin-dirs","--update"],staging),_=>{},token);
            var after = await Version(staged);
            if (!Regex.IsMatch(after,@"^\d{4}\.\d{2}\.\d{2}[\w.-]*$")) throw new IOException("Update could not be verified.");
            token.ThrowIfCancellationRequested();
            if (before != after || !File.Exists(Binary)) File.Move(staged,Binary,true);
            return new(Binary,after,before!=after);
        }
        finally
        {
            foreach (var path in Directory.EnumerateFiles(staging)) File.Delete(path);
            Directory.Delete(staging);
        }
    }
}
