using System.IO;
using System.Net.NetworkInformation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Devices.Radios;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Isoletta;

internal enum Link { None, Off, On, Connected }

internal sealed class DeviceState
{
    public string Wifi = Tr("Aranıyor","Checking"), Bluetooth = Tr("Aranıyor","Checking");
    public Link WifiLink { get; set; }
    public Link BluetoothLink { get; set; }
    public bool Wireless, WifiOn, PairedRadio;
    public (int Percent, bool Connected, bool Saving) Battery = (-1,true,false);
    public int Sound = -1, Brightness = -1;
    public bool? MicrophoneMuted; // null: no microphone
    public bool Silent, Playing, CanPlay, CanNext, CanPrevious, HasMedia;
    public string Title = Tr("Medya","Media"), Artist = "";
    public ImageSource? Art;
    public bool RadioBusy { get; private set; }

    public Action? LinksChanged;
    IReadOnlyList<Radio>? radioList;
    long radiosListed;
    void RadioMoved(Radio sender, object args) => LinksChanged?.Invoke();

    // The list only changes with the hardware. Between two lists each radio reports its own switch.
    async Task<IReadOnlyList<Radio>> Radios(bool fresh)
    {
        long now = Environment.TickCount64;
        if (radioList != null && !fresh && now - radiosListed < 60_000) return radioList;
        var list = await Radio.GetRadiosAsync();
        DropRadios();
        if (LinksChanged != null) foreach (var item in list) item.StateChanged += RadioMoved;
        radiosListed = now;
        return radioList = list;
    }

    void DropRadios()
    {
        foreach (var old in radioList ?? []) try { old.StateChanged -= RadioMoved; } catch (Exception) { }
        radioList = null;
    }

    public async Task RefreshConnections(bool fresh = true)
    {
        Battery = Hardware.Battery();
        try
        {
            var radios = await Radios(fresh);
            // A computer can have two adapters. The button stands for all of them.
            var bluetooth = radios.Where(r => r.Kind == RadioKind.Bluetooth).MaxBy(r => r.State == RadioState.On);
            var wifi = radios.Where(r => r.Kind == RadioKind.WiFi).MaxBy(r => r.State == RadioState.On);
            PairedRadio = bluetooth?.State == RadioState.On;
            BluetoothLink = bluetooth == null ? Link.None : PairedRadio ? Link.On : Link.Off;
            Bluetooth = bluetooth == null ? Tr("Bulunamadı","Not found") : PairedRadio ? Tr("Açık","On") : Tr("Kapalı","Off");
            Wireless = await Task.Run(() => NetworkInterface.GetAllNetworkInterfaces()
                .Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && n.OperationalStatus == OperationalStatus.Up));
            WifiOn = wifi?.State == RadioState.On || Wireless;
            WifiLink = Wireless ? Link.Connected : wifi == null ? Link.None : WifiOn ? Link.On : Link.Off;
            Wifi = Wireless ? Tr("Bağlı","Connected") : wifi == null ? Tr("Bulunamadı","Not found") : WifiOn ? Tr("Açık","On") : Tr("Kapalı","Off");
        }
        catch (Exception)
        {
            DropRadios();
            WifiLink = BluetoothLink = Link.None;
            Wifi = Bluetooth = Tr("Erişilemiyor","Unavailable");
        }
    }

    // Any adapter that is on makes the button say "turn off", so the press turns off every one that is on.
    internal static (RadioState Target, int[] Change) Plan(RadioState[] states)
    {
        bool off = states.Contains(RadioState.On);
        return (off ? RadioState.Off : RadioState.On,
            [.. Enumerable.Range(0, states.Length).Where(i => states[i] == RadioState.On == off && states[i] != RadioState.Disabled)]);
    }

    public async Task<string?> ToggleRadio(bool wifi)
    {
        if (RadioBusy) return Tr("İşlem sürüyor","Action in progress");
        RadioBusy = true;
        try
        {
            var access = await Radio.RequestAccessAsync();
            if (access != RadioAccessStatus.Allowed) return Tr("Windows erişime izin vermedi","Windows denied access");
            var radios = await Radio.GetRadiosAsync();
            var kind = radios.Where(x=>x.Kind == (wifi ? RadioKind.WiFi : RadioKind.Bluetooth)).ToArray();
            if (kind.Length == 0) return Tr("Bağdaştırıcı bulunamadı","Adapter not found");
            var (target, change) = Plan([.. kind.Select(x=>x.State)]);
            if (change.Length == 0) return Tr("Donanım devre dışı","Hardware disabled");
            foreach (int n in change)
                if (await kind[n].SetStateAsync(target) != RadioAccessStatus.Allowed) return Tr("Değişiklik reddedildi","Change was denied");
            for (int i=0;i<24;i++)
            {
                if (change.All(n => kind[n].State == target)) return null;
                await Task.Delay(125);
            }
            return Tr("Cihaz yanıt vermedi","Device did not respond");
        }
        catch (Exception) { return Tr("Bağdaştırıcıya erişilemedi","Could not access adapter"); }
        finally { RadioBusy = false; }
    }

    GlobalSystemMediaTransportControlsSessionManager? manager;
    Session? session;
    string? artKey;
    long recheckArt;
    int artAttempt,artRevision,observedRevision;
    string? lastPlayingKey;
    int selectionVersion;
    public string? Pinned { get; private set; }
    public string? MediaError { get; private set; }
    public string SourceName = "";
    public double Duration, Position;
    public bool Seekable, Ended;
    public string TrackKey=>HasMedia ? SourceName+"\n"+Title+"\n"+Artist : "";
    long sampledAt;
    double speed;
    // Interpolate only between recent Windows samples. Do not run ahead on a stalled session.
    public double Elapsed=>Math.Clamp(Position+(Playing && sampledAt!=0 ?
        Math.Clamp(Environment.TickCount64-sampledAt,0,1500)*speed/1000 : 0),0,Duration);
    (string Track,double Position,long Sent,DateTimeOffset Before,bool Running)? seekRequest;
    int seekVersion;
    DateTimeOffset? lastSample,obsoleteSample;
    long obsoleteUntil;
    long? lastMixerScan;
    public Action? MediaChanged;
    void OnMetadata(Session sender,MediaPropertiesChangedEventArgs args)
    {
        // Sites frequently attach the actual thumbnail after publishing the title.
        Interlocked.Increment(ref artRevision);
        MediaChanged?.Invoke();
    }
    void OnPlayback(Session sender,PlaybackInfoChangedEventArgs args)=>MediaChanged?.Invoke();
    void Follow(Session? target)
    {
        if(ReferenceEquals(session,target))return;
        if(MediaChanged!=null && session!=null)
        {
            try{session.MediaPropertiesChanged-=OnMetadata;session.PlaybackInfoChanged-=OnPlayback;}
            catch(Exception){ /* Session was already closed. */ }
        }
        session=target;
        if(MediaChanged!=null && target!=null)
        {
            try{target.MediaPropertiesChanged+=OnMetadata;target.PlaybackInfoChanged+=OnPlayback;}
            catch(Exception){ /* The regular sample is also available without events. */ }
        }
    }
    void OnSessions(GlobalSystemMediaTransportControlsSessionManager sender,SessionsChangedEventArgs args)=>MediaChanged?.Invoke();
    void OnCurrent(GlobalSystemMediaTransportControlsSessionManager sender,CurrentSessionChangedEventArgs args)=>MediaChanged?.Invoke();
    // A cover, a seek or a new track is still settling, so the next sample cannot wait.
    public bool MediaPending=>recheckArt>0 || seekRequest!=null || obsoleteSample!=null || sessionGap!=null;
    void DropManager()
    {
        try { if (manager != null) { manager.SessionsChanged -= OnSessions; manager.CurrentSessionChanged -= OnCurrent; } }
        catch (Exception) { }
        manager = null;
    }
    public void StopTracking(){Follow(null);MediaChanged=null;DropManager();DropRadios();}

    internal static bool KeepSeek(bool sameTrack,bool sameState,double gap,bool playing,
        DateTimeOffset last,DateTimeOffset before)
        =>sameTrack && (gap<.75 || sameState && last<=before && (!playing || gap<8));

    public async Task<bool> Seek(double fraction)
    {
        var target=session;
        if (target==null || !Seekable || !double.IsFinite(fraction)) return false;
        string key=TrackKey;
        int version=++seekVersion;
        try
        {
            var timeline=target.GetTimelineProperties();
            var ticks=timeline.StartTime.Ticks+(long)((timeline.EndTime-timeline.StartTime).Ticks*Math.Clamp(fraction,0,1));
            long sent=Environment.TickCount64;
            if(!await target.TryChangePlaybackPositionAsync(ticks))return false;
            if(version==seekVersion && TrackKey==key)
            {
                Position=Math.Clamp(TimeSpan.FromTicks(ticks-timeline.StartTime.Ticks).TotalSeconds,0,Duration);
                sampledAt=sent;
                seekRequest=(key,Position,sent,timeline.LastUpdatedTime,Playing);
            }
            return true;
        }
        catch (Exception) { return false; }
    }
    public List<(string Key,string Label)> Sources { get; private set; } = [];
    public uint? BrowserAudio { get; private set; }
    public bool BrowserMuted { get; private set; }
    int pinnedFamily;
    public void Select(string? key) { Pinned = key; pinnedFamily = 0; lastMixerScan = null; selectionVersion++; }
    public static int Rank(bool playing,bool current,bool paused,bool pinned,bool lastPlayed=false)
        // Windows can pick an older paused video after pausing the music.
        // Keep the last player while it still exists, unless another source is playing.
        => (pinned ? 100 : 0) + (playing ? 10 : paused ? (lastPlayed?7:4) : 0) + (current ? 2 : 0);

    static string Source(string id)
    {
        string value = id.ToLowerInvariant();
        foreach (var (pattern,label) in new[]{("chrome","Chrome"),("edge","Edge"),("firefox","Firefox"),
            ("brave","Brave"),("opera","Opera"),("vivaldi","Vivaldi"),("spotify","Spotify"),
            ("zunemusic",Tr("Medya Oynatıcı","Media Player")),("vlc","VLC"),("music",Tr("Müzik","Music"))})
            if (value.Contains(pattern)) return label;
        return id.Split('!')[0].Split('_')[0].Split('.').LastOrDefault() ?? Tr("Medya","Media");
    }

    long? sessionGap;
    // Chrome can briefly unregister its SMTC session between two playlist items.
    // Retain the visible track, but never send its commands to a replacement session.
    internal bool WaitingForPlayer()
    {
        if(MediaChanged==null || !HasMedia || BrowserAudio!=null)return false;
        long now=Environment.TickCount64;
        if(now-(sessionGap??=now)>=1350)return false;
        Follow(null);
        MediaChanged.Invoke();
        return true;
    }

    public async Task RefreshMedia()
    {
        int revision = selectionVersion;
        var candidates = new List<(Session Session,string Key,string App,int Score)>();
        MediaError = null;
        try
        {
            if (manager == null)
            {
                manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2));
                if (MediaChanged != null) { manager.SessionsChanged += OnSessions; manager.CurrentSessionChanged += OnCurrent; }
            }
            var current = manager.GetCurrentSession();
            var sessions = manager.GetSessions().ToList();
            if (sessions.Count == 0 && current != null) sessions.Add(current);
            var counts = new Dictionary<string,int>();
            foreach (var s in sessions)
            {
                try
                {
                    string id = s.SourceAppUserModelId;
                    int index = counts.GetValueOrDefault(id)+1;
                    counts[id] = index;
                    string key = id+"#"+index;
                    var status = s.GetPlaybackInfo().PlaybackStatus;
                    if (status == Status.Closed) continue;
                    candidates.Add((s,key,Source(id)+(index>1 ? $" · {index}" : ""),
                        Rank(status==Status.Playing,s.Equals(current),status==Status.Paused,Pinned==key,lastPlayingKey==key)));
                }
                catch (Exception) { /* Another tab may have closed. */ }
            }
        }
        catch (Exception) { DropManager(); MediaError = Tr("Windows medya erişimi yok","No Windows media access"); }

        if (revision != selectionVersion) return;
        if(!candidates.Any(c=>c.App==SourceName || c.Score>=10) && WaitingForPlayer())return;
        if(!candidates.Any(c=>c.Key==lastPlayingKey))lastPlayingKey=null;
        // The numbers shift when a player closes, so a pin on a shifted number is no longer the user's choice.
        if (Pinned != null && MediaError == null)
        {
            string family = Pinned[..Pinned.LastIndexOf('#')];
            int alive = candidates.Count(c => c.Key[..c.Key.LastIndexOf('#')] == family);
            if (pinnedFamily > alive) Pinned = null;
            pinnedFamily = alive;
        }
        Sources = candidates.Select(c=>(c.Key,c.App)).ToList();
        if (Pinned != null && Sources.All(c=>c.Key != Pinned)) Pinned = null;
        var best = candidates.OrderByDescending(c=>c.Score).FirstOrDefault();
        if (best.Score < 10)
        {
            long now = Environment.TickCount64;
            if (BrowserAudio != null || lastMixerScan is not long last || now - last >= 5000)
            {
                lastMixerScan = now;
                // An unregistered browser stream can be muted without sending global keys
                // to a different, paused player. Never infer song metadata from window titles.
                var streams = await Task.Run(()=>Hardware.Mixer());
                var browser = streams.FirstOrDefault(x=>x.Active &&
                    x.Name.ToLowerInvariant() is "chrome" or "msedge" or "firefox" or "brave" or "opera" or "vivaldi");
                if (revision != selectionVersion) return;
                if (browser != null && !candidates.Any(c=>c.App == Source(browser.Name)))
                {
                    ClearMedia();
                    HasMedia = true;
                    BrowserAudio = browser.Pid;
                    BrowserMuted = browser.Mute;
                    Title = SourceName = Source(browser.Name);
                    Artist = BrowserMuted ? Tr("Sessiz","Muted") : Tr("Tarayıcı sesi","Browser audio");
                    CanPlay = true;
                    return;
                }
            }
        }

        foreach (var candidate in candidates.OrderByDescending(c=>c.Score))
        {
            try
            {
                var s = candidate.Session;
                var playback = s.GetPlaybackInfo();
                var controls = playback.Controls;
                bool playing = playback.PlaybackStatus == Status.Playing;
                string title = candidate.App, artist = playing ? Tr("Şimdi çalıyor","Now playing") : Tr("Duraklatıldı","Paused");
                ImageSource? image = null;
                try
                {
                    int revisionAtRead=Volatile.Read(ref artRevision);
                    var info = await s.TryGetMediaPropertiesAsync().AsTask().WaitAsync(TimeSpan.FromMilliseconds(1250));
                    if (!string.IsNullOrWhiteSpace(info.Title)) title = info.Title;
                    if (!string.IsNullOrWhiteSpace(info.Artist)) artist = info.Artist;
                    else if (title != candidate.App) artist = candidate.App;
                    string key = candidate.Key + "|" + title + "|" + artist;
                    if (artKey == key) image = Art;
                    // Chromium may publish the browser icon first and the cover a moment later.
                    bool due=recheckArt>0 && Environment.TickCount64>=recheckArt;
                    bool retry=key==artKey && (due || observedRevision!=revisionAtRead);
                    if ((image==null || retry) && info.Thumbnail != null)
                    {
                        using var thumb = await info.Thumbnail.OpenReadAsync().AsTask().WaitAsync(TimeSpan.FromMilliseconds(800));
                        var bitmap = await Task.Run(()=>{
                            using var stream = thumb.AsStreamForRead();
                            using var copy = new MemoryStream();
                            stream.CopyTo(copy);
                            copy.Position = 0;
                            var decoded = new BitmapImage();
                            decoded.BeginInit();
                            decoded.CacheOption = BitmapCacheOption.OnLoad;
                            decoded.DecodePixelWidth = 144;
                            decoded.StreamSource = copy;
                            decoded.EndInit();
                            decoded.Freeze();
                            return decoded;
                        });
                        if(image is not BitmapSource prior || !SameCover(prior,bitmap))image=bitmap;
                    }
                    if (revision==selectionVersion)
                    {
                        observedRevision=revisionAtRead;
                        if(key!=artKey){artAttempt=0;recheckArt=Environment.TickCount64+500;}
                        else if(due)recheckArt=++artAttempt switch
                        {
                            1=>Environment.TickCount64+1600,
                            2=>Environment.TickCount64+4000,
                            _=>0
                        };
                        artKey=key;
                    }
                }
                catch (Exception) { /* Metadata is optional. Controls still work. */ }
                if (revision != selectionVersion) return;
                if(candidate.App==SourceName && title==candidate.App && Title!=title && WaitingForPlayer())return;
                sessionGap=null;
                CanNext = controls.IsNextEnabled;
                CanPrevious = controls.IsPreviousEnabled;
                CanPlay = controls.IsPlayPauseToggleEnabled || (playing ? controls.IsPauseEnabled : controls.IsPlayEnabled);
                Duration=Position=speed=0;
                sampledAt=Environment.TickCount64;
                Seekable=false;
                Ended=playback.PlaybackStatus==Status.Stopped;
                try
                {
                    var tl=s.GetTimelineProperties();
                    Duration=Math.Max(0,(tl.EndTime-tl.StartTime).TotalSeconds);
                    Position=Math.Max(0,(tl.Position-tl.StartTime).TotalSeconds);
                    speed=playback.PlaybackRate is double rate && double.IsFinite(rate)?rate:1;
                    if (playing && tl.LastUpdatedTime> DateTimeOffset.MinValue)
                    {
                        var age=(DateTimeOffset.Now-tl.LastUpdatedTime).TotalSeconds;
                        if (age is >=0 and < 43200) Position+=age*speed;
                    }
                    var incoming=candidate.App+"\n"+title+"\n"+artist;
                    if(HasMedia && incoming!=TrackKey)
                    {
                        seekRequest=null;
                        if(SourceName==candidate.App && lastSample is DateTimeOffset prev && prev>DateTimeOffset.MinValue)
                        {
                            obsoleteSample=prev;
                            obsoleteUntil=sampledAt+2000;
                        }
                        else
                        {
                            obsoleteSample=null;
                            obsoleteUntil=0;
                        }
                    }
                    lastSample=tl.LastUpdatedTime;
                    if(obsoleteSample!=null && (obsoleteSample!=lastSample || sampledAt>=obsoleteUntil))
                    {
                        obsoleteSample=null;
                        obsoleteUntil=0;
                    }
                    // Some players acknowledge a seek before Windows publishes its new position.
                    if(seekRequest is {} requested)
                    {
                        var gap=(sampledAt-requested.Sent)/1000d;
                        double goal=requested.Position+(playing?gap*speed:0);
                        if(KeepSeek(requested.Track==incoming,requested.Running==playing,gap,playing,
                            tl.LastUpdatedTime,requested.Before))Position=goal;
                        else seekRequest=null;
                    }
                    // Media Player sometimes sends the next title with the old song's timeline.
                    if(obsoleteSample!=null)Duration=Position=0;
                    Position=Math.Clamp(Position,0,Duration);
                    Seekable=Duration>0 && controls.IsPlaybackPositionEnabled;
                    Ended |= !playing && Duration>0 && Position>=Duration-1;
                }
                catch(Exception) { }
                Follow(s);
                if(playing)lastPlayingKey=candidate.Key;
                BrowserAudio = null;
                HasMedia = true;
                SourceName = candidate.App;
                Playing = playing;
                Title = title;
                Artist = artist;
                Art = image;
                return;
            }
            catch (Exception) { /* Move on to the next player. */ }
        }
        if(!WaitingForPlayer())ClearMedia();
    }

    static bool SameCover(BitmapSource a,BitmapSource b)
    {
        if(a.PixelWidth!=b.PixelWidth || a.PixelHeight!=b.PixelHeight || a.Format!=b.Format || a.PixelHeight>1024)return false;
        int row=(a.PixelWidth*a.Format.BitsPerPixel+7)/8;
        byte[] first=new byte[row*a.PixelHeight],second=new byte[first.Length];
        a.CopyPixels(first,row,0);b.CopyPixels(second,row,0);
        return first.AsSpan().SequenceEqual(second);
    }

    void ClearMedia()
    {
        Follow(null);
        sessionGap=null;lastPlayingKey=null;
        lastSample=obsoleteSample=null;obsoleteUntil=0;
        BrowserAudio = null;
        HasMedia = CanNext = CanPrevious = CanPlay = Playing = false;
        SourceName = Artist = "";
        Duration=Position=0;
        Seekable=Ended=false;
        Title = Tr("Medya","Media");
        artKey = null;
        seekRequest=null;
        Art = null;
    }

    public async Task<bool> Transport(int direction)
    {
        var target = session;
        if (BrowserAudio is uint pid && direction == 0)
        {
            bool before = BrowserMuted;
            return await Task.Run(()=>Hardware.Mixer(pid,mute:!before).Any(a=>a.Pid==pid && a.Mute != before));
        }
        if (target == null) return false;
        try
        {
            var info = target.GetPlaybackInfo();
            if (direction < 0) return await target.TrySkipPreviousAsync();
            if (direction > 0) return await target.TrySkipNextAsync();
            if (info.Controls.IsPlayPauseToggleEnabled) return await target.TryTogglePlayPauseAsync();
            return info.PlaybackStatus == Status.Playing ? await target.TryPauseAsync() : await target.TryPlayAsync();
        }
        catch (Exception) { return false; }
    }
}
