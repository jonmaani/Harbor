
namespace Harbor;

// The selected row and expanded table share column widths. No scrolling popup over the download action.
internal sealed class StreamPicker : StackPanel
{
    readonly StreamOption[] choices;
    readonly string automatic;
    readonly Button disclosure;
    readonly StackPanel rows=Stack();
    readonly Border sheet;
    readonly ComboBox order;
    readonly TextBlock title;
    readonly string label;
    readonly bool audio;
    public StreamOption? Selection { get; private set; }
    public event Action? Changed;
    public bool Expanded=>sheet.Visibility==Visibility.Visible;

    public StreamPicker(string label,StreamOption[] choices,string automatic,StreamOption? initial=null)
    {
        this.label=label;this.choices=choices;this.automatic=automatic;Selection=initial;
        audio=choices.FirstOrDefault()?.AudioOnly==true;
        title=Text(label,13,Muted,true);
        order=Choice(["Highest quality","Smallest first","Largest first"]).Named("Sort "+label);
        order.FontSize=12;order.Width=170;order.MinHeight=32;
        order.SelectionChanged+=(_,_)=>Populate();
        disclosure=Button("",()=>Expand(!Expanded),"","selector");
        disclosure.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        disclosure.Padding=new(16,9,14,9);
        var heading=Split(Text(audio?"Audio tracks":"Video streams",15,Ink,true),order);
        var headers=Columns([audio?"Bitrate":"Quality","Format","Codec",audio?"Version":"Picture & sound","Size"],true);
        var viewport=Scroll(rows);
        viewport.MaxHeight=232;
        sheet=new Border{CornerRadius=new(18),Background=ColorOf("Control"),BorderThickness=new(1),
            BorderBrush=ColorOf(Line),Padding=new(8),Visibility=Visibility.Collapsed,
            Child=Stack(heading.Space(4,10,8,6),headers.Space(4,16,52,6),viewport)};
        Children.Add(title.Space(0,0,0,6));Children.Add(disclosure);Children.Add(sheet.Space(5));
        Margin=new(0,12,0,0);
        PreviewKeyDown+=(_,e)=>{if(Expanded && e.Key==Key.Escape){Expand(false);disclosure.Focus();e.Handled=true;}};
        Caption();
    }
    static Grid Columns(string[] values,bool header=false)
    {
        var line=new Grid();
        for(int i=0;i<values.Length;i++)
        {
            var width=i switch {0=>96,1=>78,2=>76,4=>113,_=>0};
            line.ColumnDefinitions.Add(new(){Width=width==0?new(1,GridUnitType.Star):new(width)});
            var text=Text(values[i],header?12:13,header?Muted:i is 0 or 4?Ink:Muted,!header && i is 0 or 4);
            text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;
            if(i==4)text.TextAlignment=TextAlignment.Right;
            System.Windows.Documents.Typography.SetNumeralAlignment(text,FontNumeralAlignment.Tabular);
            Grid.SetColumn(text,i);line.Children.Add(text);
        }
        return line;
    }
    FrameworkElement LineFor(StreamOption? f)=>f==null?Text(automatic,13,Ink,true):
        Columns([f.Quality,f.Container,f.Codec,f.Detail,f.Size.ToString()]);
    void Caption()
    {
        var arrow=Icon("next",15);
        arrow.RenderTransformOrigin=new(.5,.5);
        arrow.RenderTransform=new RotateTransform(Expanded?-90:90);
        disclosure.Content=Split(LineFor(Selection),arrow,false,14);
        disclosure.ToolTip=Text(Selection?.Tooltip??automatic,12);
        disclosure.Named(label+", "+(Selection?.Summary??automatic)+(Expanded?", expanded":", collapsed"));
    }
    public void Expand(bool show)
    {
        if(show)Populate();
        sheet.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        Caption();
        if(show && IsLoaded)
        {
            Motion.Enter(sheet);
            Dispatcher.InvokeAsync(()=>sheet.BringIntoView());
        }
    }
    public void Select(StreamOption? value)
    {
        Selection=value;Expand(false);Changed?.Invoke();
    }
    void Populate()
    {
        rows.Children.Clear();
        var sorted=order.SelectedIndex switch
        {
            1=>choices.OrderBy(f=>f.Size.Bytes??double.MaxValue),
            2=>choices.OrderByDescending(f=>f.Size.Bytes??-1),
            _=>choices.AsEnumerable()
        };
        foreach(var item in sorted.Cast<StreamOption?>().Prepend(null))
        {
            var row=Button("",()=>{Select(item);disclosure.Focus();},"","table");
            row.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            row.Padding=new(14,8,14,8);
            row.MinHeight=40;
            bool selected=item==Selection;
            row.Named((item?.Summary??automatic)+(selected?", selected":""));
            row.ToolTip=Text(item?.Tooltip??automatic,12);
            row.Background=selected?ColorOf(Well):Brushes.Transparent;
            var content=LineFor(item);
            if(selected)content=Split(content,Icon("check",16),false,8);
            else content.Margin=new(0,0,24,0);
            row.Content=content;
            rows.Children.Add(row.Space(1));
        }
    }
}
