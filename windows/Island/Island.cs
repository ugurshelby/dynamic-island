using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Isoletta.Kit;

namespace Isoletta;

internal sealed partial class Sidebar
{
    const string Amber="#FFAF45", Mint="#6BE8A4", Coral="#FF777D", Azure="#76C7FF";
    bool islandEnabled=true, notifications=true, showText, hideInFullscreen=true;
    IslandWindow? island;
    TimeSpan? paused;
    TimeSpan focusTotal;
    bool Focusing => deadline!=null || paused!=null;
    TimeSpan FocusLeft => paused ?? (deadline-DateTimeOffset.Now) ?? FocusDuration;

    void ToggleFocus()
    {
        if(!Focusing)
        {
            SavePreferences();
            focusTotal = FocusDuration;
            deadline = DateTimeOffset.Now.Add(FocusDuration);
        }
        else
        {
            focusTotal = TimeSpan.Zero;
            deadline = null;
        }
        paused=null;
        if (page==Page.Focus) ShowPage(Page.Focus,false);
        UpdateLabels();
    }

    void PauseFocus()
    {
        if (paused is { } left) { deadline=DateTimeOffset.Now+left; paused=null; }
        else if (deadline!=null) { paused=FocusLeft; deadline=null; }
        if (page==Page.Focus) ShowPage(Page.Focus,false);
        UpdateLabels();
    }

    public void StartIsland()
    {
        if (preview || !islandEnabled || island!=null) return;
        island=new IslandWindow(this);
        island.Show();
    }

    IslandWindow.NoticeAccess EffectiveNoticeAccess() =>
        preview ? IslandWindow.NoticeAccess.Allowed : IslandWindow.NotificationAccess();

    Button MakeOptionButton(string uid,string label,bool on,Func<Task<string?>> change,double width,string? tipExtra=null)
    {
        double inner = width - 36;
        var row=Surface(inner,40);
        var caption=row.At(Label(label,14,White,true),0,10);
        caption.Width = inner - 52;
        row.At(Pill(44,26,on?"#2486F9":"#46464D",13),inner-44,7);
        var knob=row.At(Pill(20,20,White),on?inner-23:inner-41,10);
        if(changingOption==uid && Fx.Pointer && !preview)
        {
            var move=new TranslateTransform();
            knob.RenderTransform=move;
            Fx.To(move,TranslateTransform.XProperty,0,160,start:on?-18:18);
        }
        string tip = label + " · " + (on ? Tr("Açık","On") : Tr("Kapalı","Off")) + (tipExtra != null ? " · " + tipExtra : "");
        var button = ActionButton(tip,row,width,46,async ()=>{
            var origin=page;
            bool keyboard=InputManager.Current.MostRecentInputDevice is KeyboardDevice;
            modalDepth++;
            string? error;
            try { error=await change(); }
            finally { modalDepth--; }
            if(origin!=page){SavePreferences();if(error!=null)Message(error);return;}
            changingOption=error==null?uid:null;
            if(origin==Page.Welcome)ShowPage(origin,false);else Preferences();
            changingOption=null;
            if(keyboard)FocusByUid(uid);
            if(error!=null)Message(error);
        },Tile);
        button.Uid=uid;
        return button;
    }

    void OptionRow(int y,string label,bool on,Action change)=>
        AsyncOption(y,label,on,()=>{change();return Task.FromResult<string?>(null);});
    void AsyncOption(int y,string label,bool on,Func<Task<string?>> change)=>
        panel.At(MakeOptionButton("opt-"+y,label,on,change,312),24,y);

    string? changingOption;
    void IslandOptions()
    {
        Heading(Tr("Ada","Island"));
        var access = EffectiveNoticeAccess();
        bool alertsOn = notifications && access == IslandWindow.NoticeAccess.Allowed;
        OptionRow(136,Tr("Adayı göster","Show Island"),islandEnabled,()=>{
            islandEnabled=!islandEnabled;
            if (islandEnabled) StartIsland(); else { island?.Close(); island=null; }
        });
        AsyncOption(190,Tr("Windows bildirimleri","Windows notifications"),alertsOn,async ()=>{
            if (alertsOn)
            {
                notifications = false;
                island?.ResetNotices();
                return null;
            }
            if (access == IslandWindow.NoticeAccess.Unsupported)
            {
                notifications = false;
                return Tr("Bu kurulumda desteklenmiyor","Not supported in this install");
            }
            if (!await IslandWindow.AllowNotifications())
            {
                notifications = false;
                return Tr("Bildirim izni verilmedi","Notification access denied");
            }
            notifications = true;
            island?.ResetNotices();
            return null;
        });
        OptionRow(244,Tr("Bildirim metnini göster","Show notification text"),showText,()=>{
            showText=!showText;
            island?.ResetNotices();
        });
        OptionRow(298,Tr("Tam ekranda gizle","Hide in fullscreen"),hideInFullscreen,()=>{
            hideInFullscreen=!hideInFullscreen;
            if (!hideInFullscreen && fullscreenHidden) { fullscreenHidden = false; Show(); }
            island?.Pulse(false);
        });
        int hintY = 362;
        if (access != IslandWindow.NoticeAccess.Allowed)
        {
            if (access == IslandWindow.NoticeAccess.Unsupported)
            {
                var info = panel.At(Label(Tr("Bildirim erişimi bu kurulumda kullanılamıyor.","Notification access is unavailable in this install."),12.5,Amber),28,354);
                info.Width = 301; info.TextWrapping = TextWrapping.Wrap;
                hintY = 398;
            }
            else
            {
                var status = panel.At(Label(Tr("Bildirim izni gerekli","Notification access needed"),13,Amber,true),28,362);
                status.Width = 186;
                panel.At(ActionButton(Tr("İzin ver","Allow access"),Label(Tr("İzin ver","Allow access"),13,White,true),108,34,async ()=>{
                    if (access == IslandWindow.NoticeAccess.Denied) { Open("ms-settings:privacy-notifications"); return; }
                    modalDepth++;
                    bool granted;
                    try { granted = await IslandWindow.AllowNotifications(); }
                    finally { modalDepth--; }
                    if (granted) { notifications = true; island?.ResetNotices(); SavePreferences(); }
                    else Message(Tr("Bildirim izni verilmedi","Notification access denied"));
                    if (page == Page.IslandSettings) ShowPage(Page.IslandSettings, false);
                },Tile),228,354);
                hintY = 398;
            }
        }
        var hint=panel.At(Label(Tr("Odak sırasında bildirimler sessizce sayılır. Adada kaydırarak sesi, Shift ile parlaklığı ayarla.","Notifications are counted quietly during focus. Scroll on the Island for volume, Shift-scroll for brightness."),13,Muted),28,hintY);
        hint.TextWrapping=TextWrapping.Wrap;
        hint.Width=301;
    }

    record Notice(string Kind,string Title,string Text,string Icon,string Accent,Page Target,
        int Level=-1,int Priority=1);

    sealed partial class IslandWindow : Window
    {
        const int MaxW=400,MaxH=222;
        readonly Sidebar host;
        DeviceState D=>host.device;
        readonly Canvas root=Surface(MaxW,MaxH);
        readonly RectangleGeometry capsule=new();
        readonly Border backdrop=Pill(MaxW,MaxH,"#050507",0);
        readonly WheelSteps wheel=new();
        readonly DispatcherTimer expiry=new();
        readonly DispatcherTimer collapse=new(){Interval=TimeSpan.FromMilliseconds(750)};
        Canvas? body;
        string layout="";
        bool expanded;
        string view="";
        Notice? notice;
        Notice? pending;
        long due,pendingUntil;
        bool hidden,disposed;
        internal bool IsHidden => hidden;
        internal IslandWindow(Sidebar host)
        {
            this.host=host;
            Title=Tr("Isoletta · Ada","Isoletta · Island");
            WindowStyle=WindowStyle.None;
            AllowsTransparency=true;
            Background=Brushes.Transparent;
            Topmost=true;
            ShowActivated=false;
            ShowInTaskbar=false;
            ResizeMode=ResizeMode.NoResize;
            Content=new Viewbox { Child=root };
            root.Clip=capsule;
            progressClock.Tick+=(_,_)=>{
                if(!scrubbing && !hidden && !root.IsMouseCaptureWithin)refresh?.Invoke();
            };
            root.At(backdrop,0,0);
            Reposition();
            root.MouseEnter+=(_,_)=>collapse.Stop();
            root.MouseLeave+=(_,_)=>{if(expanded && !IsKeyboardFocusWithin)collapse.Start();};
            root.MouseLeftButtonUp+=(_,e)=>{
                if (e.Handled) return;
                e.Handled=true;
                if (expanded) Minimize();
                else if (notice?.Kind is "notice" or "summary") Expand("alerts");
                else if (notice?.Kind is "wifi" or "bt" or "battery" or "usb" or "usage") Navigate(notice.Target);
                else Expand(notice?.Kind=="media" ? "media" : "");
            };
            root.PreviewMouseWheel+=(_,e)=>{
                if(OverScrollable(e.OriginalSource as DependencyObject))return;
                e.Handled=true;
                bool light=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) || layout=="quick" && lightHit?.IsMouseOver==true;
                int delta=wheel.Read(e.Delta,Environment.TickCount64,Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
                if(delta==0 || seekWheel?.Invoke(Math.Sign(delta)*5)==true)return;
                if(light && D.Brightness>=0) host.SetBrightness(Math.Clamp(D.Brightness+delta,0,100));
                else if (!light && D.Sound>=0) host.SetSound(Math.Clamp(D.Sound+delta,0,100),false);
            };
            BuildMenu();
            AcceptFiles();
            collapse.Tick+=(_,_)=>{collapse.Stop();if (!draggingOut && !root.IsMouseOver && !root.IsMouseCaptureWithin && !IsKeyboardFocusWithin && root.ContextMenu?.IsOpen!=true) Minimize();};
            expiry.Tick+=(_,_)=>Expire();
            PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;Minimize();}};
            Deactivated+=(_,_)=>{if(expanded && !draggingOut && !root.IsMouseOver && !root.IsMouseCaptureWithin && root.ContextMenu?.IsOpen!=true)Minimize();};
            SourceInitialized+=(_,_)=>{
                Startup.HideFromAltTab(this);
                HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(NoActivation);
            };
            Loaded+=(_,_)=>{if (!host.preview) StartWatching();};
            Closed+=(_,_)=>{
                disposed=true;
                progressClock.Stop();
                collapse.Stop(); expiry.Stop();
                StopWatching();
                if (host.island==this)
                {
                    host.island=null;
                    if (!host.closing && !host.sessionEnding && !host.preview && host.islandEnabled)
                    {
                        host.islandEnabled=false;
                        host.SavePreferences();
                        if (host.page==Page.IslandSettings) host.ShowPage(Page.IslandSettings,false);
                    }
                }
            };
            Draw();
        }

        internal void BuildMenu()
        {
            root.ContextMenu=Menu((Tr("Hızlı denetimler","Quick controls"),()=>Expand("quick")),
                (Tr("Bildirimler","Notifications"),()=>Expand("alerts")),(Tr("Odak sayacı","Focus timer"),()=>Expand("focus")),(Tr("Medya","Media"),()=>Expand("media")),(Tr("Raf","Shelf"),()=>Expand("shelf")),
                (Tr("Hesap makinesi","Calculator"),()=>Navigate(Page.Calculator)),(Tr("Kenar çubuğu","Sidebar"),()=>Navigate(Page.Home)),(Tr("Ada ayarları","Island settings"),()=>Navigate(Page.IslandSettings)));
            if (host.aiTools.Length==0) return;
            var limits=new System.Windows.Controls.MenuItem { Header=Tr("AI limitleri","AI limits") };
            limits.Click+=(_,_)=>Navigate(Page.Usage);
            root.ContextMenu.Items.Insert(6,limits);
        }

        public void RefreshLocale()
        {
            if (disposed) return;
            Title = Tr("Isoletta · Ada","Isoletta · Island");
            BuildMenu();
            if (tabBar != null) { root.Children.Remove(tabBar); tabBar = null; tabIndex = -1; }
            signature = "";
            Draw();
        }

        public void ToggleFromKeyboard()
        {
            if (disposed) return;
            if (expanded) { Minimize(); return; }
            if (hidden) { hidden = false; Show(); }
            Expand("");
            Activate();
            body?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }

        static IntPtr NoActivation(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled)
        {
            if (msg==0x21) { handled=true;return 3; } // MA_NOACTIVATE
            return 0;
        }

        public void Reposition()
        {
            var scale=Math.Min(1,SystemParameters.PrimaryScreenWidth/MaxW);
            Width=MaxW*scale; Height=MaxH*scale;
            Left=Math.Round((SystemParameters.PrimaryScreenWidth-Width)/2);
            Top=Math.Max(7,SystemParameters.WorkArea.Top+5);
        }

        void Navigate(Page target)
        {
            Minimize();
            if (target is Page.BluetoothList or Page.WifiList) host.discoveryReturn=Page.Home;
            host.ShowPage(target);
            host.Activate();
        }

        void Expand(string selected)
        {
            collapse.Stop();
            notice=null; expiry.Stop();
            expanded=true;
            if(selected=="alerts")alertIndex=0;
            view=selected!=""?selected:host.Focusing?"focus":D.HasMedia?"media":"quick";
            Draw();
        }
        void Minimize()
        {
            collapse.Stop();
            compactDwell.Block();
            expanded=false;
            view="";
            notice=null;
            expiry.Stop();
            Expire();
        }

        public void Notify(Notice next,int ms=3100)
        {
            if (disposed) return;
            if (hidden)
            {
                if (next.Kind is not ("timer" or "usage")) return;
                // Nothing repeats these two, so they stay in the list and wait for the end of fullscreen.
                Remember(next);
                if (pending != null && pending.Priority > next.Priority) return;
                pending = next;
                pendingUntil = Environment.TickCount64 + (next.Kind == "timer" ? 60_000 : 6 * 3600_000);
                return;
            }
            if(expanded && next.Level>=0)return;
            if (expanded || notice!=null && next.Priority<notice.Priority)
            {
                if (next.Kind=="usage") Remember(next);
                if (next.Priority>=2 && (pending==null || next.Priority>=pending.Priority))
                {pending=next;pendingUntil=Environment.TickCount64+9000;}
                return;
            }
            if (notice?.Kind=="notice" && next.Kind!="notice")
            { pending=notice; pendingUntil=Environment.TickCount64+6000; }
            notice=next;
            due=Environment.TickCount64+ms;
            expiry.Stop();
            expiry.Interval=TimeSpan.FromMilliseconds(ms);
            if (!host.preview) expiry.Start();
            Draw();
        }
        void Expire()
        {
            expiry.Stop();
            if (notice!=null && Environment.TickCount64<due)
            {
                expiry.Interval=TimeSpan.FromMilliseconds(Math.Max(30,due-Environment.TickCount64));
                expiry.Start();
                return;
            }
            notice=null;
            var queued=pending;
            pending=null;
            if (queued!=null && Environment.TickCount64<pendingUntil) Notify(queued);
            else Draw();
        }

        Func<int,bool>? seekWheel;
        System.Windows.Threading.DispatcherTimer? seekDelay;
        static bool OverScrollable(DependencyObject? item)
        {
            for(;item is Visual;item=VisualTreeHelper.GetParent(item))
                if(item is ScrollViewer {ScrollableHeight:>0})return true;
            return false;
        }

        Canvas Frame(double w,double h,string key)
        {
            var rect=new Rect((MaxW-w)/2,0,w,h);
            var start=capsule.Rect;
            int prior=TabPosition(layout),next=TabPosition(key);
            bool switchTab=prior>=0 && next>=0;
            int ms=rect.Height<start.Height?200:250;
            bool transition=layout!=key && !host.preview && start.Width>0 && Fx.Enabled;
            if (layout!=key || host.preview)
            {
                double radius=Math.Min(32,h/2);
                double old=capsule.RadiusX;
                capsule.BeginAnimation(RectangleGeometry.RectProperty,null);
                capsule.BeginAnimation(RectangleGeometry.RadiusXProperty,null);
                capsule.BeginAnimation(RectangleGeometry.RadiusYProperty,null);
                capsule.Rect=rect;
                capsule.RadiusX=capsule.RadiusY=radius;
                if (transition && start!=rect)
                {
                    var anim=new RectAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
                    anim.KeyFrames.Add(new DiscreteRectKeyFrame(start,KeyTime.FromTimeSpan(TimeSpan.Zero)));
                    anim.KeyFrames.Add(new SplineRectKeyFrame(rect,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)),Fx.Drawer));
                    capsule.BeginAnimation(RectangleGeometry.RectProperty,anim);
                    Fx.To(capsule,RectangleGeometry.RadiusXProperty,radius,ms,true,old);
                    Fx.To(capsule,RectangleGeometry.RadiusYProperty,radius,ms,true,old);
                }
            }
            if(key!="quick")lightHit=null;
            layout=key;
            if(body!=null) root.Children.Remove(body);
            body=root.At(Surface(w,h),rect.Left,0);
            if(transition)
            {
                if(switchTab)Fx.Enter(body,Math.Sign(next-prior)*9,0,150);
                else Fx.Enter(body,0,rect.Height>start.Height?-6:4,160);
            }
            if(next<0 && tabBar!=null)
            {
                root.Children.Remove(tabBar);
                tabBar=null;
            }
            return body;
        }
    }
}
