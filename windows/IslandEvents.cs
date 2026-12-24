using System.Runtime.InteropServices;
using System.Management;
using Windows.Devices.Enumeration;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
using Microsoft.Win32;
using static Kenar.Kit;

namespace Kenar;
internal sealed partial class Sidebar
{
    sealed partial class IslandWindow
    {
        int? oldSound, oldLight;
        bool oldMute,playing,hadMedia;
        bool? plugged,saving,flight,lastBt,lastWifi;
        int? lastPower;
        string track="",network="";
        int silentCount,alertIndex;
        readonly List<Notice> history=[];
        bool previousFocus;
        readonly List<DeviceWatcher> watches=[];
        ManagementEventWatcher? monitor;
        bool listening;
        DateTimeOffset listenAfter=DateTimeOffset.Now;
        bool noticesBusy, networkBusy;
        int pulses;
        readonly HashSet<uint> seen=[];
        long startup=Environment.TickCount64;

        public void Observe()
        {
            if(disposed)return;
            if(D.Sound>=0)
            {
                if(oldSound!=null && (oldSound!=D.Sound || oldMute!=D.Silent))
                    Notify(new("sound",D.Silent?"Sessiz":"Ses","",D.Silent?"\uE74F":Speaker,
                        D.Silent?Coral:Mint,Page.Volume,D.Silent?0:D.Sound,3),1550);
                oldSound=D.Sound;oldMute=D.Silent;
            }
            if(D.Brightness>=0)
            {
                if(oldLight!=null && oldLight!=D.Brightness)
                    Notify(new("light","Parlaklık","",Sun,Amber,Page.Light,D.Brightness,3),1550);
                oldLight=D.Brightness;
            }
            var power=D.Battery;
            if(power.Percent>=0)
            {
                if(plugged.HasValue && power.Connected!=plugged)
                    Notify(new("battery",power.Connected?"Güç bağlandı":"Pil kullanılıyor",
                        $"Şarj %{power.Percent}",power.Connected?"charging":"battery",Mint,Page.Power,Priority:2));
                if(!power.Connected && lastPower!=null && new[]{20,10,5}.Any(level=>lastPower>level && power.Percent<=level))
                    Notify(new("battery","Pil azalıyor",$"%{power.Percent} kaldı","low",Coral,Page.Power,Priority:4),6000);
                if (saving.HasValue && power.Saving!=saving && !power.Connected)
                    Notify(new("battery","Enerji tasarrufu",power.Saving?"Açık":"Kapalı","battery",Amber,Page.Power));
                plugged=power.Connected;saving=power.Saving;lastPower=power.Percent;
            }
            if (D.Bluetooth is "Açık" or "Kapalı")
            {
                if(lastBt!=null && lastBt!=D.PairedRadio)
                    Notify(new("bt","Bluetooth",D.Bluetooth,Bt,Azure,Page.BluetoothList));
                lastBt=D.PairedRadio;
            }
            if(D.Wifi is "Bağlı" or "Açık" or "Kapalı")
            {
                if(lastWifi!=null && lastWifi!=D.WifiOn)
                    Notify(new("wifi","Wi-Fi",D.WifiOn?"Açık":"Kapalı",D.WifiOn?Wifi:"offline",Azure,Page.WifiList));
                lastWifi=D.WifiOn;
            }
            string current=D.Title+"\n"+D.Artist;
            if(D.HasMedia && (track!=current || playing!=D.Playing || !hadMedia))
            {
                if (D.Playing || playing)
                    Notify(new("media",D.Ended?"Oynatma bitti":D.Title,
                        D.Playing?D.Artist:D.Ended?D.Title:"Duraklatıldı","\uE8D6","#FFC5D7",Page.Home),2700);
            }
            else if (!D.HasMedia && hadMedia && playing)
                Notify(new("media","Oynatma sona erdi",track.Split('\n')[0],"\uE8D6","#FFC5D7",Page.Home));
            track=current;playing=D.Playing;hadMedia=D.HasMedia;
            if(previousFocus && !host.Focusing && silentCount>0)
            {
                var total=silentCount;
                silentCount=0;
                Notify(new("summary","Odak özeti",$"{total} bildirim sessizce alındı","bell",Amber,Page.Focus,Priority:2),4400);
            }
            previousFocus=host.Focusing;
            Draw();
        }

        public void Pulse()
        {
            if(disposed)return;
            bool shouldHide=host.hideInFullscreen && FullScreen();
            if(shouldHide!=hidden)
            {
                hidden=shouldHide;
                if (hidden){Minimize(); Hide();}else Show();
            }
            if(++pulses%2==1)
            {
                _=ReadNotices();
                _=NetworkStatus();
                var current=FlightMode();
                if(current!=null && flight!=null && current!=flight)
                    Notify(new("plane","Uçak modu",current==true?"Açık":"Kapalı","airplane",Amber,Page.Home,Priority:3));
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
                    Notify(new("wifi",ssid==""?"Ağ bağlantısı kesildi":"Ağ değişti",ssid==""?network:ssid,
                        ssid==""?"offline":Wifi,Azure,Page.WifiList));
                network=ssid;
            }
            catch(Exception){ }
            finally {networkBusy=false;}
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
            listenAfter=DateTimeOffset.Now;seen.Clear();silentCount=0;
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
                if(listener.GetAccessStatus()!=UserNotificationListenerAccessStatus.Allowed) return;
                var notices=await listener.GetNotificationsAsync(NotificationKinds.Toast);
                if(disposed || !host.notifications)return;
                seen.IntersectWith(notices.Select(n=>n.Id));
                foreach(var n in notices.Where(n=>n.CreationTime>=listenAfter).OrderBy(n=>n.CreationTime))
                {
                    if (!seen.Add(n.Id))continue;

                    string app=n.AppInfo?.DisplayInfo?.DisplayName??"Windows";
                    string caption="Yeni bildirim";
                    if(host.showText)
                    {
                        var lines=n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements();
                        if(lines!=null) caption=string.Join(" · ",lines.Take(2).Select(x=>x.Text.Replace('\n',' ')));
                    }
                    ReceiveAlert(new("notice",app,caption.Length>360?caption[..360]:caption,"bell",White,Page.IslandSettings,Priority:2));
                }
            }
            catch(Exception){ /* A cleared notification or a revoked grant must not stop other events. */ }
            finally {noticesBusy=false;}
        }

        void ReceiveAlert(Notice alert)
        {
            history.Insert(0,alert);
            if (history.Count>8) history.RemoveAt(8);
            if (host.Focusing) { silentCount++;Draw();return; }
            if (!hidden) Notify(alert,4700);
            Draw();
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
            try
            {
                monitor=new ManagementEventWatcher(@"root\WMI","SELECT * FROM WmiMonitorBrightnessEvent");
                monitor.EventArrived+=BrightnessChanged;
                monitor.Start();
            }
            catch(Exception){monitor?.Dispose();monitor=null;}
        }

        void BrightnessChanged(object sender,EventArrivedEventArgs args)
        {
            try
            {
                int value=Convert.ToInt32(args.NewEvent["Brightness"]);
                Dispatcher.BeginInvoke(new Action(()=>{
                    if(disposed || host.writingLight || value is <0 or >100)return;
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
                watcher.Added+=(_,device)=>Dispatcher.BeginInvoke(new Action(()=>{
                    if(disposed)return;
                    string label=string.IsNullOrWhiteSpace(device.Name)?kind=="bt"?"Bluetooth":"USB":device.Name;
                    bool fresh=names.TryAdd(device.Id,label);
                    if(fresh && Environment.TickCount64-startup>6000)
                        Notify(new(kind,label,"Cihaz bağlandı",kind=="bt"?"btlink":"usb",Mint,kind=="bt"?Page.BluetoothList:Page.Home));
                }));
                watcher.Removed+=(_,device)=>Dispatcher.BeginInvoke(new Action(()=>{
                    if(!disposed && names.Remove(device.Id,out var label) && Environment.TickCount64-startup>6000)
                        Notify(new(kind,label,"Bağlantı kesildi",kind=="bt"?Bt:"usb",Muted,kind=="bt"?Page.BluetoothList:Page.Home));
                }));
                watcher.Updated+=(_,_)=>{};
                watcher.Start();
                watches.Add(watcher);
            }
            catch(Exception){ }
        }

        void StopWatching()
        {
            if(monitor!=null)
            {
                try {monitor.Stop();}catch(Exception){}
                monitor.Dispose();
            }
            foreach(var w in watches)
                if (w.Status is DeviceWatcherStatus.EnumerationCompleted or DeviceWatcherStatus.Started)w.Stop();
            watches.Clear();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Bounds { public int X,Y,R,B; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds bounds);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int n);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int max);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);

        static bool FullScreen()
        {
            var h=GetForegroundWindow();
            if(h==0 || h==GetShellWindow() || IsZoomed(h) || !GetWindowRect(h,out var area))return false;
            var name=new System.Text.StringBuilder(128);
            GetClassName(h,name,128);
            return name.ToString() is not ("Progman" or "WorkerW" or "Shell_TrayWnd") &&
                area.X<=0 && area.Y<=0 && area.R>=GetSystemMetrics(0) && area.B>=GetSystemMetrics(1);
        }
    }
}
