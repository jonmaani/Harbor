using System.Windows.Shell;
namespace Harbor;

internal sealed partial class MainWindow
{
    readonly List<Job> jobs=[];
    readonly JobQueue queue=new();
    readonly List<Action> updates=[];
    readonly StackPanel entries=Stack();
    readonly TextBlock summary=Text("",13,Muted);
    int offset;
    readonly TextBlock[] counts=[Text("",26,"Reverse",true),Text("",26,Ink,true),Text("",26,Ink,true),Text("",26,Ink,true)];
    readonly System.Windows.Controls.Primitives.UniformGrid totals=new(){Rows=1};
    void SummaryCards()
    {
        if(totals.Children.Count==0)
        {
            string[] labels=["In progress","Waiting","Completed","Failed"];
            for(int i=0;i<labels.Length;i++)
            {
                var count=counts[i];
                var title=Text(labels[i],13,i==0?"Reverse":Muted,true);
                var content=new Grid{Children={title,count}};
                var tile=new Border{Background=ColorOf(i==0?Accent:Surface),CornerRadius=new(20),
                    BorderBrush=(Brush)Application.Current.Resources["Rim"],BorderThickness=new(1),
                    Child=new Grid{Children={new Border{CornerRadius=new(19),Opacity=.36,
                        Background=(Brush)Application.Current.Resources["Sheen"]},content}}};
                void Fit(bool small)
                {
                    content.Margin=small?new(13,6,13,6):new(17,13,17,11);
                    title.VerticalAlignment=small?VerticalAlignment.Center:VerticalAlignment.Top;
                    title.Margin=small?new(0,0,40,0):new(0);
                    count.Margin=small?new(0):new(0,24,0,0);
                    count.HorizontalAlignment=small?HorizontalAlignment.Right:HorizontalAlignment.Left;
                    count.FontSize=small?19:26;
                }
                Fit(false);
                tile.SizeChanged+=(_,e)=>{if(e.WidthChanged)Fit(e.NewSize.Width<200);};
                totals.Children.Add(tile.Space(0,i==0?0:5,i==3?0:5));
            }
        }
        entries.Children.Add(totals.Space(0,0,0,9));
    }
    void UpdateCounts(int running,int queued,int completed,int failed)
    {
        if(current!="Activity")return;
        void Set(int index,int number)
        {
            var label=counts[index];
            if(label.Text==number.ToString())return;
            label.Text=number.ToString();
            if(label.IsLoaded)Motion.Enter(label);
        }
        Set(0,running);Set(1,queued);Set(2,completed);Set(3,failed);
    }
    Border? activity;
    readonly List<(Job Job,string Text)> log=[];
    void DismissJob(Job? target=null)
    {
        if(target?.Active==true)return;
        jobs.RemoveAll(j=>!j.Active && (target==null || target==j));
        log.RemoveAll(entry=>target==null || target==entry.Job);
        foreach(var key in seen.Keys.Where(j=>!j.Active && (target==null || target==j)).ToArray())seen.Remove(key);
        if(offset>=jobs.Count)offset=Math.Max(0,offset-15);
        DrawJobs();
    }

    void RetryJob(Job job,bool update,Session? session=null)
    {
        if(!queue.Retry(job,update,session))return;
        seen.Remove(job);
        RefreshJobs();
    }
    readonly Dictionary<Job,Status> seen=new();
    FrameworkElement Activity(bool full)
    {
        offset=0;
        if(activity==null)activity=new Border{Child=Stack(Split(Row(activityTitle,summary.Space(0,12)),
            Button("View all",()=>Navigate("Activity"),"next","plain")),entries.Space(0))};
        entries.Margin=new(0,full?0:10,0,0);
        activity.Margin=new(0,full?0:24,0,0);
        var head=(Grid)((StackPanel)activity.Child).Children[0];
        head.Visibility=full?Visibility.Collapsed:Visibility.Visible;
        return activity;
    }
    void Enqueue(IEnumerable<Work> work)
    {
        foreach(var item in work)jobs.Add(queue.Add(item));
        offset=0;
        if(current=="Settings"||current=="Help")Navigate("Activity");
        DrawJobs(); RefreshJobs();
        if(current=="Activity")scroll.ScrollToTop();
    }

    void DrawJobs()
    {
        entries.Children.Clear();updates.Clear();
        if(current=="Activity"){SummaryCards();if(jobs.Count==0)UpdateCounts(0,0,0,0);}
        if(jobs.Count==0)
        {
            entries.Children.Add(Card(Row(Icon("inbox",24).Space(0,4,20),
                Stack(Text("Your queue is empty",15,Ink,true),Text("Downloads and conversions will appear here.",14,Muted).Space(3))),20));
            return;
        }
        bool full=current=="Activity";
        if(full)
        {
            entries.Children.Add(Wrap(Button("Cancel all",()=>{foreach(var j in jobs.Where(j=>j.Active)) j.Cancel();}),

                Button("Save log",()=>{
                    var save=new SaveFileDialog{Filter="Text|*.txt",FileName="Harbor.log"};
                    if(save.ShowDialog()==true)Guard(()=>File.WriteAllLines(save.FileName,log.Select(entry=>entry.Text)));
                }),Button("Clear log",()=>{DismissJob();Notify("Finished jobs and log cleared.");},"close")).Space(0,0,0,6));
            if(jobs.Count>15)
            {
                entries.Children.Add(Wrap(Button("Previous",()=>{offset=Math.Max(0,offset-15);DrawJobs();}),
                    Text($"{offset+1} – {Math.Min(offset+15,jobs.Count)} of {jobs.Count}"),
                    Button("Next",()=>{if(offset+15<jobs.Count){offset+=15;DrawJobs();}})));
            }
        }
        var visible=full?jobs.AsEnumerable():jobs.Where(j=>j.Active).Concat(jobs.AsEnumerable().Reverse().Where(j=>!j.Active));
        foreach(var job in visible.Skip(offset).Take(full?15:3))
        {
            var state=Text("",14,Muted,true);
            var advice=Text("",13,Muted);
            AutomationProperties.SetLiveSetting(state,System.Windows.Automation.AutomationLiveSetting.Polite);
            var action=Button("Cancel",()=>Guard(()=>{
                if(job.Active)job.Cancel();
                else if(job.State==Status.Completed)Open(job.Work.Folder);
                else if(job.Issue?.Remedy==Remedy.SignIn && job.Work.WithSession!=null)Authenticate(job);
                else RetryJob(job,job.Issue?.Remedy==Remedy.CheckVersion && job.Work.UpdateAndRetry!=null);
            }));
            action.MinWidth=100;action.Height=40;action.Padding=new(16,0,16,0);
            var remove=Button("",()=>DismissJob(job),"close","plain").Named("Remove "+job.Work.Name+" from activity");
            remove.ToolTip="Remove from activity and log";
            remove.Height=remove.Width=36;remove.Padding=new(0);
            var actions=Row(action,remove.Space(0,8));
            actions.VerticalAlignment=VerticalAlignment.Center;
            var file=Text(job.Work.Folder,12,Muted);
            file.TextTrimming=TextTrimming.CharacterEllipsis;file.TextWrapping=TextWrapping.NoWrap;
            var row=Stack(Text(job.Work.Name,15,Ink,true),state.Space(4),advice.Space(2),file.Space(5));
            var gauge=new TransferGauge();
            var card=Card(Split(Split(gauge,row,false,16,true),actions,false,20),15).Space(0,0,0,12);
            entries.Children.Add(card);
            if(IsLoaded)Motion.Enter(card);
            Transfer? previous=null;
            Status? last=null;
            string? path=null;
            updates.Add(()=>{
                var p=job.Progress;
                if(previous==p && last==job.State && path==job.FilePath)return;
                bool changed=last!=job.State;
                previous=p;last=job.State;path=job.FilePath;
                gauge.Show(job.State,p.Percent);
                var failed=last==Status.Failed;
                state.Text=failed?job.Issue?.Cause??job.Message:last==Status.Running?p.Phase:last.ToString();
                state.Foreground=ColorOf(failed || last==Status.Completed?"Good":Muted);
                advice.Text=job.Issue?.Advice??"";
                advice.Visibility=failed && advice.Text!=""?Visibility.Visible:Visibility.Collapsed;
                file.Text=job.FilePath!=""?job.FilePath:job.Work.Folder;
                file.ToolTip=Text(file.Text,12);
                if(!changed)return;
                remove.Visibility=job.Active?Visibility.Collapsed:Visibility.Visible;
                var repair=job.Issue?.Remedy==Remedy.CheckVersion && job.Work.UpdateAndRetry!=null;
                bool login=job.Issue?.Remedy==Remedy.SignIn && job.Work.WithSession!=null;
                var caption=login?"Sign in & retry":job.Active?"Cancel":last==Status.Completed?"Open folder":repair?"Update & retry":"Retry";
                var glyph=login?"lock":job.Active?"close":last==Status.Completed?"folder":repair?"download":"retry";
                action.Content=Row(Icon(glyph,16).Space(0,0,8),new TextBlock{Text=L(caption),VerticalAlignment=VerticalAlignment.Center});
                action.Named(caption);
                action.Background=ColorOf(failed?Accent:"Control");
                action.Foreground=ColorOf(failed?"Reverse":Ink);
                action.BorderBrush=ColorOf(failed?Accent:Line);
            });
        }
        RefreshJobs();
    }

    void RefreshJobs()
    {
        if(jobs.Count==0){live.Update(null,0);summary.Text="";TaskbarItemInfo.ProgressState=TaskbarItemProgressState.None;return;}
        int active=0,completed=0,failed=0;Job? running=null;
        bool redraw=false;
        foreach(var job in jobs)
        {
            if(job.Active) active++;
            if(job.State==Status.Completed) completed++;
            if(job.State==Status.Failed) failed++;
            if(job.State==Status.Running)running=job;
            if(!seen.TryGetValue(job,out var old) || old!=job.State)
            {
                seen[job]=job.State;
                var code=job.ExitCode is int number?$"  Exit {number}":"";
                log.Add((job,$"{DateTime.Now:O}  {job.Work.Name.Split("  ·  ")[0]}  Attempt {job.Attempt}  {job.State}{code}  {job.Issue}"));
                redraw|=!job.Active;
            }
        }
        int processing=running==null?0:1;
        UpdateCounts(processing,active-processing,completed,failed);
        live.Update(running,active-processing);
        if(redraw && current!="Activity"){DrawJobs();return;}
        summary.Text=active==0?$"{jobs.Count} jobs":$"{active} active";
        TaskbarItemInfo.ProgressState=running==null?TaskbarItemProgressState.None:running.Progress.Percent==null?TaskbarItemProgressState.Indeterminate:TaskbarItemProgressState.Normal;
        TaskbarItemInfo.ProgressValue=(running?.Progress.Percent??0)/100;
        foreach(var update in updates)update();
    }
}

internal sealed class TransferGauge : Grid
{
    readonly System.Windows.Shapes.Ellipse ring=new();
    readonly TextBlock value=Text("",12,Ink,true);
    const double Circumference=52*Math.PI/4;
    public TransferGauge()
    {
        Width=Height=56;
        VerticalAlignment=VerticalAlignment.Center;
        Children.Add(new System.Windows.Shapes.Ellipse{Stroke=ColorOf(Line),StrokeThickness=4});
        ring.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(134,229,170),BlurRadius=8,ShadowDepth=0,Opacity=.45};
        ring.StrokeDashCap=PenLineCap.Round;
        ring.StrokeThickness=4;ring.Stroke=ColorOf(Accent);
        ring.StrokeDashArray=new DoubleCollection {Circumference,Circumference};
        ring.StrokeDashOffset=Circumference;
        ring.RenderTransformOrigin=new(.5,.5);
        ring.RenderTransform=new RotateTransform(-90);
        Children.Add(ring);
        value.HorizontalAlignment=HorizontalAlignment.Center;
        Children.Add(value);
    }
    public void Show(Status state,double? percent)
    {
        double amount=state is Status.Completed or Status.Failed?100:Math.Clamp(percent??0,0,100);
        value.Text=state switch { Status.Completed=>"100%",Status.Failed=>"i", Status.Canceled=>"×",
            _=>percent==null?"…":$"{amount:0}%" };
        ring.Stroke=ColorOf(state==Status.Failed?Error:state==Status.Completed?"Good":Accent);
        if(!IsLoaded){ring.StrokeDashOffset=Circumference*(1-amount/100);return;}
        ring.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty,
            Motion.To(null,Circumference*(1-amount/100),230));
    }
}
