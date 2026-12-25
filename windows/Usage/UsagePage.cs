using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static Isoletta.Kit;

namespace Isoletta;

internal sealed partial class Sidebar
{
    static readonly TimeSpan UsageFresh=TimeSpan.FromMinutes(5),UsageWatch=TimeSpan.FromMinutes(15);
    const int UsageLow=15;
    readonly Dictionary<string,UsageReport> usage=[];
    readonly Dictionary<string,DateTimeOffset> usageRead=[];
    readonly HashSet<string> usageWarned=[];
    readonly CancellationTokenSource usageStop=new();
    readonly DispatcherTimer usageTimer=new(DispatcherPriority.Background){Interval=UsageWatch};
    string[] aiTools=[];
    DateTimeOffset usageAt=DateTimeOffset.MinValue;
    bool usageBusy,usageAlerts;
    string? usageTool;
    Canvas? usageBoard,toolRow;

    // The button appears only for people who have at least one of the tools.
    async void FindAiTools()
    {
        aiTools=await Task.Run(()=>AiUsage.Tools.Where(t=>AiUsage.Locate(t)!=null).ToArray());
        if(usageStop.IsCancellationRequested)return;
        if(aiTools.Length>0 && page==Page.Home)DrawTools();
        if(aiTools.Length>0 && page==Page.Settings && !ModalBusy)
        {
            var before=(System.Windows.Input.Keyboard.FocusedElement as FrameworkElement)?.Uid;
            ShowPage(Page.Settings,false);
            if(!string.IsNullOrEmpty(before))FocusByUid(before);
        }
        island?.BuildMenu();
        usageTimer.Tick+=(_,_)=>_=RefreshUsage();
        WatchUsage();
    }

    void WatchUsage()
    {
        if(preview)return;
        if(usageAlerts && aiTools.Length>0)
        {
            if(usageTimer.IsEnabled)return;
            usageTimer.Start();
            _=RefreshUsage();
        }
        else usageTimer.Stop();
    }

    void StopUsage(){usageTimer.Stop();usageStop.Cancel();}

    async Task RefreshUsage(bool force=false)
    {
        if(preview || usageBusy || !force && DateTimeOffset.Now-usageAt<UsageFresh)return;
        usageBusy=true;
        DrawUsage();
        try
        {
            await Task.WhenAll(aiTools.Select(async tool=>{
                var report=await AiUsage.Read(tool,usageStop.Token);
                // Keep the last good numbers when a single read fails.
                if(report.State!=UsageState.Ready && usage.TryGetValue(tool,out var old) && old.State==UsageState.Ready)
                    report=old with{Note=(usageRead.TryGetValue(tool,out var good)?good.LocalDateTime.ToString("HH:mm")+" · ":"")+report.Note};
                else if(report.State==UsageState.Ready)usageRead[tool]=DateTimeOffset.Now;
                usage[tool]=report;
                WarnUsage(report);
                DrawUsage();
            }));
            usageAt=DateTimeOffset.Now;
        }
        catch(OperationCanceledException){ }
        finally{usageBusy=false;if(!usageStop.IsCancellationRequested)DrawUsage();}
    }

    void WarnUsage(UsageReport report)
    {
        if(!usageAlerts || report.State!=UsageState.Ready || report.Note!="")return;
        foreach(var window in report.Main!.Windows)
        {
            var key=report.Tool+window.Weekly;
            if(window.Left>UsageLow){usageWarned.Remove(key);continue;}
            if(!usageWarned.Add(key))continue;
            var text=UsageSpan(window)+" · "+Tr($"{Percent(window.Left)} kaldı",$"{Percent(window.Left)} left");
            if(island!=null)island.Notify(new("usage",report.Tool,text,"gauge",Coral,Page.Usage,Priority:2),5000);
            else Message(report.Tool+" · "+text);
        }
    }

    static string UsageSpan(UsageWindow w)=>w.Weekly?Tr("Haftalık","Weekly"):Tr("5 saatlik","5-hour");
    static string UsageColor(int left)=>left<=UsageLow?Coral:left<=35?Amber:Mint;

    string UsageReset(UsageWindow w)
    {
        if(w.Reset is not { } reset)return "";
        var now=preview?new DateTimeOffset(2026,12,22,14,38,0,DateTimeOffset.Now.Offset):DateTimeOffset.Now;
        if(reset<=now)return Tr("Yenilendi","Reset");
        var local=preview?reset.DateTime:reset.LocalDateTime;
        var time=local.ToString("HH:mm");
        return Tr("Yenilenme ","Resets ")+(local.Date==now.Date?time:local.ToString("ddd ",Locale.Culture)+time);
    }

    void UsagePage()
    {
        // The first back step leaves the detail, the second leaves the page.
        if(usageTool!=null)Heading(usageTool,()=>{usageTool=null;ShowPage(Page.Usage,false);});
        else Heading(Tr("AI limitleri","AI limits"));
        panel.At(Round(Tr("Yenile","Refresh"),"\uE72C",()=>_=RefreshUsage(true),40,Tile,White,16),248,78);
        usageBoard=panel.At(Surface(316,374),24,134);
        DrawUsage();
        _=RefreshUsage();
    }

    void DrawUsage()
    {
        if(page!=Page.Usage || usageBoard==null)return;
        // Redrawing a focused card would drop the keyboard position.
        var focused=(System.Windows.Input.Keyboard.FocusedElement as FrameworkElement)?.Uid;
        usageBoard.Children.Clear();
        if(usageTool!=null)UsageDetail(usageTool);
        else
        {
            int y=0;
            foreach(var tool in aiTools)
            {
                var card=usageBoard.At(UsageCard(tool),0,y);
                card.Uid="usage-"+tool;
                if(card.Uid==focused)card.Focus();
                y+=114;
            }
            if(aiTools.Length==0)
            {
                var empty=usageBoard.At(Label(Tr("Claude Code, Codex veya Antigravity CLI bulunamadı.","Claude Code, Codex or Antigravity CLI was not found."),14,Muted),2,4);
                empty.Width=300;empty.TextWrapping=TextWrapping.Wrap;
            }
        }
        var stamp=usageBusy?Tr("Okunuyor…","Reading…"):usageAt==DateTimeOffset.MinValue?"":
            Tr("Kalan oranlar · Güncellendi ","Share left · Updated ")+usageAt.LocalDateTime.ToString("HH:mm");
        usageBoard.At(Label(stamp,12.5,Muted),2,349);
    }

    Button UsageCard(string tool)
    {
        usage.TryGetValue(tool,out var report);
        var card=Surface(284,88);
        card.At(Label(tool,15,White,true),0,0);
        var spoken=tool;
        if(report?.State==UsageState.Ready)
        {
            if(report.Note!="")
            {
                var note=card.At(Label(report.Note,12,Amber),110,2);
                note.Width=174;note.TextAlignment=TextAlignment.Right;
            }
            int y=25;
            foreach(var window in report.Main!.Windows.Take(2))
            {
                UsageLine(card,window,284,y);
                spoken+=" · "+UsageSpan(window)+" "+Tr($"{Percent(window.Left)} kaldı",$"{Percent(window.Left)} left");
                y+=33;
            }
        }
        else
        {
            var text=report==null?Tr("Okunuyor…","Reading…"):report.Note;
            var line=card.At(Label(text,13.5,Muted),0,34);
            line.Width=284;line.TextWrapping=TextWrapping.Wrap;
            spoken+=" · "+text;
        }
        return ActionButton(spoken,card,312,106,()=>{
            if(report?.State!=UsageState.Ready)return;
            usageTool=tool;
            ShowPage(Page.Usage,false);
        },Tile);
    }

    void UsageLine(Canvas target,UsageWindow window,double width,double y)
    {
        target.At(Label(UsageSpan(window),13,White),0,y);
        var reset=target.At(Label(UsageReset(window),12.5,Muted),72,y+.5);
        reset.Width=width-72-46;
        var value=target.At(Label(Percent(window.Left),13.5,UsageColor(window.Left),true),width-46,y-.5);
        value.Width=46;value.TextAlignment=TextAlignment.Right;
        target.At(Pill(width,4,"#3A3A41",2),0,y+22);
        if(window.Left>0)target.At(Pill(Math.Max(4,width*window.Left/100d),4,UsageColor(window.Left),2),0,y+22);
    }

    void UsageDetail(string tool)
    {
        if(!usage.TryGetValue(tool,out var report) || report.State!=UsageState.Ready)return;
        var list=new StackPanel{Width=296};
        var scroll=new ScrollViewer{Content=list,Width=316,Height=338,Focusable=true,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        scroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=FindResource("NearbyScroll");
        System.Windows.Automation.AutomationProperties.SetName(scroll,tool);
        usageBoard!.At(scroll,0,0);
        TextBlock Text(string text,double size,string color,bool bold=false)
        {
            var label=Label(text,size,color,bold);
            label.TextWrapping=TextWrapping.Wrap;
            label.Margin=new Thickness(0,0,0,7);
            list.Children.Add(label);
            return label;
        }
        foreach(var group in report.Groups)
        {
            if(report.Groups.Length>1)Text(group.Title,14.5,White,true);
            var area=Surface(292,group.Windows.Length*36);
            for(int i=0;i<group.Windows.Length;i++)UsageLine(area,group.Windows[i],292,i*36);
            area.Margin=new Thickness(0,0,0,8);
            area.HorizontalAlignment=HorizontalAlignment.Left;
            list.Children.Add(area);
            if(group.Detail!="")Text(group.Detail,12.5,Muted);
        }
        if(report.Details.Length>0)
        {
            Text(tool==AiUsage.Claude?Tr("Bu bilgisayardaki kullanım, yaklaşık","Usage on this computer, approximate"):Tr("Ayrıntı","Details"),14,White,true).Margin=new Thickness(0,8,0,7);
            foreach(var line in report.Details)Text(line,12.5,line.StartsWith("Last ")?White:Muted);
        }
    }

    void SampleUsage()
    {
        DateTimeOffset At(int day,int hour,int minute)=>new(2026,12,day,hour,minute,0,DateTimeOffset.Now.Offset);
        aiTools=AiUsage.Tools;
        usage[AiUsage.Claude]=new(AiUsage.Claude,UsageState.Ready,[new("Claude","",[new(false,73,At(22,15,30)),new(true,70,At(25,18,0))])],[]);
        usage[AiUsage.Codex]=new(AiUsage.Codex,UsageState.Ready,[new("Codex","",[new(false,28,At(22,16,45)),new(true,54,At(28,8,30))])],[]);
        usage[AiUsage.Antigravity]=new(AiUsage.Antigravity,UsageState.Ready,[
            new("Gemini Models","Gemini Neon, Gemini Hydrogen",[new(false,12,At(22,16,29)),new(true,64,At(27,10,6))]),
            new("Claude and GPT models","",[new(false,100,null),new(true,100,null)])],[]);
        usageAt=At(22,14,36);
    }
}
