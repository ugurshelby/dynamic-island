using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using static Isoletta.Kit;
using Path = System.IO.Path;

namespace Isoletta;

public partial class App : Application
{
    Mutex? instance;
    EventWaitHandle? showSignal;
    RegisteredWaitHandle? showWait;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--check"))
        {
            RunChecks();
            return;
        }
        bool preview = e.Args.Contains("--preview");
        DispatcherUnhandledException += (_, fault) => {
            Faults.Write(fault.Exception, Sidebar.Folder);
            fault.Handled = !preview && Faults.CanContinue(Environment.TickCount64);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, fault) => Faults.Write(fault.ExceptionObject as Exception, Sidebar.Folder);
        TaskScheduler.UnobservedTaskException += (_, fault) => { Faults.Write(fault.Exception, Sidebar.Folder); fault.SetObserved(); };
        // Previews are rendered in a chosen language: --preview --lang en
        int lang = Array.IndexOf(e.Args,"--lang");
        if (preview) Locale.Choice = lang >= 0 && lang+1 < e.Args.Length ? e.Args[lang+1] : "tr";
        if (!preview)
        {
            instance = new Mutex(true, @"Local\Isoletta.Sidebar", out bool first);
            showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Isoletta.Sidebar.Show");
            if (!first)
            {
                try { showSignal.Set(); } catch (Exception) { }
                showSignal.Dispose();
                showSignal = null;
                instance.Dispose();
                instance = null;
                Shutdown();
                return;
            }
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
            int shots = Array.IndexOf(e.Args,"--shots");
            if (shots >= 0 && shots+1 < e.Args.Length) panel.ExportShots(e.Args[shots+1]);
            else panel.ExportPreview();
            Shutdown();
            return;
        }
        if (showSignal != null)
            showWait = ThreadPool.RegisterWaitForSingleObject(showSignal, (_, _) =>
                Dispatcher.BeginInvoke(panel.OpenPanel), null, -1, false);
        panel.Show();
        panel.StartIsland();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        showWait?.Unregister(null);
        showSignal?.Dispose();
        instance?.Dispose();
        base.OnExit(e);
    }
}

enum Page { Home, Rail, Handle, Volume, Light, Notes, Focus, Settings, Mixer, Power, WifiList, BluetoothList, IslandSettings, Calculator, Usage }

internal sealed partial class Sidebar : Window
{
    const double W = 364, H = 566;
    internal static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Isoletta");
    // The app was called Kenar before its first release. Copy the note and settings once; the originals stay.
    static void KeepEarlierFiles()
    {
        string earlier = Path.Combine(Path.GetDirectoryName(Folder)!, "Kenar");
        if (Directory.Exists(Folder) || !Directory.Exists(earlier)) return;
        try
        {
            Directory.CreateDirectory(Folder);
            foreach (string name in new[] { "not.txt", "preferences.txt" })
                if (File.Exists(Path.Combine(earlier, name)))
                    File.Copy(Path.Combine(earlier, name), Path.Combine(Folder, name));
        }
        catch (Exception) { }
    }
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
    bool hotkeysEnabled = true, fullscreenHidden, sessionEnding, forceClose, closing;
    int modalDepth;
    bool ModalBusy => modalDepth > 0;
    long lastBrightnessPoll;
    double settingsScroll;
    TrayIcon? tray;
    IntPtr windowHandle;
    string? startupHotKeyError;
    string note = "";
    DateTimeOffset? deadline;
    int focusMinutes = 25,focusSeconds;
    TimeSpan FocusDuration=>TimeSpan.FromSeconds(60*focusMinutes+focusSeconds);
    static string FocusStamp(TimeSpan t)
    {
        var r = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling(t.TotalSeconds)));
        return r.TotalHours >= 1 ? $"{(int)r.TotalHours:00}:{r:mm\\:ss}" : r.ToString(@"mm\:ss");
    }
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
    TextBlock? powerLevel, powerDetail;
    internal bool IsIslandVisible => islandEnabled && island != null;
    internal bool IsFocusing => Focusing;
    internal bool IsFocusPaused => paused != null;

    public Sidebar(bool preview)
    {
        this.preview = preview;
        Title = "Isoletta";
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

        KeepEarlierFiles();
        try
        {
            var path = Path.Combine(Folder, "preferences.txt");
            // A scanner or a backup can hold the file for a moment. Defaults would then replace it on the next change.
            for (int attempt = 0; File.Exists(path); attempt++)
            {
                try { ParsePreferences(File.ReadAllText(path)); break; }
                catch (IOException) when (attempt < 8) { Thread.Sleep(50); }
            }
        }
        catch (Exception) { preferencesUnread = true; }
        Startup.RepairAutoStart();
        device.MediaChanged=()=>Dispatcher.BeginInvoke(QueueMediaRefresh);
        Hardware.SoundChanged=()=>Dispatcher.BeginInvoke(SoundMoved);
        mediaDelay.Tick+=(_,_)=>{mediaDelay.Stop();_=PollMedia();};
        PositionPanel();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplayChanged;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += UserPreferenceChanged;
        Microsoft.Win32.SystemEvents.PowerModeChanged += PowerChanged;
        if (Application.Current != null) Application.Current.SessionEnding += OnSessionEnding;
        SourceInitialized += (_, _) => {
            Startup.HideFromAltTab(this);
            windowHandle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(windowHandle)?.AddHook(ShellMessage);
            tray = new TrayIcon(windowHandle, this);
            startupHotKeyError = ApplyHotKeys();
        };
        Closed += (_,_) => {
            closing = true;
            Hardware.SoundChanged = null;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplayChanged;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged -= UserPreferenceChanged;
            Microsoft.Win32.SystemEvents.PowerModeChanged -= PowerChanged;
            if (Application.Current != null) Application.Current.SessionEnding -= OnSessionEnding;
            Startup.UnregisterHotKeys(windowHandle);
            tray?.Dispose();
            tray = null;
            EndDiscovery();
            island?.Close();
            links.Dispose();
            pointerTimer.Stop();
            tick.Stop();mediaDelay.Stop();StopUsage();device.StopTracking();
            SaveNote();
        };
        Closing += (_,e) => {
            if (!sessionEnding && !forceClose && !SaveNote())
            {
                forceClose = true;
                e.Cancel = true;
                ShowNoteRecovery();
                Message(Tr("Not kaydedilemedi. Metni kopyala.","Could not save note. Copy your text."));
            }
        };
        Deactivated += (_,_) => {
            if (autoHide && !device.RadioBusy && !IsDiscovering && !ModalBusy && page is not (Page.Handle or Page.Rail or Page.Notes or Page.Calculator)) ShowPage(Page.Rail);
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
        Loaded += (_,_) => {
            tick.Start(); Tick(); EnableProximity(); FindAiTools();
            if (startupHotKeyError != null) { Message(startupHotKeyError); startupHotKeyError = null; }
        };
    }

    internal void ParsePreferences(string config)
    {
        var tokens = config.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var flags = new HashSet<string>(tokens, StringComparer.Ordinal);
        right = flags.Contains("right");
        var duration = tokens.FirstOrDefault(t => t.StartsWith("timer=", StringComparison.Ordinal));
        if (duration != null && int.TryParse(duration[6..], out int seconds) && seconds is > 0 and < 86400)
            (focusMinutes, focusSeconds) = (seconds / 60, seconds % 60);
        autoHide = !flags.Contains("manual");
        Fx.Reduce = flags.Contains("reduce-motion");
        hoverEnabled = !flags.Contains("no-hover");
        islandEnabled = !flags.Contains("no-island");
        notifications = !flags.Contains("no-alerts");
        showText = flags.Contains("show-text");
        hideInFullscreen = !flags.Contains("over-games");
        usageAlerts = flags.Contains("usage-alerts");
        hotkeysEnabled = !flags.Contains("no-hotkeys");
        Locale.Choice = tokens.FirstOrDefault(t => t.StartsWith("lang=", StringComparison.Ordinal))?[5..] ?? "auto";
    }

    void OnSessionEnding(object sender, SessionEndingCancelEventArgs e) => sessionEnding = true;

    IntPtr ShellMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Startup.WmHotkey)
        {
            handled = true;
            int id = wParam.ToInt32();
            if (id == Startup.PanelHotKey) TogglePanelFromHotKey();
            else if (id == Startup.IslandHotKey) ToggleIslandFromHotKey();
            else if (id == Startup.MicrophoneHotKey) ToggleMicrophone();
            return 0;
        }
        tray?.HandleMessage(msg, lParam, ref handled);
        return 0;
    }

    string? ApplyHotKeys()
    {
        if (preview || windowHandle == 0) return null;
        if (!hotkeysEnabled) { Startup.UnregisterHotKeys(windowHandle); return null; }
        return Startup.RegisterHotKeys(windowHandle);
    }

    public void OpenPanel()
    {
        fullscreenHidden = false;
        if (!IsVisible) Show();
        ShowPage(Page.Home);
        Activate();
    }

    internal void OpenSettings()
    {
        fullscreenHidden = false;
        if (!IsVisible) Show();
        ShowPage(Page.Settings);
        Activate();
    }

    void TogglePanelFromHotKey()
    {
        if (fullscreenHidden || !IsVisible || page is Page.Handle or Page.Rail) OpenPanel();
        else ShowPage(Page.Rail);
    }

    void ToggleIslandFromHotKey()
    {
        if (island == null)
        {
            islandEnabled = true;
            StartIsland();
            SavePreferences();
        }
        island?.ToggleFromKeyboard();
    }

    internal void ToggleIslandFromTray()
    {
        islandEnabled = !IsIslandVisible;
        if (islandEnabled) StartIsland();
        else { island?.Close(); island = null; }
        SavePreferences();
        if (page == Page.IslandSettings) ShowPage(Page.IslandSettings, false);
    }

    internal void ToggleOrPauseFocus()
    {
        if (!Focusing) ToggleFocus();
        else PauseFocus();
    }

    internal void ApplyLanguage(string? focusUid = null)
    {
        ShowPage(page, false);
        island?.RefreshLocale();
        tray?.RefreshLocale();
        if (!preview) _ = device.RefreshConnections();
        if (focusUid != null) FocusByUid(focusUid);
    }

    void DisplayChanged(object? sender, EventArgs e)
    {
        Hardware.ResetBrightness();
        lastBrightnessPoll = 0;
        Dispatcher.BeginInvoke(() => {
            // The built-in display may be gone, so its last level no longer counts.
            if (!writingLight) device.Brightness = -1;
            PositionPanel();
            if (IsLoaded) _ = Poll(true);
        });
    }

    void UserPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (e.Category is Microsoft.Win32.UserPreferenceCategory.Desktop or Microsoft.Win32.UserPreferenceCategory.Window or Microsoft.Win32.UserPreferenceCategory.General)
            Dispatcher.BeginInvoke(PositionPanel);
    }

    void PowerChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        if (e.Mode != Microsoft.Win32.PowerModes.Resume) return;
        Dispatcher.BeginInvoke(() => {
            Hardware.ResetBrightness();
            lastBrightnessPoll = 0;
            island?.RestartWatchers();
            _ = Poll(true);
            _ = PollMedia();
            Tick();
        });
    }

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
            focusTotal = TimeSpan.Zero;
            System.Media.SystemSounds.Asterisk.Play();
            if (page==Page.Focus) ShowPage(Page.Focus,false);
            if (island==null) Message(Tr("Odak süresi tamamlandı","Focus session complete"));
            else island.Notify(new("timer",Tr("Odak tamamlandı","Focus complete"),Tr("Kısa bir mola ver","Take a short break"),"done",Mint,Page.Focus,Priority:4),6000);
        }
        CheckAwake();
        bool fullScreen = !preview && hideInFullscreen && IslandWindow.FullScreen();
        bool hideSidebar = fullScreen && !IsActive;
        if (hideSidebar != fullscreenHidden)
        {
            fullscreenHidden = hideSidebar;
            if (fullscreenHidden) Hide();
            else if (!preview) Show();
        }
        UpdateLabels();
        island?.Pulse(fullScreen);
        if (island != null && !island.IsHidden) { counter++; _=Poll(counter%4==1); return; }
        if (fullscreenHidden || IsDiscovering) return;
        if (page == Page.Power) { device.Battery = Hardware.Battery(); UpdateLabels(); }
        if (page is Page.Handle or Page.Notes or Page.Settings or Page.Focus or Page.Mixer or Page.Power or Page.Usage) return;
        counter++;
        _ = Poll(counter % 6 == 1);
    }

    async Task Poll(bool full)
    {
        if (preview) return;
        bool islandActive = island != null && !island.IsHidden;
        if (page == Page.Home || islandActive) _ = PollMedia();
        if (busy) { refreshAgain |= full; return; }
        busy = true;
        try
        {
            int sv = soundVersion, lv = lightVersion;
            if (!writingSound && (islandActive || page is Page.Home or Page.Volume))
            {
                var audio = await Task.Run(() => Hardware.Sound());
                if (sv == soundVersion && !writingSound) (device.Sound,device.Silent) = audio;
                UpdateLabels();
            }
            long now = Environment.TickCount64;
            bool dueBrightness = device.Brightness < 0
                ? (full || lastBrightnessPoll == 0)
                : now - lastBrightnessPoll >= 10_000;
            if (dueBrightness && (islandActive || page is Page.Home or Page.Light) && !LightMoving)
            {
                lastBrightnessPoll = now;
                int read = await Task.Run(() => Hardware.Brightness());
                if (lv == lightVersion && !LightMoving && (read >= 0 || device.Brightness < 0)) device.Brightness = read;
                UpdateLabels();
            }
            if (full && islandActive && !writingMicrophone)
            {
                var muted = await Task.Run(() => Hardware.Microphone());
                if (!writingMicrophone) device.MicrophoneMuted = muted;
            }
            if (full && (NeedsHomeData || islandActive)) await device.RefreshConnections();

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
        if (mediaBusy || preview || page != Page.Home && (island == null || island.IsHidden)) return;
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
                    if(applied.Level<0)Message(Tr("Ses çıkışı bulunamadı","No audio output found"));
                }
            }
        }
        finally{writingSound=false;UpdateLabels();}
        if(soundMoved)SoundMoved();
    }

    bool readingSound, soundMoved;
    // Volume keys and other apps change the level between two polls.
    async void SoundMoved()
    {
        soundMoved = true;
        if (readingSound || closing) return;
        readingSound = true;
        try
        {
            while (soundMoved && !writingSound && (island is { IsHidden: false } || page is Page.Home or Page.Volume))
            {
                soundMoved = false;
                int version = soundVersion;
                var audio = await Task.Run(() => Hardware.Sound());
                if (closing) break;
                if (version != soundVersion || writingSound) { soundMoved = true; continue; }
                (device.Sound,device.Silent) = audio;
                UpdateLabels();
            }
        }
        finally { readingSound = false; }
    }

    // The display reports each step of a change late. Those reports must not move the level back.
    long lightSettled;
    internal bool lightMissed;
    internal bool LightMoving => writingLight || Environment.TickCount64 < lightSettled;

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
        finally { writingLight = false; lightSettled = Environment.TickCount64 + 500; UpdateLabels(); }
        await Task.Delay(550);
        if (!lightMissed || LightMoving || closing) return;
        lightMissed = false;
        int version = lightVersion, read = await Task.Run(() => Hardware.Brightness());
        if (read < 0 || version != lightVersion || closing) return;
        device.Brightness = read;
        UpdateLabels();
    }

    async void ControlMedia(int direction)
    {
        if(direction!=0)island?.ChangingTrack(direction);
        if (!await device.Transport(direction)) { Message(Tr("Oynatıcı yanıt vermedi","Player did not respond")); return; }
        await Task.Delay(200);
        await PollMedia();
    }

    void Open(string uri)
    {
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
        catch (Exception) { Message(Tr("Windows bu kısayolu açamadı","Windows could not open this link")); }
    }

    void SetSaveState(string text)
    {
        if (saveState == null) return;
        saveState.Text = text;
        if (!preview && UIElementAutomationPeer.CreatePeerForElement(saveState) is AutomationPeer peer)
            peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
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
            forceClose = false;
            HideNoteRecovery();
            SetSaveState(Tr("Bu bilgisayara kaydedildi","Saved on this PC"));
            return true;
        }
        catch (Exception)
        {
            ShowNoteRecovery();
            SetSaveState(Tr("Kaydedilemedi · Metni kopyala","Could not save · Copy your text"));
            return false;
        }
    }

    void Preferences()
    {
        PositionPanel();
        ShowPage(page==Page.IslandSettings ? Page.IslandSettings : Page.Settings,false);
        SavePreferences();
    }

    bool preferencesUnread;
    void SavePreferences()
    {
        if(preview)return;
        try
        {
            if(hoverEnabled)pointerTimer.Start();else pointerTimer.Stop();
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder,"preferences.txt");
            // The settings on disk were never read, so keep them next to the new file.
            if (preferencesUnread) { File.Copy(path, path + ".old", true); preferencesUnread = false; }
            File.WriteAllText(path + ".tmp",
                (right ? "right" : "left") + (autoHide ? " auto" : " manual") + (hoverEnabled ? "" : " no-hover") + (Fx.Reduce?" reduce-motion":"") +
                (islandEnabled ? "" : " no-island") + (notifications ? "" : " no-alerts") +
                (showText ? " show-text" : "") + (hideInFullscreen ? "" : " over-games")+(usageAlerts ? " usage-alerts" : "")+
                (hotkeysEnabled ? "" : " no-hotkeys")+" lang="+Locale.Choice+" timer="+(60*focusMinutes+focusSeconds));
            File.Move(path + ".tmp", path, true);
        }
        catch (Exception) { Message(Tr("Tercihler kaydedilemedi","Could not save preferences")); }
    }

    async void Message(string caption)
    {
        if (island != null && !island.IsHidden && page is Page.Handle or Page.Rail)
        {
            island.Notify(new("info","Isoletta",caption,"dot",Azure,page==Page.Rail?Page.Home:Page.Handle,Priority:3),2800);
            return;
        }
        int id=++messageId;
        bool show=toast==null || !stage.Children.Contains(toast);
        if(show)
        {
            toast=Pill(260,40,"#39393E",12);
            toast.IsHitTestVisible=false;
            double x = panelWidth >= 260 ? 52 : right ? W - 268 : 8;
            stage.At(toast,x,488);
        }
        var bubble=toast!;
        var label=Label(caption,13,White,true);
        label.HorizontalAlignment=HorizontalAlignment.Center;
        label.MaxWidth=238;
        AutomationProperties.SetLiveSetting(label,AutomationLiveSetting.Polite);
        bubble.Child=label;
        if(!preview && UIElementAutomationPeer.CreatePeerForElement(label) is AutomationPeer peer)
            peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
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
        hasCursor = false;
        if (page==Page.Calculator)LeaveCalculator();
        if (target!=Page.Usage)usageTool=null;
        usageBoard=null;
        if(target!=Page.Calculator)study=Study.Keys;
        if (page == Page.Notes && !SaveNote()) { ShowNoteRecovery(); Message(Tr("Önce notu kopyala","Copy your note first")); return; }
        if (page == Page.Settings && panel.Children.OfType<ScrollViewer>().FirstOrDefault() is { } sv) settingsScroll = sv.VerticalOffset;
        if (target != Page.Settings) settingsScroll = 0;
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
        panel.ContextMenu = Menu((Tr("Ana panel","Home panel"),()=>ShowPage(Page.Home)),(Tr("Panel ayarları","Panel settings"),()=>ShowPage(Page.Settings)),(Tr("Kenara gizle","Hide to edge"),()=>ShowPage(Page.Handle)));
        pages.At(panel,right ? W-w : 0,(H-h)/2);
        volume = light = null;
        time = date = remaining = focusState = wifiState = btState = title = artist = battery = saveState = null;
        wifiDot = btDot = play = previous = next = musicFolder = mediaInfo = null;
        cover = cell = null;
        powerLevel = powerDetail = null;
        noteBox = null; noteFrame = null; noteRecovery = null;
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
            case Page.Usage: UsagePage(); break;
        }
        UpdateLabels();
        if(animate)AnimatePage(prev,oldWidth,oldHeight,w,h);
        if (keyboard && target is not (Page.Notes or Page.Calculator)) panel.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        if (IsLoaded && prev != target && target is Page.Home or Page.Light or Page.Volume or Page.Rail) _ = Poll(true);

    }
}
