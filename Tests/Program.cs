using System.Net;
using System.Net.Sockets;

internal static class Tests
{
    static int passed;
    static void Check(bool ok,string name)
    {
        if (!ok) throw new Exception("FAIL  "+name);
        Console.WriteLine($"OK {++passed}  {name}");
    }
    static void Invalid(Action call,string name)
    {
        try { call(); } catch(ArgumentException) { Check(true,name); return; }
        throw new Exception("Accepted invalid input: "+name);
    }
    static async Task Main(string[] args)
    {
        var root=Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,"fixtures",Guid.NewGuid().ToString("N"))).FullName;
        Console.WriteLine("Runtime "+Environment.Version+"   "+root);
        var s=new Settings{Output=root,Rate="2M",Retries="3",BySite=true,ByMode=true,IP="IPv6"};
        var b=new Binaries(@"C:\Tools\yt-dlp.exe",@"C:\Tools\ffmpeg.exe","");
        const string url="https://www.example.org/watch?v=123&token=private";
        var req=new Request(url,new(){Quality="720p",Format="MP4",Metadata=true,EmbedSubs=true,Thumbnail=true},new(){User="tester",Password="never log"}, "--add-header \"X-Test: value one\"","Range","2-4");
        var cmd=YtDlp.Build(s,b,req);
        var a=cmd.Args.ToList();
        string Value(string key)=>a[a.IndexOf(key)+1];
        Check(a[^1]==url && a[^2]=="--" && Value("--password")=="never log" && Value("--add-header")=="X-Test: value one","argument array boundaries");
        Check(Value("-f")=="bestvideo[height<=720]+bestaudio/best[height<=720]" && Value("--remux-video")=="mp4","format cap and remux");
        Check(a.Contains("--embed-subs") && a.Contains("--write-thumbnail") && a.Contains("--add-metadata") && Value("--playlist-end")=="4","sidecars and absolute playlist end");
        Check(Value("--limit-rate")=="2M" && Value("--retries")=="3" && a.Contains("--force-ipv6") && cmd.Folder.EndsWith(@"www.example.org\Video"),"connection and sorting");
        Check(!cmd.ToString().Contains("never log") && cmd.Sensitive,"command display hides secrets");
        Check(YtDlp.Build(s,b,req with {Options=new(){Mode="Audio",Quality="VBR 4",Format="MP3"}}).Args.Contains("4"),"audio VBR");
        Check(Input.ArchiveId("https://youtu.be/abcdefghijk?t=3")=="abcdefghijk","archive ID");
        Invalid(()=>Input.Url("file:///a"),"reject file URL");
        Invalid(()=>Input.Url("https://foo:bar@example.org"),"reject credentials in URL");
        Invalid(()=>Input.Arguments("-f \"abc").ToList(),"unterminated quotes");
        Invalid(()=>YtDlp.Build(s,b,req with{Items="5-2"}),"reversed playlist");
        Invalid(()=>YtDlp.Build(s,b,req with{Selection="On date",Items="20260229"}),"invalid date");
        Invalid(()=>YtDlp.Build(s,b,req with{Options=new(){Template="../file"}}),"template traversal");
        Invalid(()=>Input.Network(s with {Proxy="http://user:secret@localhost"}),"no stored proxy credentials");
        Invalid(()=>Media.Validate(new(){Crf="52"}),"CRF limits");
        var store=new SettingsFile(Path.Combine(root,"settings.json"));
        store.Save(s);store.Save(s with {Retries="7",Defaults=req.Options});
        var restored=store.Load();
        Check(restored.Retries=="7" && restored.Defaults==req.Options && !File.ReadAllText(Path.Combine(root,"settings.json")).Contains("never log"),"atomic settings round trip");
        var t=Output.Parse("[download]  31.7% of   4.0MiB at    2.00MiB/s ETA 00:02",new(),0);
        Check(t is { Percent:31.7, Speed:"2.00MiB/s",Eta:"00:02" },"download progress");
        t=Output.Parse("out_time_us=2500000",new(),10);
        Check(t?.Percent==25 && Output.Parse("speed=  1.5x",t,10)?.Eta=="00:00:05","encoder ETA");
        var live=Output.Parse("HarborProgress|1572864|3145728|NA|2097152.0|15",new(),0);
        Check(live is {Percent:50,BytesPerSecond:2097152,Speed:"2.00 MiB/s",Eta:"00:15",Estimated:false},"structured live rate and size");
        Check(Output.Parse("HarborProgress|4096|NA|NA|NA|NA",new(),0) is {Percent:null,Received:4096,Speed:""},"unknown length and missing rate");
        Check(Output.Parse("HarborProgress|5|NA|20|10|2",new(),0) is {Percent:25,Estimated:true},"estimated length");
        var queue=new JobQueue();
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first=queue.Add(new("wait",root,async (_,_,ct)=>{entered.SetResult();await Task.Delay(Timeout.Infinite,ct);}));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var next=queue.Add(new("queued",root,(_,_,_)=>throw new Exception("must not start")));
        Check(first.State==Status.Running && next.State==Status.Waiting,"ordered queue");
        next.Cancel();first.Cancel();await next.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Check(first.State==Status.Canceled && next.State==Status.Canceled,"running and pending cancellation");
        var fake=new Fake();
        var engine=new Engine(fake);
        var failed=queue.Add(Work.Download(engine,cmd,"fake"));
        await failed.Completion;
        Check(failed.State==Status.Failed && failed.Message.Contains("Access denied") && !failed.Message.Contains("private"),"actionable sanitized error");
        fake.Fail=false;
        var retry=queue.Add(failed.Work); await retry.Completion;
        Check(retry.State==Status.Completed && retry.Progress.Percent==100,"retry success");
        var source=Path.Combine(root,"original.exe");File.WriteAllText(source,"old");
        var updater=new PrivateUpdater(Path.Combine(root,"managed"),engine);
        await updater.Check(source,CancellationToken.None);
        Check(File.ReadAllText(source)=="old" && File.ReadAllText(updater.Binary)=="new","isolated background update");
        fake.Fail=true;
        try {await updater.Check(source,CancellationToken.None);throw new Exception("Missed updater failure");}
        catch(IOException){Check(File.ReadAllText(updater.Binary)=="new","retain known working engine");}
        if(args.Contains("--integration")) await Integration(root);
        await Revision(s,b);
        var access=YtDlp.AccessCheck(s,b,"https://youtu.be/abcdefghijk",Session.YouTube("Firefox","Synthetic Profile",""));
        Check(access.Sensitive && access.Args.Contains("--simulate") && access.Args.Contains("--print") &&
            access.Args.Contains("firefox:Synthetic Profile") && !access.Args.Contains("--get-id"),"session check requests availability");
        Invalid(()=>YtDlp.AccessCheck(s,b,"https://example.org/test",Session.YouTube("Edge","","")),"reject unrelated access check");
        Check(YtDlp.AccessReport("HarborAccess|abcdefghijk|public").Contains("without membership") &&
            YtDlp.AccessReport("HarborAccess|abcdefghijk|NA").Contains("did not confirm"),"public access cannot verify a membership");
        try{YtDlp.AccessReport("not an ID");throw new Exception("Invalid probe accepted");}
        catch(InvalidDataException){Check(true,"malformed or empty access check rejected");}
        var themeSettings=new SettingsFile(Path.Combine(root,"appearance.json"));
        themeSettings.Save(s with {Glass=true,DarkMode=true,SoftenBackdrop=false,GlassTransparency=61});
        Check(themeSettings.Load() is {Glass:true,DarkMode:true,SoftenBackdrop:false,GlassTransparency:61},"glass brightness and transparency round trip");
        Check(System.Text.Json.JsonSerializer.Deserialize<Settings>("{}") is {GlassTransparency:48,SoftenBackdrop:true},"existing preferences default to 48% transparency");
        if(args.Contains("--portable"))
        {
            var tools=Binaries.Find(new());
            Check(new[]{tools.Downloader,tools.FFmpeg,tools.Probe}.All(x=>Path.GetDirectoryName(x)==Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)),"all three tools selected from extracted folder");
            var command=YtDlp.Build(s,tools,new(url,new(),new()));
            Check(command.Args.Contains("deno:"+Path.Combine(AppContext.BaseDirectory,"deno.exe")),"bundled Deno path passed in one argument");
        }
        Console.WriteLine($"PASS  {passed}");
    }

    sealed class Scripted(params string[] errors):IRunner
    {
        public List<Command> Calls=new();
        public Task<int> Run(Command cmd,Action<string,bool> output,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Calls.Add(cmd);
            if(Calls.Count>errors.Length){output("mock-id",false);return Task.FromResult(0);}
            output("ERROR: "+errors[Calls.Count-1]+" https://secret.invalid/key",true);
            return Task.FromResult(1);
        }
    }

    static async Task Revision(Settings s,Binaries b)
    {
        var info=MediaFormats.Parse(StreamFixture.Data);
        var video=info.Video.Single(x=>x.Id=="399");
        var audio=info.Audio.Single(x=>x.Id=="140");
        Check(video.Size.ToString()=="4.13 GB" && audio.Size.ToString()=="264.64 MB" && (video.Size+audio.Size).ToString()=="4.39 GB","decimal sizes for both streams and sum");
        Check(new MediaSize(1000000000).ToString()=="1.00 GB" && new MediaSize(999990000).ToString()=="999.99 MB" && new MediaSize(null).ToString()=="Unknown","decimal unit boundary and missing size");
        Check(info.Suggested.Bytes==4394773859 && info.Audio.Single(x=>x.Id=="250").Size.Estimated && info.Video.Last().Size.Estimated,"selected streams, bitrate and size estimates");
        Check(info.Video.Select(x=>x.Id).SequenceEqual(["137","248","399","247","18"]) && info.Audio.Last().Id=="139","highest resolution and bitrate first, skip storyboards");
        Check(!audio.Summary.Contains("audio only") && !audio.Summary.Contains("bytes") && audio.Codec=="AAC" && video.Selector(audio)=="399+140","compact audio labels and stream pairing");
        const string link="https://www.youtube.com/watch?v=abcdefghijk";
        var session=Session.YouTube("Firefox","Test Profile","");
        var req=new Request(link,new(),session,FormatId:video.Selector(audio));
        var cmd=YtDlp.Build(s,b,req);
        Check(cmd.Args.Contains("firefox:Test Profile") && cmd.Args.Contains("399+140") && cmd.Sensitive && !cmd.ToString().Contains("Profile"),"scoped session and explicit streams");
        var verify=YtDlp.Build(s,b,req,verify:true);
        Check(verify.Args.Contains("--simulate") && verify.Args.Contains("--get-id") && verify.Args.Contains("--cookies-from-browser") && !verify.Args.Contains("-o"),"member access simulation");
        Check(YtDlp.Build(s,b,req with {Options=new(){Mode="Audio"},FormatId="140"}).Args.Contains("-x") && YtDlp.Build(s,b,req,inspect:true).Args.Contains("firefox:Test Profile"),"member audio and inspection");
        Check(new[]{"http://youtube.com","https://youtube.com.example.org","https://youtu.be:9000/x","https://example.org"}.All(url=>!YtDlp.Build(s,b,req with {Url=url}).Args.Contains("--cookies-from-browser")) && !YtDlp.Build(s,b,req with {Archive=true}).Args.Contains("--cookies-from-browser"),"exclude insecure, unrelated and archive targets");
        Invalid(()=>Session.YouTube("Select a source","",""),"no implicit browser access");
        Invalid(()=>YtDlp.Build(s,b,req with{Extra="--some-option"}),"no extra commands with member session");
        Invalid(()=>YtDlp.Build(s,b,req with{Auth=new(){User="example",Password="fake"}}),"block Google password");
        var cookie=Path.Combine(s.Output,"empty-cookies.txt");File.WriteAllText(cookie,"# Netscape HTTP Cookie File");
        Check(YtDlp.Build(s,b,req with {Auth=Session.YouTube("File","",cookie)}).Args.Contains(cookie),"user-supplied cookie file argument");
        Check(Problem.Read("HTTP Error 429")?.Remedy==Remedy.Review && Problem.Read("ERROR: members-only")!.Cause.Contains("membership") && Problem.Read("No space left on device")!.Cause.Contains("full"),"rate limits, account and disk advice");
        Check(Problem.Read("HTTP Error 503")?.Remedy==Remedy.RetryConnection && Problem.Read("getaddrinfo failed")!.Cause.Contains("resolved") && Problem.Read("HTTP Error 403")!.Remedy==Remedy.Review,"distinguish server, DNS and access failures");
        var queue=new JobQueue();
        var delays=0;
        var policy=new Recovery(){Delay=(_,_)=>{delays++;return Task.CompletedTask;}};
        Job Run(Scripted tool,Recovery policy)=>queue.Add(Work.Download(new Engine(tool),cmd,"fixture",true,policy));
        var transient=new Scripted("Network is unreachable","HTTP Error 503","Read timed out");
        var one=Run(transient,policy);await one.Completion;
        Check(one.State==Status.Completed && transient.Calls.Count==4 && delays==14,"three automatic retries, 2/4/8 seconds then success");
        var persistent=new Scripted("connection reset","connection reset","connection reset","connection reset");
        var two=Run(persistent,policy);await two.Completion;
        Check(two.State==Status.Failed && persistent.Calls.Count==4 && !two.Message.Contains("secret") && two.ExitCode==1,"stop after third retry and redact diagnostics");
        Check(queue.Retry(two),"accept manual retry");await two.Completion;
        Check(two.State==Status.Completed && two.Attempt==2 && two.Issue==null && !queue.Retry(two),"same job completes and clears failure");
        var blocked=new Scripted("HTTP Error 429");
        var three=Run(blocked,policy);await three.Completion;
        Check(three.State==Status.Failed && blocked.Calls.Count==1,"no auto retry on rate limit");
        var waiting=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var interrupted=new Scripted("connection reset");
        var four=Run(interrupted,policy with{Delay=(_,ct)=>{waiting.TrySetResult();return Task.Delay(Timeout.Infinite,ct);}});
        await waiting.Task.WaitAsync(TimeSpan.FromSeconds(2));four.Cancel();await four.Completion;
        Check(four.State==Status.Canceled && interrupted.Calls.Count==1,"cancel during backoff");
        int checks=0;
        var repair=policy with {Check=_=>{checks++;return Task.FromResult(new EngineVersion("managed.exe","2026.01.01",true));}};
        var obsolete=new Scripted("unable to extract player");
        var five=Run(obsolete,repair);await five.Completion;
        Check(five.State==Status.Completed && checks==1 && obsolete.Calls.Last().Program=="managed.exe" && obsolete.Calls.Last().Args==cmd.Args,"update and retry on same options");
        var optional=new Scripted("signature extraction failed");
        var six=Run(optional,repair with {Automatic=false});await six.Completion;
        Check(six.State==Status.Failed && checks==1 && queue.Retry(six,true),"opt-out offers manual update and retry");
        await six.Completion;
        Check(six.State==Status.Completed && checks==2 && optional.Calls.Count==2,"manual update uses the same job");
        var current=new Scripted("unable to extract player");
        var seven=Run(current,policy with {Check=_=>Task.FromResult(new EngineVersion(cmd.Program,"current",false))});await seven.Completion;
        Check(seven.State==Status.Failed && current.Calls.Count==1 && seven.Message.Contains("up to date"),"no loop when current");
        var eight=Run(new Scripted("unrecognized failure"),policy);await eight.Completion;
        Check(eight.Issue==Problem.Unknown && !eight.Message.Contains("secret"),"unknown failures are honest and private");
        var denied=new Scripted("members-only");
        var initial=Work.Download(new Engine(denied),cmd,"membership",true,policy);
        var memberJob=queue.Add(initial with {WithSession=account=>Work.Download(new Engine(denied),YtDlp.Build(s,b,req with {Auth=account},verify:true),"membership",true,policy)});
        await memberJob.Completion;
        Check(memberJob.Issue?.Remedy==Remedy.SignIn && queue.Retry(memberJob,session:Session.YouTube("Edge","New profile","")),"offer sign-in retry");
        await memberJob.Completion;
        Check(memberJob.State==Status.Completed && denied.Calls.Last().Args.Contains("edge:New profile") && !denied.Calls.Last().Args.Contains("firefox:Test Profile"),"retry uses newly selected profile only");
        var badCheck=Run(new Scripted("unable to extract player"),policy with{Check=_=>throw new IOException("private")});
        await badCheck.Completion;
        Check(badCheck.Issue?.Remedy==Remedy.CheckVersion && !badCheck.Message.Contains("private"),"failed update offers another check without leaking details");
    }

    sealed class Fake:IRunner
    {
        public bool Fail=true;
        public Task<int> Run(Command command,Action<string,bool> callback,CancellationToken ct)
        {
            if(Fail){callback("ERROR 403 https://example.org?private",true);return Task.FromResult(1);}
            if(command.Args.Contains("--version"))callback(File.ReadAllText(command.Program)=="old"?"2025.12.12":"2026.01.01",false);
            else if(command.Args.Contains("--update"))File.WriteAllText(command.Program,"new");
            else callback("[download] 100% of 4MiB",false);
            return Task.FromResult(0);
        }
    }

    static async Task Integration(string root)
    {
        var s=new Settings{Output=root}; var b=Binaries.Find(s);
        Check(b.Downloader!="" && b.FFmpeg!="" && b.Probe!="","engine detection");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var token=timeout.Token;
        var engine=new Engine(new ProcessRunner());
        var queue=new JobQueue();
        string P(string name)=>Path.Combine(root,name);
        async Task JobCheck(Work work)
        {
            var job=queue.Add(work);
            using var registration=token.Register(job.Cancel);
            await job.Completion;
            Check(job.State==Status.Completed && File.Exists(job.FilePath),work.Name+" "+job.Message+" "+job.FilePath);
        }
        async Task<string> Streams(string path)=>await engine.Execute(new(b.Probe,["-v","error","-show_entries","stream=codec_type","-of","csv=p=0",path],root),_=>{},token,capture:true);
        var input=P("tiny source & test.mp4");
        await engine.Execute(new(b.FFmpeg,["-v","error","-f","lavfi","-i","testsrc2=size=160x90:rate=15","-f","lavfi","-i","sine=frequency=500","-t","2","-c:v","libx264","-c:a","aac",input],root),_=>{},token);
        async Task Convert(string mode,string output,string source="",string second="",string extra="")=>
            await JobCheck(Media.Plan(engine,b,source==""?input:source,P(output),new(){Mode=mode},extra,second));
        await Convert("Video","encoded.mp4");
        await Convert("Audio","sound.mp3");
        await Convert("Automatic","automatic.m4a");
        await Convert("Auto FFmpeg","automatic.wav");
        await Convert("Custom","custom.mkv",extra:"-c copy");
        await Convert("GIF","preview.gif");
        await Convert("Remove audio","silent.mp4");
        await Convert("Extract audio","audio.mka");
        Check(await Streams(P("silent.mp4"))=="video" && await Streams(P("audio.mka"))=="audio","stream isolation");
        await Convert("Merge","merged.mkv",P("silent.mp4"),P("audio.mka"));
        await Convert("Mix audio","mixed.mp4",input,P("sound.mp3"));
        var streams=await Streams(P("merged.mkv"));
        Check(streams.Contains("video") && streams.Contains("audio"),"probe merged output");
        Invalid(()=>Media.Plan(engine,b,input,input,new()),"protect existing file");
        var signal=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var longRun=engine.Execute(new(b.FFmpeg,["-nostdin","-progress","pipe:1","-re","-stream_loop","-1","-i",input,"-f","null","-"],root),_=>signal.TrySetResult(),stop.Token);
        await signal.Task.WaitAsync(TimeSpan.FromSeconds(8));stop.Cancel();
        try {await longRun.WaitAsync(TimeSpan.FromSeconds(6));throw new Exception("Cancellation ignored");}
        catch(OperationCanceledException){Check(true,"kill real FFmpeg process");}

        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        var data=File.ReadAllBytes(input);
        var link="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/fixture.mp4";
        var server=Task.Run(async ()=>{
            while(!token.IsCancellationRequested)
            {
                using var client=await listener.AcceptTcpClientAsync(token);
                try
                {
                    using var stream=client.GetStream();
                    using var reader=new StreamReader(stream,Encoding.ASCII);
                    var method=await reader.ReadLineAsync(token);
                    while(await reader.ReadLineAsync(token) is {Length:>0}){}
                    await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.0 200 OK\r\nContent-Type: video/mp4\r\nContent-Length: {data.Length}\r\nConnection: close\r\n\r\n"),token);
                    if(method?.StartsWith("GET")==true){
                        for(int i=0;i<data.Length;i+=2048)
                        {
                            await stream.WriteAsync(data.AsMemory(i,Math.Min(2048,data.Length-i)),token);
                            await Task.Delay(65,token);
                        }
                    }
                }
                catch(IOException){ /* Client may close a probe early. */ }
            }
        });
        var req=new Request(link,new(){Template="local.%(ext)s"},new(),"--proxy \"\"");
        var inspect=YtDlp.Build(s,b,req,inspect:true);
        var json=await engine.Execute(inspect,_=>{},token,capture:true);
        using var media=JsonDocument.Parse(json);
        Check(media.RootElement.GetProperty("formats").GetArrayLength()>0,"inspect localhost formats");
        var verify=YtDlp.Build(s,b,req,verify:true);
        Check((await engine.Execute(verify,_=>{},token,capture:true)).Contains("fixture"),"verify local media");
        var download=Work.Download(engine,YtDlp.Build(s,b,req),"loopback yt-dlp");
        var readings=new List<Transfer>();
        await JobCheck(download with {Run=async (show,file,ct)=>await download.Run(t=>{readings.Add(t);show(t);},file,ct)});
        Check(readings.Any(r=>r.BytesPerSecond>0 && r.Percent is >0 and <100 && r.Total==data.Length),"live intermediate rate, bytes and progress from throttled yt-dlp");
        Check(File.ReadAllBytes(P("local.mp4")).SequenceEqual(data),"byte-identical local download");
        await JobCheck(Work.Download(engine,YtDlp.Build(s,b,req with{Options=new(){Mode="Audio",Format="MP3",Template="converted.%(ext)s"}}),"yt-dlp audio"));
        Check(await Streams(P("converted.mp3"))=="audio","download and postprocess");
        var file=P("synthetic-cookies.txt");
        File.WriteAllText(file,"# Netscape HTTP Cookie File\n");
        var access=YtDlp.AccessCheck(s,b,"https://youtu.be/abcdefghijk",Session.YouTube("File","",file));
        var fixture=P("synthetic-access.json");
        File.WriteAllText(fixture,JsonSerializer.Serialize(new {
            id="abcdefghijk",title="Local test",url=link,ext="mp4",availability="subscriber_only",
            extractor="generic",extractor_key="Generic",webpage_url=link
        }));
        // Remove the remote URL and load synthetic metadata directly in the real yt-dlp process.
        var simulation=access with {Args=access.Args.SkipLast(2).Concat(["--load-info-json",fixture]).ToArray()};
        Check(YtDlp.AccessReport(await engine.Execute(simulation,_=>{},token,capture:true)).Contains("restricted video"),
            "real yt-dlp availability parser with a local fixture and empty synthetic cookies");
        await timeout.CancelAsync();
        try {await server;}catch(OperationCanceledException){}
    }
}
