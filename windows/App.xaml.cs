using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using static Kenar.Kit;
using Path = System.IO.Path;

namespace Kenar;

public partial class App : Application
{
    Mutex? instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--check"))
        {
            RunChecks();
            return;
        }
        bool preview = e.Args.Contains("--preview");
        if (!preview)
        {
            instance = new Mutex(true, @"Local\Kenar.Sidebar", out bool first);
            if (!first) { Shutdown(); return; }
        }
        EventManager.RegisterClassHandler(typeof(ToolTip),ToolTip.OpenedEvent,new RoutedEventHandler((sender,_)=>{
            if(sender is ToolTip tip)Fx.Popup(tip,tip.PlacementTarget,125);
        }));
        EventManager.RegisterClassHandler(typeof(ContextMenu),ContextMenu.OpenedEvent,new RoutedEventHandler((sender,_)=>{
            if(sender is ContextMenu menu)Fx.Popup(menu,menu.PlacementTarget,160);
        }));
        var panel = new Sidebar(preview);
        if (preview)
        {
            panel.ExportPreview();
            Shutdown();
            return;
        }
        panel.Show();
        panel.StartIsland();
    }
}

enum Page { Home, Rail, Handle, Volume, Light, Notes, Focus, Settings, Mixer, Power, WifiList, BluetoothList, IslandSettings, Calculator }

internal sealed partial class Sidebar : Window
{
    const double W = 364, H = 566;
    static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kenar");
    readonly Canvas stage = Surface(W,H);
    readonly DeviceState device = new();
    readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly DispatcherTimer noteDelay = new() { Interval = TimeSpan.FromMilliseconds(400) };
    readonly bool preview;
    readonly System.Windows.Shapes.Path shape = new() { Fill = Ink("#050506"), Stretch = Stretch.None };
    readonly ScaleTransform shellScale = new();
    Canvas panel = Surface(W,H);
    Page page;
    bool right, autoHide = true, busy, mediaBusy, refreshAgain, noteDirty, noteLoaded, canSave;
    string note = "";
    DateTimeOffset? deadline;
    int focusMinutes = 25,focusSeconds;
    TimeSpan FocusDuration=>TimeSpan.FromSeconds(60*focusMinutes+focusSeconds);
    static string FocusStamp(TimeSpan t)=>TimeSpan.FromSeconds(Math.Max(0,Math.Ceiling(t.TotalSeconds)))
        .ToString(t.TotalHours>=1 ? @"hh\:mm\:ss" : @"mm\:ss");
    int counter, soundVersion, lightVersion;
    int? queuedLight;
    bool writingLight;
    TextBlock? time, date, remaining, focusState, wifiState, btState, title, artist, battery, saveState;
    Button? play, next, previous, wifiDot, btDot, musicFolder, mediaInfo;
    Border? cover, cell;
    Meter? volume, light;
    Border? toast;
    int messageId;
    double panelWidth;
    readonly Viewbox frame;
    bool NeedsHomeData => page is Page.Home or Page.Rail;

    public Sidebar(bool preview)
    {
        this.preview = preview;
        Title = "Kenar";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        ShowInTaskbar = false;
        Width = W;
        Height = H;
        FontFamily = new FontFamily("Segoe UI");
        TextOptions.SetTextFormattingMode(stage, TextFormattingMode.Ideal);
        frame = new Viewbox { Child = stage, Stretch = Stretch.Uniform };
        Content = frame;
        shape.RenderTransform = shellScale;
        stage.Children.Add(shape);
        stage.At(pages,0,0);
        if (preview) return;

        try
        {
            var path = Path.Combine(Folder, "preferences.txt");
            if (File.Exists(path))
            {
                var config = File.ReadAllText(path);
                right = config.Contains("right");
                var duration=config.Split(' ').FirstOrDefault(t=>t.StartsWith("timer="));
                if(duration!=null && int.TryParse(duration[6..],out int seconds) && seconds is >0 and <86400)
                    (focusMinutes,focusSeconds)=(seconds/60,seconds%60);
                autoHide = !config.Contains("manual");
                Fx.Reduce=config.Contains("reduce-motion");
                hoverEnabled = !config.Contains("no-hover");
                islandEnabled = !config.Contains("no-island");
                notifications = !config.Contains("no-alerts");
                showText = config.Contains("show-text");
                hideInFullscreen = !config.Contains("over-games");
            }
        }
        catch (IOException) { }
        device.MediaChanged=()=>Dispatcher.BeginInvoke(QueueMediaRefresh);
        mediaDelay.Tick+=(_,_)=>{mediaDelay.Stop();_=PollMedia();};
        PositionPanel();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplayChanged;
        Closed += (_,_) => {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplayChanged;
            EndDiscovery();
            island?.Close();
            links.Dispose();
            pointerTimer.Stop();
            tick.Stop();mediaDelay.Stop();device.StopTracking();
            SaveNote();
        };
        Closing += (_,e) => { if (!SaveNote()) { e.Cancel = true; Message("Not kaydedilemedi. Metni kopyala."); } };
        Deactivated += (_,_) => {
            if (autoHide && !device.RadioBusy && !IsDiscovering && page is not (Page.Handle or Page.Rail or Page.Notes or Page.Calculator)) ShowPage(Page.Rail);
        };
        PreviewKeyDown += (_,e) => {
            if (page==Page.Calculator && HandleCalcKey(e)) return;
            if(e.Key!=Key.Escape && !(e.SystemKey==Key.Left && Keyboard.Modifiers==ModifierKeys.Alt))return;
            e.Handled=true;BackOne(false);
        };
        PreviewMouseDown+=(_,e)=>{
            if(e.ChangedButton!=MouseButton.XButton1 || Mouse.Captured!=null)return;
            e.Handled=true;BackOne(true);
        };
        noteDelay.Tick += (_,_) => SaveNote();
        ShowPage(Page.Home, false);
        tick.Tick += (_,_) => Tick();
        Loaded += (_,_) => { tick.Start(); Tick(); EnableProximity(); };
    }

    void DisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(PositionPanel);

    void PositionPanel()
    {
        var area = SystemParameters.WorkArea;
        var scale = Math.Min(1, Math.Min(area.Height / H, area.Width / W));
        Width = W * scale;
        Height = H * scale;
        Left = right ? area.Right - Width : area.Left;
        Top = area.Top + (area.Height - Height) / 2;
        island?.Reposition();
    }

    void Tick()
    {
        if (deadline is { } end && end <= DateTimeOffset.Now)
        {
            deadline = null;
            System.Media.SystemSounds.Asterisk.Play();
            if (page==Page.Focus) ShowPage(Page.Focus,false);
            if (island==null) Message("Odak süresi tamamlandı");
            else island.Notify(new("timer","Odak tamamlandı","Kısa bir mola ver","done",Mint,Page.Focus,Priority:4),6000);
        }
        UpdateLabels();
        island?.Pulse();
        if (island != null) { counter++; _=Poll(counter%4==1); return; }
        if (IsDiscovering) return;
        if (page == Page.Power) device.Battery = Hardware.Battery();
        if (page is Page.Handle or Page.Notes or Page.Settings or Page.Focus or Page.Mixer or Page.Power) return;
        counter++;
        _ = Poll(counter % 6 == 1);
    }

    async Task Poll(bool full)
    {
        if (preview) return;
        if (page == Page.Home || island!=null) _ = PollMedia();
        if (busy) { refreshAgain |= full; return; }
        busy = true;
        try
        {
            int sv = soundVersion, lv = lightVersion;
            if (!writingSound && (island!=null || page is Page.Home or Page.Volume))
            {
                var audio = await Task.Run(() => Hardware.Sound());
                if (sv == soundVersion && !writingSound) (device.Sound,device.Silent) = audio;
                UpdateLabels();
            }
            if ((full || device.Brightness < 0 || island!=null && counter%2==0) && (island!=null || page is Page.Home or Page.Light) && !writingLight)
            {
                int read = await Task.Run(() => Hardware.Brightness());
                if (lv == lightVersion && !writingLight && (read >= 0 || device.Brightness < 0)) device.Brightness = read;
                UpdateLabels();
            }
            if (full && (NeedsHomeData || island!=null)) await device.RefreshConnections();

            UpdateLabels();
        }
        finally
        {
            busy = false;
            if (refreshAgain) { refreshAgain = false; _ = Poll(true); }
        }
    }

    readonly DispatcherTimer mediaDelay=new(){Interval=TimeSpan.FromMilliseconds(90)};
    void QueueMediaRefresh()
    {
        if(IsLoaded && !mediaDelay.IsEnabled)mediaDelay.Start();
    }

    async Task PollMedia()
    {
        if (mediaBusy || preview || page != Page.Home && island==null) return;
        mediaBusy = true;
        try { await device.RefreshMedia(); UpdateLabels(); }
        catch (Exception) { /* Retry on next tick without blocking display or audio. */ }
        finally { mediaBusy = false; }
    }

    bool writingSound;
    (int? Level,bool Mute)? queuedSound;

    async void SetSound(int? value,bool silent)
    {
        soundVersion++;
        if(value.HasValue)device.Sound=value.Value;
        device.Silent=silent;
        queuedSound=(value??queuedSound?.Level,silent);
        UpdateLabels();
        if(writingSound)return;
        writingSound=true;
        try
        {
            while(queuedSound is {} request)
            {
                queuedSound=null;
                var applied=await Task.Run(()=>Hardware.Sound(request.Level,request.Mute));
                if(queuedSound==null)
                {
                    (device.Sound,device.Silent)=applied;
                    if(applied.Level<0)Message("Ses çıkışı bulunamadı");
                }
            }
        }
        finally{writingSound=false;UpdateLabels();}
    }

    async void SetBrightness(int level)
    {
        queuedLight = level;
        device.Brightness = level;
        UpdateLabels();
        lightVersion++;
        if (writingLight) return;
        writingLight = true;
        try
        {
            while (queuedLight is int n)
            {
                queuedLight = null;
                int written = await Task.Run(() => Hardware.Brightness(n));
                if (queuedLight == null) device.Brightness = written;
                if (written < 0)
                {
                    queuedLight = null;
                    Message(Hardware.DisplayError);
                    device.Brightness = await Task.Run(()=>Hardware.Brightness());
                    break;
                }
                await Task.Delay(55);
            }
        }
        finally { writingLight = false; UpdateLabels(); }
    }

    async void ControlMedia(int direction)
    {
        if(direction!=0)island?.ChangingTrack(direction);
        if (!await device.Transport(direction)) { Message("Oynatıcı yanıt vermedi"); return; }
        await Task.Delay(200);
        await PollMedia();
    }

    void Open(string uri)
    {
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
        catch (Exception) { Message("Windows bu kısayolu açamadı"); }
    }

    bool SaveNote()
    {
        noteDelay.Stop();
        if (!noteDirty) return true;
        if (!canSave) return false;
        try
        {
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, "not.txt");
            File.WriteAllText(path + ".tmp", note);
            File.Move(path + ".tmp",path,true);
            noteDirty = false;
            if (saveState != null) saveState.Text = "Bu bilgisayara kaydedildi";
            return true;
        }
        catch (Exception)
        {
            if (saveState != null) saveState.Text = "Kaydedilemedi · Metni kopyala";
            return false;
        }
    }

    void Preferences()
    {
        PositionPanel();
        ShowPage(page==Page.IslandSettings ? Page.IslandSettings : Page.Settings,false);
        SavePreferences();
    }

    void SavePreferences()
    {
        if(preview)return;
        try
        {
            if(hoverEnabled)pointerTimer.Start();else pointerTimer.Stop();
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder,"preferences.txt"),
                (right ? "right" : "left") + (autoHide ? " auto" : " manual") + (hoverEnabled ? "" : " no-hover") + (Fx.Reduce?" reduce-motion":"") +
                (islandEnabled ? "" : " no-island") + (notifications ? "" : " no-alerts") +
                (showText ? " show-text" : "") + (hideInFullscreen ? "" : " over-games")+" timer="+(60*focusMinutes+focusSeconds));
        }
        catch (Exception) { Message("Tercihler kaydedilemedi"); }
    }

    async void Message(string caption)
    {
        int id=++messageId;
        bool show=toast==null || !stage.Children.Contains(toast);
        if(show)
        {
            toast=Pill(260,40,"#39393E",12);
            toast.IsHitTestVisible=false;
            stage.At(toast,52,488);
        }
        var bubble=toast!;
        var label=Label(caption,13,White,true);
        label.HorizontalAlignment=HorizontalAlignment.Center;
        label.MaxWidth=238; bubble.Child=label;
        bool animate=Fx.Pointer && !preview;
        if(animate && show)Fx.Enter(bubble,0,7,160);
        else
        {
            Fx.Fade(bubble,1,animate?100:0);
            if(bubble.RenderTransform is TranslateTransform t)Fx.To(t,TranslateTransform.YProperty,0,animate?100:0);
        }
        await Task.Delay(2500);
        if(id!=messageId || !stage.Children.Contains(bubble))return;
        if(animate && Fx.Enabled)
        {
            if(bubble.RenderTransform is TranslateTransform t)Fx.To(t,TranslateTransform.YProperty,5,125);
            Fx.Fade(bubble,0,125);
            await Task.Delay(125);
        }
        if(id==messageId){stage.Children.Remove(bubble);toast=null;}
    }

    void ShowPage(Page target, bool animate = true, bool fromHover=false)
    {
        if (!fromHover || target!=Page.Home)temporaryPage=null;
        if (target is Page.Handle or Page.Rail)handleDwell.Block();
        if (page==Page.Calculator)LeaveCalculator();
        if(target!=Page.Calculator)study=Study.Keys;
        if (page == Page.Notes && !SaveNote()) { Message("Önce notu kopyala"); return; }
        if (IsDiscovering) EndDiscovery();
        var prev = page;
        page = target;
        double oldWidth = panelWidth * Math.Abs(shellScale.ScaleX);
        double oldHeight = shape.Height * shellScale.ScaleY;
        var (w,h,neck) = page switch {
            Page.Handle => (18d,146d,36d), Page.Rail => (70d,496d,76d),
            Page.Volume or Page.Light => (80d,336d,62d), _ => (W,H,76d)
        };
        panelWidth = w;
        bool keyboard = Keyboard.IsKeyDown(Key.Enter) || Keyboard.IsKeyDown(Key.Space) || InputManager.Current.MostRecentInputDevice is KeyboardDevice;
        if(fromHover)keyboard=false;
        animate &= !preview && Fx.Enabled && !keyboard && oldWidth > 0;
        double reach = Math.Min(60, w * .57);
        double start = w - reach;
        double bend = neck * .55;
        double flat = Math.Min(52,neck*.70);
        shape.Data = Geometry.Parse(FormattableString.Invariant(
            $"M0,0 C0,{bend} {start*.18},{flat} {start},{flat} C{w-reach*.4},{flat} {w},{flat+reach*.22} {w},{flat+reach} L{w},{h-flat-reach} C{w},{h-flat-reach*.22} {w-reach*.4},{h-flat} {start},{h-flat} C{start*.18},{h-flat} 0,{h-bend} 0,{h} Z"));
        shape.Width = w;
        shape.Height = h;
        Canvas.SetLeft(shape,right ? W : 0);
        Canvas.SetTop(shape,(H-h)/2);
        shellScale.CenterY = h/2;
        shellScale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
        shellScale.BeginAnimation(ScaleTransform.ScaleYProperty,null);
        shellScale.ScaleX = right ? -1 : 1;
        shellScale.ScaleY = 1;
        ClipPages();
        // The stage owns the shape but the nested viewport owns its content.
        // Re-measure both together, even before a presentation source is attached.
        stage.InvalidateMeasure();
        pages.Children.Remove(panel);
        if (toast != null) stage.Children.Remove(toast);
        panel = Surface(w,h);
        panel.ContextMenu = Menu(("Ana panel",()=>ShowPage(Page.Home)),("Panel ayarları",()=>ShowPage(Page.Settings)),("Kenara gizle",()=>ShowPage(Page.Handle)));
        pages.At(panel,right ? W-w : 0,(H-h)/2);
        volume = light = null;
        time = date = remaining = focusState = wifiState = btState = title = artist = battery = saveState = null;
        wifiDot = btDot = play = previous = next = musicFolder = mediaInfo = null;
        cover = cell = null;
        switch (target)
        {
            case Page.Home: Home(); break;
            case Page.Calculator: CalculatorPage(); break;
            case Page.WifiList: case Page.BluetoothList: BeginDiscovery(); break;
            case Page.Rail: Rail(); break;
            case Page.Handle: Handle(); break;
            case Page.Volume: case Page.Light: SingleMeter(target == Page.Volume); break;
            case Page.Settings: Settings(); break;
            case Page.IslandSettings: IslandOptions(); break;
            case Page.Mixer: MixerPage(); break;
            case Page.Power: PowerPage(); break;
            case Page.Notes: Notes(); break;
            case Page.Focus: FocusPage(); break;
        }
        UpdateLabels();
        if(animate)AnimatePage(prev,oldWidth,oldHeight,w,h);
        if (keyboard && target is not (Page.Notes or Page.Calculator)) panel.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        if (IsLoaded && prev != target && target is Page.Home or Page.Light or Page.Volume or Page.Rail) _ = Poll(true);

    }
}
