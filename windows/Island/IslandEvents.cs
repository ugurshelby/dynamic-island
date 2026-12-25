using System.Runtime.InteropServices;
using System.Management;
using Windows.Devices.Enumeration;
using Windows.Foundation;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
using Microsoft.Win32;
using static Isoletta.Kit;

namespace Isoletta;
internal sealed partial class Sidebar
{
    sealed partial class IslandWindow
    {
        internal enum NoticeAccess { Allowed, Needed, Denied, Unsupported }
        int? oldSound, oldLight;
        bool oldMute,playing,hadMedia;
        bool? plugged,saving,flight,lastBt,lastWifi,lastMicrophone;
        int? lastPower;
        string track="",network="";
        int silentCount,alertIndex;
        readonly List<Notice> history=[];
        bool previousFocus;
        // When focus was on. A notification that arrived in fullscreen is read later and belongs to its own time.
        DateTimeOffset focusFrom;
        readonly List<(DateTimeOffset From,DateTimeOffset To)> focusTimes=[];
        readonly List<(DeviceWatcher Watcher, TypedEventHandler<DeviceWatcher,DeviceInformation> Added,
            TypedEventHandler<DeviceWatcher,DeviceInformationUpdate> Removed,
            TypedEventHandler<DeviceWatcher,DeviceInformationUpdate> Updated)> watches=[];
        ManagementEventWatcher? monitor;
        int watchRound;
        internal bool BrightnessWatched=>monitor!=null;
        bool listening;
        DateTimeOffset listenAfter=DateTimeOffset.Now;
        bool noticesBusy, networkBusy, networkMoved;
        long noticesAt;
        internal void NetworkMoved()=>networkMoved=true;
        int pulses;
        readonly HashSet<uint> seen=[];
        long startup=Environment.TickCount64;

        public void Observe()
        {
            if(disposed)return;
            if(D.Sound>=0)
            {
                if(oldSound!=null && (oldSound!=D.Sound || oldMute!=D.Silent))
                    Notify(new("sound",D.Silent?Tr("Sessiz","Muted"):Tr("Ses","Volume"),"",D.Silent?"\uE74F":Speaker,
                        D.Silent?Coral:Mint,Page.Volume,D.Silent?0:D.Sound,3),1550);
                oldSound=D.Sound;oldMute=D.Silent;
            }
            if(D.Brightness>=0)
            {
                if(oldLight!=null && oldLight!=D.Brightness)
                    Notify(new("light",Tr("Parlaklık","Brightness"),"",Sun,Amber,Page.Light,D.Brightness,3),1550);
                oldLight=D.Brightness;
            }
            if(D.MicrophoneMuted is bool muted)
            {
                if(lastMicrophone!=null && lastMicrophone!=muted)
                    Notify(new("mic",Tr("Mikrofon","Microphone"),muted?Tr("Kapalı","Off"):Tr("Açık","On"),muted?"micoff":"mic",muted?Coral:Mint,Page.Home,Priority:3),2000);
                lastMicrophone=muted;
            }
            var power=D.Battery;
            if(power.Percent>=0)
            {
                if(plugged.HasValue && power.Connected!=plugged)
                    Notify(new("battery",power.Connected?Tr("Güç bağlandı","Power connected"):Tr("Pil kullanılıyor","On battery"),
                        Tr($"Şarj {Percent(power.Percent)}",$"Charge {Percent(power.Percent)}"),power.Connected?"charging":"battery",Mint,Page.Power,Priority:2));
                if(!power.Connected && lastPower!=null && new[]{20,10,5}.Any(level=>lastPower>level && power.Percent<=level))
                    Notify(new("battery",Tr("Pil azalıyor","Low battery"),Tr($"{Percent(power.Percent)} kaldı",$"{Percent(power.Percent)} left"),"low",Coral,Page.Power,Priority:4),6000);
                if (saving.HasValue && power.Saving!=saving && !power.Connected)
                    Notify(new("battery",Tr("Enerji tasarrufu","Battery saver"),power.Saving?Tr("Açık","On"):Tr("Kapalı","Off"),"battery",Amber,Page.Power));
                plugged=power.Connected;saving=power.Saving;lastPower=power.Percent;
            }
            if (D.BluetoothLink != Link.None)
            {
                if(lastBt!=null && lastBt!=D.PairedRadio)
                    Notify(new("bt","Bluetooth",D.Bluetooth,Bt,Azure,Page.BluetoothList));
                lastBt=D.PairedRadio;
            }
            if (D.WifiLink != Link.None)
            {
                if(lastWifi!=null && lastWifi!=D.WifiOn)
                    Notify(new("wifi","Wi-Fi",D.WifiOn?Tr("Açık","On"):Tr("Kapalı","Off"),D.WifiOn?Wifi:"offline",Azure,Page.WifiList));
                lastWifi=D.WifiOn;
            }
            string current=D.Title+"\n"+D.Artist;
            if(D.HasMedia && (track!=current || playing!=D.Playing || !hadMedia))
            {
                if (D.Playing || playing)
                    Notify(new("media",D.Ended?Tr("Oynatma bitti","Playback finished"):D.Title,
                        D.Playing?D.Artist:D.Ended?D.Title:Tr("Duraklatıldı","Paused"),"\uE8D6","#FFC5D7",Page.Home),2700);
            }
            else if (!D.HasMedia && hadMedia && playing)
                Notify(new("media",Tr("Oynatma sona erdi","Playback ended"),track.Split('\n')[0],"\uE8D6","#FFC5D7",Page.Home));
            track=current;playing=D.Playing;hadMedia=D.HasMedia;
            if(host.Focusing!=previousFocus)
            {
                if(host.Focusing)focusFrom=DateTimeOffset.Now;
                else
                {
                    focusTimes.Add((focusFrom,DateTimeOffset.Now));
                    if(focusTimes.Count>8)focusTimes.RemoveAt(0);
                }
            }
            if(!host.Focusing && silentCount>0 && !hidden)
            {
                var total=silentCount;
                silentCount=0;
                Notify(new("summary",Tr("Odak özeti","Focus summary"),Tr($"{total} bildirim sessizce alındı",$"{total} notifications held quietly"),"bell",Amber,Page.Focus,Priority:2),4400);
            }
            previousFocus=host.Focusing;
            Draw();
        }

        public void Pulse(bool? fullScreen = null)
        {
            if(disposed)return;
            bool shouldHide = host.hideInFullscreen && (fullScreen ?? FullScreen());
            if(shouldHide!=hidden)
            {
                hidden=shouldHide;
                if (hidden) { Minimize(); Hide(); progressClock.Stop(); }
                else
                {
                    Show();
                    if (pending != null && Environment.TickCount64 < pendingUntil) Expire();
                    else Draw();
                }
            }
            if (hidden) return;
            if(++pulses%2==1)
            {
                long now=Environment.TickCount64;
                if(now>=noticesAt)_=ReadNotices();
                if((networkMoved || pulses%60==1) && !networkBusy){networkMoved=false;_=NetworkStatus();}
                var current=FlightMode();
                if(current!=null && flight!=null && current!=flight)
                    Notify(new("plane",Tr("Uçak modu","Airplane mode"),current==true?Tr("Açık","On"):Tr("Kapalı","Off"),"airplane",Amber,Page.Home,Priority:3));
                flight=current;
            }
            Draw();
        }

        static bool? FlightMode()
        {
            try
            {
                using var state=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\RadioManagement\SystemRadioState");
                return state?.GetValue("") switch { int i when i==0 || i==1 => i==1,_=>null };
            }
            catch (Exception){return null;}
        }

        async Task NetworkStatus()
        {
            if(networkBusy)return;
            networkBusy=true;
            try
            {
                string ssid=await Task.Run(()=>{
                    var p=Windows.Networking.Connectivity.NetworkInformation.GetInternetConnectionProfile();
                    if(p==null)return "";
                    return p.IsWlanConnectionProfile?p.WlanConnectionProfileDetails.GetConnectedSsid():p.ProfileName;
                });
                if (network!=ssid && pulses>1 && !disposed)
                    Notify(new("wifi",ssid==""?Tr("Ağ bağlantısı kesildi","Network disconnected"):Tr("Ağ değişti","Network changed"),ssid==""?network:ssid,
                        ssid==""?"offline":Wifi,Azure,Page.WifiList));
                network=ssid;
            }
            catch(Exception){ }
            finally {networkBusy=false;}
        }

        public static NoticeAccess NotificationAccess()
        {
            try
            {
                return UserNotificationListener.Current.GetAccessStatus() switch
                {
                    UserNotificationListenerAccessStatus.Allowed => NoticeAccess.Allowed,
                    UserNotificationListenerAccessStatus.Denied => NoticeAccess.Denied,
                    _ => NoticeAccess.Needed
                };
            }
            catch (Exception) { return NoticeAccess.Unsupported; }
        }

        public static async Task<bool> AllowNotifications()
        {
            try
            {
                var listener=UserNotificationListener.Current;
                return listener.GetAccessStatus()==UserNotificationListenerAccessStatus.Allowed ||
                    await listener.RequestAccessAsync()==UserNotificationListenerAccessStatus.Allowed;
            }
            catch(Exception){return false;}
        }

        public void ResetNotices()
        {
            listenAfter=DateTimeOffset.Now;noticesAt=0;seen.Clear();silentCount=0;
            history.Clear();alertIndex=0;
            if(notice?.Kind=="notice") Minimize();
            if(pending?.Kind=="notice")pending=null;
        }

        async Task ReadNotices()
        {
            if(!host.notifications || noticesBusy || disposed || host.preview)return;
            noticesBusy=true;
            try
            {
                var listener=UserNotificationListener.Current;
                if(listener.GetAccessStatus()!=UserNotificationListenerAccessStatus.Allowed)
                {
                    noticesAt=Environment.TickCount64+15_000;
                    return;
                }
                // The largest idle cost of Ada. Windows shows its own toast at once and offers no change event to an unpackaged app.
                noticesAt=Environment.TickCount64+3500;
                var notices=await listener.GetNotificationsAsync(NotificationKinds.Toast);
                if(disposed || !host.notifications)return;
                seen.IntersectWith(notices.Select(n=>n.Id));
                Notice? latest=null;
                foreach(var n in notices.Where(n=>n.CreationTime>=listenAfter).OrderBy(n=>n.CreationTime))
                {
                    if (!seen.Add(n.Id))continue;

                    string app=n.AppInfo?.DisplayInfo?.DisplayName??"Windows";
                    string caption=Tr("Yeni bildirim","New notification");
                    if(host.showText)
                    {
                        var lines=n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements();
                        if(lines!=null) caption=string.Join(" · ",lines.Take(2).Select(x=>x.Text.Replace('\n',' ')));
                    }
                    var alert=new Notice("notice",app,caption.Length>360?caption[..360]:caption,"bell",White,Page.IslandSettings,Priority:2);
                    if(Keep(alert,n.CreationTime))latest=alert;
                }
                // After fullscreen many can wait. Show the newest one, the list has the others.
                if(latest!=null && !hidden)Notify(latest,4700);
                Draw();
            }
            catch(Exception){ /* A cleared notification or a revoked grant must not stop other events. */ }
            finally {noticesBusy=false;}
        }

        void Remember(Notice item)
        {
            history.Insert(0,item);
            if (history.Count>8) history.RemoveAt(8);
        }

        bool DuringFocus(DateTimeOffset at)=>host.Focusing && (!previousFocus || at>=focusFrom) || focusTimes.Any(t=>at>=t.From && at<=t.To);

        // Returns true when the notification may be shown now.
        bool Keep(Notice alert,DateTimeOffset at)
        {
            Remember(alert);
            if(!DuringFocus(at))return true;
            silentCount++;
            return false;
        }

        void ReceiveAlert(Notice alert,DateTimeOffset? at=null)
        {
            if(Keep(alert,at??DateTimeOffset.Now) && !hidden)Notify(alert,4700);
            Draw();
        }

        // A dismissed message must not come back from the queue.
        void Forget(Notice? item)
        {
            if(item==null){history.Clear();alertIndex=0;silentCount=0;}
            else {history.Remove(item);if(history.Count==0)silentCount=0;}
            if(pending!=null && (item==null?pending.Kind is "notice" or "summary" or "usage" or "timer":ReferenceEquals(pending,item) || pending.Kind=="summary" && history.Count==0))pending=null;
            Draw();
        }

        public void RestartWatchers()
        {
            if (disposed || host.preview) return;
            StopWatching();
            listening = false;
            startup = Environment.TickCount64; // devices that are already there are not news
            StartWatching();
        }

        void StartWatching()
        {
            if(listening || disposed)return;
            listening=true;
            Observe();
            ListenForDevices("usb","System.Devices.InterfaceClassGuid:=\"{A5DCBF10-6530-11D2-901F-00C04FB951ED}\"",
                DeviceInformationKind.DeviceInterface);
            string bt="(System.Devices.Aep.ProtocolId:=\"{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}\" OR System.Devices.Aep.ProtocolId:=\"{bb7bb05e-5972-42b5-94fc-76eaa7084d49}\")";
            ListenForDevices("bt",bt+" AND System.Devices.Aep.IsConnected:=System.StructuredQueryType.Boolean#True",
                DeviceInformationKind.AssociationEndpoint);
            _=WatchBrightness();
        }

        // The display driver can answer late, so connecting to it never holds up the interface.
        async Task WatchBrightness()
        {
            int round=++watchRound;
            var watcher=await Task.Run(()=>{
                ManagementEventWatcher? made=null;
                try
                {
                    made=new ManagementEventWatcher(@"root\WMI","SELECT * FROM WmiMonitorBrightnessEvent");
                    made.EventArrived+=BrightnessChanged;
                    made.Start();
                    return made;
                }
                catch(Exception){made?.Dispose();return null;}
            });
            if(round==watchRound && listening && !disposed)monitor=watcher;
            else StopBrightness(watcher);
        }

        void StopBrightness(ManagementEventWatcher? watcher)
        {
            if(watcher==null)return;
            watcher.EventArrived-=BrightnessChanged;
            Task.Run(()=>{try{watcher.Stop();}catch(Exception){}watcher.Dispose();});
        }

        void BrightnessChanged(object sender,EventArrivedEventArgs args)
        {
            try
            {
                int value=Convert.ToInt32(args.NewEvent["Brightness"]);
                Hardware.BrightnessSeen(value);
                Dispatcher.BeginInvoke(new Action(()=>{
                    if(disposed || value is <0 or >100)return;
                    if(host.LightMoving){host.lightMissed=true;return;}
                    D.Brightness=value; host.UpdateLabels();
                }));
            }
            catch(Exception){ }
        }

        void ListenForDevices(string kind,string query,DeviceInformationKind type)
        {
            try
            {
                var watcher=DeviceInformation.CreateWatcher(query,Array.Empty<string>(),type);
                var names=new Dictionary<string,string>();
                TypedEventHandler<DeviceWatcher,DeviceInformation> added=(_,device)=>Dispatcher.BeginInvoke(new Action(()=>{
                    if(disposed)return;
                    string label=string.IsNullOrWhiteSpace(device.Name)?kind=="bt"?"Bluetooth":"USB":device.Name;
                    bool fresh=names.TryAdd(device.Id,label);
                    if(fresh && Environment.TickCount64-startup>6000)
                        Notify(new(kind,label,Tr("Cihaz bağlandı","Device connected"),kind=="bt"?"btlink":"usb",Mint,kind=="bt"?Page.BluetoothList:Page.Home));
                }));
                TypedEventHandler<DeviceWatcher,DeviceInformationUpdate> removed=(_,device)=>Dispatcher.BeginInvoke(new Action(()=>{
                    if(!disposed && names.Remove(device.Id,out var label) && Environment.TickCount64-startup>6000)
                        Notify(new(kind,label,Tr("Bağlantı kesildi","Disconnected"),kind=="bt"?Bt:"usb",Muted,kind=="bt"?Page.BluetoothList:Page.Home));
                }));
                TypedEventHandler<DeviceWatcher,DeviceInformationUpdate> updated=(_,_)=>{};
                watcher.Added+=added;
                watcher.Removed+=removed;
                watcher.Updated+=updated;
                watcher.Start();
                watches.Add((watcher,added,removed,updated));
            }
            catch(Exception){ }
        }

        void StopWatching()
        {
            watchRound++;
            StopBrightness(monitor);
            monitor=null;
            foreach(var (w,added,removed,updated) in watches)
            {
                w.Added-=added;
                w.Removed-=removed;
                w.Updated-=updated;
                if (w.Status is DeviceWatcherStatus.Created or DeviceWatcherStatus.EnumerationCompleted or DeviceWatcherStatus.Started)
                    try { w.Stop(); } catch (Exception) { }
            }
            watches.Clear();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Bounds { public int X,Y,R,B; }
        [StructLayout(LayoutKind.Sequential)]
        struct MonitorInfo { public int Size; public Bounds Monitor, Work; public uint Flags; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds bounds);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int max);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);

        internal static bool FullScreen()
        {
            var h=GetForegroundWindow();
            if(h==0 || h==GetShellWindow())return false;
            GetWindowThreadProcessId(h,out uint pid);
            if(pid==Environment.ProcessId)return false;
            var name=new System.Text.StringBuilder(128);
            GetClassName(h,name,128);
            if(name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")return false;
            // The panel and Ada stand on the primary screen. Fullscreen on another one covers neither.
            var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
            if(!GetMonitorInfo(MonitorFromWindow(h,2),ref info) || (info.Flags & 1)==0)return false;
            if(SHQueryUserNotificationState(out int state)==0 && state is 2 or 3 or 4)return true;
            if(!GetWindowRect(h,out var area))return false;
            int style=GetWindowLong(h,-16);
            bool borderless=(style & 0x00C00000)!=0x00C00000 || (style & 0x00040000)==0;
            return borderless && area.X<=info.Monitor.X && area.Y<=info.Monitor.Y &&
                area.R>=info.Monitor.R && area.B>=info.Monitor.B;
        }
    }
}
