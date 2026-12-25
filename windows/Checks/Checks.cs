using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Isoletta;

public partial class App
{
    // Never issue a transport command to a user's own player.
    static async Task CheckPlayer(List<string> log)
    {
        var state = new DeviceState();
        const string original = "Isoletta Media Test 7F21";
        async Task Expect(string title,bool playing)
        {
            for (int i=0;i<16;i++)
            {
                await state.RefreshMedia();
                if (state.Artist == "Isoletta Fixture" && state.Title == title && state.Playing == playing)
                {
                    log.Add($"Fixture · {title} · playing={playing}");
                    return;
                }
                await Task.Delay(400);
            }
            throw new Exception($"Fixture unavailable · sessions={state.Sources.Count}, audio={state.BrowserAudio.HasValue}, error={state.MediaError}");
        }
        await Expect(original,true);
        foreach (var (direction,title,playing) in new[]{ (0,original,false),(0,original,true),(1,"Isoletta Next 7F21",true),(-1,original,true) })
        {
            if (!await state.Transport(direction)) throw new Exception("Transport failed "+direction);
            await Expect(title,playing);
        }
    }

    static async Task CheckLocal(List<string> log)
    {
        // A zero-valued PCM track is played exclusively by this test player.
        using var audio = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        using (var writer = new BinaryWriter(audio.AsStreamForWrite(),System.Text.Encoding.ASCII,true))
        {
            writer.Write("RIFF"u8); writer.Write(480036);
            writer.Write("WAVEfmt "u8); writer.Write(16); writer.Write((short)1);
            writer.Write((short)1); writer.Write(8000); writer.Write(16000);
            writer.Write((short)2); writer.Write((short)16);
            writer.Write("data"u8); writer.Write(480000); writer.Write(new byte[480000]);
            writer.Flush();
        }
        audio.Seek(0);
        using var native = new global::Windows.Media.Playback.MediaPlayer();
        using var source = global::Windows.Media.Core.MediaSource.CreateFromStream(audio,"audio/wav");
        native.CommandManager.IsEnabled=false;
        native.Source=source;
        var controls=native.SystemMediaTransportControls;
        controls.IsEnabled=controls.IsPlayEnabled=controls.IsPauseEnabled=controls.IsPreviousEnabled=controls.IsNextEnabled=true;
        void Track(bool next)
        {
            controls.DisplayUpdater.Type=global::Windows.Media.MediaPlaybackType.Music;
            var meta=controls.DisplayUpdater.MusicProperties;
            meta.Title=next?"Isoletta Next 7F21":"Isoletta Media Test 7F21";
            meta.Artist="Isoletta Fixture";
            controls.DisplayUpdater.Update();
        }
        void Play(bool play)
        {
            if (play) native.Play(); else native.Pause();
            controls.PlaybackStatus=play ? global::Windows.Media.MediaPlaybackStatus.Playing : global::Windows.Media.MediaPlaybackStatus.Paused;
        }
        controls.ButtonPressed+=(_,args)=>{
            switch (args.Button)
            {
                case global::Windows.Media.SystemMediaTransportControlsButton.Pause: Play(false);break;
                case global::Windows.Media.SystemMediaTransportControlsButton.Play: Play(true);break;
                case global::Windows.Media.SystemMediaTransportControlsButton.Next: Track(true);break;
                case global::Windows.Media.SystemMediaTransportControlsButton.Previous: Track(false);break;
            }
        };
        Track(false);
        Play(true);
        try { await CheckPlayer(log); }
        finally { controls.IsEnabled=false; native.Pause(); }
    }

    static async Task ScanBluetooth(List<string> log)
    {
        var controls=new DeviceState();
        var radios=await global::Windows.Devices.Radios.Radio.GetRadiosAsync();
        var bt=radios.FirstOrDefault(r=>r.Kind==global::Windows.Devices.Radios.RadioKind.Bluetooth);
        if (bt==null) {log.Add("Bluetooth radio unavailable");return;}
        var initial=bt.State;
        log.Add("Bluetooth initial="+initial);
        try
        {
            if (initial==global::Windows.Devices.Radios.RadioState.Off)
            {
                var error=await controls.ToggleRadio(false);
                if (error!=null) throw new Exception(error);
                await Task.Delay(1500);
            }
            int max=0,paired=0,nearby=0,container=0;
            bool completed=false;
            using var watcher=new NearbyDevices((list,done)=>{
                max=Math.Max(list.Count,max);
                paired=Math.Max(list.Count(x=>x.Paired),paired);
                nearby=Math.Max(list.Count(x=>!x.Paired),nearby);
                container=Math.Max(list.Count(x=>x.Container!=Guid.Empty),container);
                completed|=done;
            });
            watcher.Start();
            await Task.Delay(14000);
            log.Add($"Discovery devices={max}, paired={paired}, nearby={nearby}, container IDs={container}, completed={completed}");
        }
        finally
        {
            if (initial==global::Windows.Devices.Radios.RadioState.Off)
            {
                for (int i=0;i<3 && bt.State!=initial;i++)
                {
                    await bt.SetStateAsync(initial);
                    await Task.Delay(1000);
                }
            }
            log.Add("Bluetooth restored="+(bt.State==initial)+" state="+bt.State);
            if (bt.State!=initial) throw new Exception("Radio restoration failed");
        }
    }

    // Uses the real inputs, so it does nothing while one of them is recording and puts each back at the end.
    static async Task CheckMicrophones(List<string> log)
    {
        static Dictionary<string, bool> Now()
        {
            using var devices = new NAudio.CoreAudioApi.MMDeviceEnumerator();
            return Microphones.Inputs(devices).ToDictionary(i => i.Id, i => i.Muted);
        }
        static void Write(string id, bool mute)
        {
            using var devices = new NAudio.CoreAudioApi.MMDeviceEnumerator();
            using var device = devices.GetDevice(id);
            device.AudioEndpointVolume.Mute = mute;
        }
        await Task.Run(() => {
            using (var devices = new NAudio.CoreAudioApi.MMDeviceEnumerator())
                foreach (var device in devices.EnumerateAudioEndPoints(NAudio.CoreAudioApi.DataFlow.Capture, NAudio.CoreAudioApi.DeviceState.Active))
                    using (device)
                        for (int i = 0; i < device.AudioSessionManager.Sessions.Count; i++)
                            if (device.AudioSessionManager.Sessions[i].State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive)
                            { log.Add("Microphone test skipped: one is recording"); return; }
            var before = Now();
            try
            {
                if (before.Count == 0) { log.Add("Microphone test skipped: none found"); return; }
                foreach (var id in before.Keys) Write(id, false);
                var state = Microphones.Set(true);
                if (state is not { Muted: true, Left: 0 } || Now().Values.Any(m => !m)) throw new Exception("Not every microphone was muted");
                state = Microphones.Set(false);
                if (state is not { Muted: false, Left: 0 } || Now().Values.Any(m => m)) throw new Exception("Not every microphone was opened");
                // One that the user had muted before stays muted.
                if (before.Count > 1)
                {
                    string own = before.Keys.First();
                    Write(own, true);
                    Microphones.Set(true);
                    Microphones.Set(false);
                    var after = Now();
                    Microphones.Set(true);
                    Write(before.Keys.Last(), false);
                    Microphones.Read();
                    if (Microphones.Holding) throw new Exception("Still holding after a microphone was opened in Windows");
                    Microphones.Set(true);
                    Microphones.Set(false);
                    if (!after[own] || after.Where(p => p.Key != own).Any(p => p.Value)) throw new Exception("A microphone muted by the user was opened");
                }
                log.Add($"Microphones muted, read back and restored: {before.Count}");
            }
            finally { foreach (var (id, muted) in before) try { Write(id, muted); } catch (Exception) { } }
        });
    }

    async void RunChecks()
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var log = new List<string>();
        int code = 0;
        try
        {
            if (Environment.GetCommandLineArgs().Contains("--test-local"))
            {
                await CheckLocal(log);
                File.WriteAllLines("local-check.log",log);
                Shutdown(0);
                return;
            }
            if (Environment.GetCommandLineArgs().Contains("--test-player"))
            {
                await CheckPlayer(log);
                File.WriteAllLines("player-check.log",log);
                Shutdown(0);
                return;
            }
            if (Environment.GetCommandLineArgs().Contains("--scan-bluetooth")) await ScanBluetooth(log);
            if (Environment.GetCommandLineArgs().Contains("--scan"))
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(18));
                try
                {
                    var points = await Networks.Scan(timeout.Token);
                    log.Add($"Nearby Wi-Fi count={points.Count}, connected={points.Count(n=>n.Connected)}, saved={points.Count(n=>n.Saved!=null)}");
                }
                catch (Exception ex) { log.Add($"Scan failed {ex.GetType().Name} · {ex.HResult:X8}"); }
            }
            try
            {
                var listener=global::Windows.UI.Notifications.Management.UserNotificationListener.Current;
                log.Add("Notification listener access="+listener.GetAccessStatus());
                if (Environment.GetCommandLineArgs().Contains("--probe-listener"))
                {
                    await listener.GetNotificationsAsync(global::Windows.UI.Notifications.NotificationKinds.Toast);
                    log.Add("Notification enumeration supported");
                }
            }
            catch (Exception failure) { log.Add("Notification listener error "+failure.HResult.ToString("X8")); }
            UsageChecks.Run(log);
            ReliabilityChecks.Run(log);
            if (Environment.GetCommandLineArgs().Contains("--usage"))
                foreach (var report in await Task.WhenAll(AiUsage.Tools.Select(t=>AiUsage.Read(t))))
                    log.Add($"{report.Tool}: {report.State} {report.Note} "+string.Join(" ",report.Groups.SelectMany(g=>g.Windows).Select(w=>$"{(w.Weekly?"week":"5h")}={w.Left}% reset={w.Reset:u}"))+$" details={report.Details.Length}");
            // The interaction checks look controls up by their Turkish names.
            Locale.Choice = "en";
            new Sidebar(true).CheckLayouts(log);
            Locale.Choice = "tr";
            var panel = new Sidebar(true);
            panel.CheckViews(log);
            await panel.CheckCalcInput(log);
            var sound = await Task.Run(() => Hardware.Sound());
            log.Add($"Audio endpoint available: {sound.Level >= 0}");
            var light = await Task.Run(() => Hardware.Brightness());
            log.Add($"Internal brightness available: {light >= 0}");
            if (Environment.GetCommandLineArgs().Contains("--same-brightness") && light>=0)
            {
                var sent = await Task.Run(()=>Hardware.Brightness(light));
                var failure = Hardware.DisplayError;
                await Task.Delay(250);
                var again = await Task.Run(()=>Hardware.Brightness());
                log.Add($"Brightness write of unchanged value verified: {sent == light && again == light} {failure} read={light} sent={sent} readback={again} {Hardware.DisplayError}");
            }
            var outputs=Hardware.Outputs();
            log.Add($"Audio outputs={outputs.Count}, microphone available={Microphones.Read().Muted!=null}");
            if (Environment.GetCommandLineArgs().Contains("--same-output") && outputs.FirstOrDefault(o=>o.Current).Id is string chosen)
                log.Add($"Audio output selection of the unchanged device verified: {Hardware.UseOutput(chosen,false)}");
            if (Environment.GetCommandLineArgs().Contains("--test-microphones")) await CheckMicrophones(log);
            var plans=Hardware.Plans();
            log.Add($"Power · Balanced={plans.Any(p=>p.Id==Hardware.Balanced)}, performance={plans.Any(p=>p.Id==Hardware.Performance)}, active performance={plans.Any(p=>p.Current && p.Id==Hardware.Performance)}");
            log.Add($"Mixer available: {Hardware.Mixer().Count>0}");
            log.Add($"Saved Wi-Fi profiles available: {Networks.Profiles().Count>0}");
            var state = new DeviceState();
            await state.RefreshConnections();
            log.Add($"Battery detected: {state.Battery.Percent >= 0}");
            log.Add($"Wireless status: {state.Wifi}, Bluetooth status: {state.Bluetooth}");
            await state.RefreshMedia();
            log.Add($"Media commands available: {state.CanPlay}");
            log.Add("Checks completed.");
        }
        catch (Exception ex)
        {
            code = 1;
            log.Add(ex.ToString());
        }
        File.WriteAllLines(Environment.GetCommandLineArgs().Contains("--test-local") ? "local-check.log" : Environment.GetCommandLineArgs().Contains("--test-player") ? "player-check.log" : "checks.log",log);
        Shutdown(code);
    }
}

internal sealed partial class Sidebar
{
    static void Require(bool ok,string name)
    {
        if (!ok) throw new InvalidOperationException(name);
    }

    // Every page on both sides must stay inside the panel, in every language.
    public void CheckLayouts(List<string> log)
    {
        SampleUsage();
        noteLoaded = canSave = true;
        foreach (var side in new[]{false,true})
        {
            right = side;
            foreach (var (state, step) in Enum.GetValues<Page>().SelectMany(p => Enumerable.Range(0, p == Page.Welcome ? WelcomeSteps : 1).Select(n => (p, n))))
            {
                welcomeStep = step;
                ShowPage(state,false);
                stage.Measure(new Size(W,H));
                stage.Arrange(new Rect(0,0,W,H));
                stage.UpdateLayout();
                var bmp = new RenderTargetBitmap((int)W,(int)H,96,96,PixelFormats.Pbgra32);
                bmp.Render(stage);
                byte[] pixel = new byte[4];
                bmp.CopyPixels(new Int32Rect(side ? (int)W-2 : 1,(int)H/2,1,1),pixel,4,0);
                Require(pixel[3] == 255, "Missing anchored edge on " + state);
                bmp.CopyPixels(new Int32Rect(1,1,1,1),pixel,4,0);
                Require(pixel[3] == 0,"Corner is not transparent");
                foreach (FrameworkElement child in panel.Children)
                {
                    Require(Canvas.GetLeft(child)>=0 && Canvas.GetLeft(child)+child.ActualWidth <= panel.Width+1,
                        "Horizontal bounds " + state);
                    Require(Canvas.GetTop(child)>=0 && Canvas.GetTop(child)+child.ActualHeight <= panel.Height+1,
                        "Vertical bounds " + state);
                }
                log.Add($"{(side ? "Right" : "Left")} {state} OK · {(Locale.Turkish ? "tr" : "en")}");
            }
        }
    }

    static IEnumerable<Button> AllButtons(DependencyObject root)
    {
        if (root is Button button) yield return button;
        if (root is Panel container)
            foreach (UIElement child in container.Children)
                foreach (var nested in AllButtons(child)) yield return nested;
        else if (root is ContentControl content && content.Content is DependencyObject inner)
            foreach (var nested in AllButtons(inner)) yield return nested;
    }

    Button FindButton(string text) => AllButtons(panel).Single(b => Equals(b.ToolTip, text));

    public void CheckViews(List<string> log)
    {
        CheckLayouts(log);
        void Hit(string text) => FindButton(text).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ShowPage(Page.Home);
        Hit("Daralt");
        Hit("Ses");
        Require(page == Page.Volume, "Rail to sound");
        Hit("Geri");
        Hit("Kenara gizle");
        Hit("Isoletta'yı göster");
        Hit("Paneli aç");
        Require(page == Page.Home, "Handle to home");
        Hit("Odak");
        Hit("15 dakika");
        Hit("Başlat");
        Require(deadline != null && focusMinutes == 15,"Focus start");
        Hit("Bitir");
        Require(deadline == null,"Focus stop");
        var fields=panel.Children.OfType<TextBox>().ToArray();
        fields[0].Text="75";fields[1].Text="12";
        Require(remaining?.Text=="01:15:12","Custom timer");
        Hit("Başlat");Hit("Duraklat");Hit("+5 dk");
        Require(paused?.TotalMinutes>80,"Timer extension");
        Hit("Sürdür");Hit("Bitir");Hit("25 dakika");
        Require(AppName(new(0,"msrdc",25,false,false))=="Uzak Masaüstü","Mixer description");
        Hit("Geri");
        Hit("Hızlı not");
        Hit("Geri");
        Hit("Panel ayarları");
        Require(page == Page.Settings, "Settings");
        Require(FocusStamp(TimeSpan.FromSeconds(3599.4)) == "01:00:00", "Timer stamp at 59:59.4");
        Require(FocusStamp(TimeSpan.FromSeconds(3599.0)) == "59:59", "Timer stamp under hour");
        Require(FocusStamp(TimeSpan.FromSeconds(3600.0)) == "01:00:00", "Timer stamp exact hour");

        var prefPanel = new Sidebar(true);
        bool savedReduce = Fx.Reduce;
        string savedChoice = Locale.Choice;
        try
        {
            prefPanel.ParsePreferences("copyright not-manual no-hover-extra my-show-text over-games-2 usage-alerts-off no-hotkeys-x reduce-motion-2 lang=en timer=900");
            Require(!prefPanel.right && prefPanel.autoHide && prefPanel.hoverEnabled && !Fx.Reduce &&
                prefPanel.islandEnabled && prefPanel.notifications && !prefPanel.showText &&
                prefPanel.hideInFullscreen && !prefPanel.usageAlerts && prefPanel.hotkeysEnabled &&
                Locale.Choice == "en" && prefPanel.focusMinutes == 15 && prefPanel.focusSeconds == 0, "Preference token isolation");
            prefPanel.ParsePreferences("right manual no-hover reduce-motion no-island no-alerts show-text over-games usage-alerts no-hotkeys lang=tr timer=3665");
            Require(prefPanel.right && !prefPanel.autoHide && !prefPanel.hoverEnabled && Fx.Reduce &&
                !prefPanel.islandEnabled && !prefPanel.notifications && prefPanel.showText &&
                !prefPanel.hideInFullscreen && prefPanel.usageAlerts && !prefPanel.hotkeysEnabled &&
                Locale.Choice == "tr" && prefPanel.focusMinutes == 61 && prefPanel.focusSeconds == 5, "Preference token flags");
        }
        finally
        {
            Fx.Reduce = savedReduce;
            Locale.Choice = savedChoice;
        }

        var langIsland = new IslandWindow(this);
        island = langIsland;
        try
        {
            ShowPage(Page.Settings, false);
            Hit("English");
            Require(Locale.Choice == "en" && !Locale.Turkish, "Switch to English");
            Require(panel.Children.OfType<TextBlock>().Any(t => t.Text == "Panel settings") &&
                AllButtons(panel).Any(b => Equals(b.ToolTip, "Hide to edge")) &&
                langIsland.Title == "Isoletta · Island", "English rebuild");
            Hit("Türkçe");
            Require(Locale.Choice == "tr" && Locale.Turkish, "Switch to Turkish");
            Require(panel.Children.OfType<TextBlock>().Any(t => t.Text == "Panel ayarları") &&
                AllButtons(panel).Any(b => Equals(b.ToolTip, "Kenara gizle")) &&
                langIsland.Title == "Isoletta · Ada", "Turkish rebuild");
        }
        finally
        {
            island = null;
            langIsland.Close();
            Locale.Choice = "tr";
        }
        ShowPage(Page.Welcome, false);
        Hit("İleri"); Hit("İleri"); Hit("Başla");
        Require(page == Page.Home && welcomeStep == 0, "First start steps");
        ShowPage(Page.Welcome, false);
        Hit("Atla");
        Require(page == Page.Home, "First start skip");
        ShowPage(Page.Settings, false);
        log.Add("Navigation, focus, preference tokens, first start and language switch checks OK");
        Require(Updates.Parse("v1.10.0") > Updates.Parse("v1.9.4") && Updates.Parse("v1.1.0") == new Version(1,1,0), "Version order");
        foreach (var bad in new[]{ null, "", "latest", "v1" })
        {
            bool refused = false;
            try { Updates.Parse(bad); } catch (FormatException) { refused = true; }
            Require(refused, "Version format");
        }
        Require(Enumerable.Range(0,5).All(i => Faults.CanContinue(i)) && !Faults.CanContinue(5) && Faults.CanContinue(20_000), "Fault limit");
        const string wlan = "<WLANProfile xmlns='http://www.microsoft.com/networking/WLAN/profile/v1'><name>Ofis</name><SSIDConfig><SSID><hex>4F</hex><name>Ofis-5G</name></SSID></SSIDConfig><MSM><security><authEncryption><authentication>{0}</authentication><encryption>{1}</encryption></authEncryption></security></MSM></WLANProfile>";
        var secured = Networks.ParseProfile(Guid.Empty,"Ofis",string.Format(wlan,"WPA2PSK","AES"));
        Require(secured.Ssid == "Ofis-5G" && !secured.Open && Networks.ParseProfile(Guid.Empty,"Ofis",string.Format(wlan,"open","none")).Open &&
            Networks.ParseProfile(Guid.Empty,"Ofis","<broken").Ssid == "Ofis" &&
            Networks.ParseProfile(Guid.Empty,"Ofis",string.Format(wlan,"open","none").Replace("<name>Ofis-5G</name>","")).Ssid == "O", "Wi-Fi profile network");
        log.Add("Update version and fault limit checks OK");
        var wheel = new WheelSteps();
        Require(wheel.Read(120,10)==4 && wheel.Read(240,75)==8,"Mouse detents");
        Require(wheel.Read(-120,80,true)==-1,"Fine step");
        Require(Enumerable.Range(0,12).Sum(i=>wheel.Read(10,300+i*5))==4,"Precision sum");
        Require(wheel.Read(100,450)==0 && wheel.Read(-20,455)==0,"Reverse direction");
        int burst=Enumerable.Range(0,70).Sum(i=>wheel.Read(120,1000+i));
        Require(burst==16,"Touchpad velocity limit");
        Require(wheel.Read(1,2000)==0,"Fractional reset");
        Require(DeviceState.Rank(true,false,false,false)>DeviceState.Rank(false,true,true,false),"Playing first");
        Require(DeviceState.Rank(false,false,true,true)>DeviceState.Rank(true,true,false,false),"Manual priority");
        Require(DeviceState.Rank(false,false,true,false,true)>DeviceState.Rank(false,true,true,false),"Retain paused player");
        Require(DeviceState.Rank(true,false,false,false)>DeviceState.Rank(false,true,true,false,true),"New playback wins");
        log.Add("Media · last paused player, active playback and pinned source priority OK");
        Require(wifiDot==null,"Stale home UI");
        ShowPage(Page.Home);
        Require(wifiDot!.ContextMenu!=null && light!.ContextMenu!=null && play!.ContextMenu!=null,"Context menus");
        Require(FluentIcons.PathData("\uE701").Length>0,"Wi-Fi vector");
        var tip = new ToolTip { Content="Wi-Fi", Visibility=Visibility.Visible };
        tip.ApplyTemplate();
        tip.Measure(new Size(300,100));
        tip.Arrange(new Rect(tip.DesiredSize));
        tip.UpdateLayout();
        var card = (Border)VisualTreeHelper.GetChild(tip,0);
        Require(card.Child is TextBlock { Text:"Wi-Fi" } && ((SolidColorBrush)card.Background).Color.R < 60,"Dark tooltip");
        log.Add("Input, tooltip, menu and player selection checks OK");
        void RightClick(Button target)
        {
            var release=new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,
                System.Windows.Input.MouseButton.Right) { RoutedEvent=UIElement.PreviewMouseRightButtonUpEvent };
            target.RaiseEvent(release);
            Require(release.Handled,"Radio context action");
        }
        RightClick(wifiDot);
        Require(page==Page.WifiList && items!.Children.Count>=4,"Wi-Fi list");
        WifiDetail(new("Test","WPA2",4,false,false,null,null,null));
        Require(input!=null && input.MaxLength==64,"Password field");
        var field=input!;
        field.Password="sample-only";
        LeaveDiscovery();
        Require(field.Password.Length==0 && page==Page.WifiList,"Password cleared");
        WifiDetail(new("Test","WPA2",4,true,false,null,null,null));
        Require(input==null && content.Children.OfType<Button>().Any(x=>Equals(x.ToolTip,"Bağlantıyı kes")),"Disconnect");
        LeaveDiscovery();
        LeaveDiscovery();
        Require(page==Page.Home,"Wi-Fi back");
        RightClick(btDot!);
        Require(page==Page.BluetoothList && items!.Children.Count>=4,"Bluetooth list");
        DeviceDetail(new("Cihaz",false,false,true,null));
        Require(content.Children.OfType<Button>().Any(x=>Equals(x.ToolTip,"Eşleştir")),"Pairing");
        var answer=AskToPair("Cihaz",global::Windows.Devices.Enumeration.DevicePairingKinds.ProvidePin,"",discovery!.Token);
        Require(input!=null && input.MaxLength==16,"PIN entry");
        LeaveDiscovery();
        Require(pendingAnswer==null,"PIN request cancelled");
        ShowPage(Page.Rail);
        RightClick(panel.Children.OfType<Button>().Single(b=>Equals(b.ToolTip,"Bluetooth")));
        Require(page==Page.BluetoothList,"Rail Bluetooth");
        LeaveDiscovery();
        Require(page==Page.Rail,"Rail back");
        log.Add("Discovery, context clicks, password and PIN checks OK");
        var testIsland=new IslandWindow(this);
        testIsland.Verify(log);
        testIsland.Close();
        CheckCalculator(log);
        CheckMotion(log);
    }
}
