using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Kenar.Kit;

namespace Kenar;

internal sealed partial class Sidebar
{
    const string Amber="#FFAF45", Mint="#6BE8A4", Coral="#FF777D", Azure="#76C7FF";
    bool islandEnabled=true, notifications=true, showText, hideInFullscreen=true;
    IslandWindow? island;
    TimeSpan? paused;
    bool Focusing => deadline!=null || paused!=null;
    TimeSpan FocusLeft => paused ?? (deadline-DateTimeOffset.Now) ?? FocusDuration;

    void ToggleFocus()
    {
        if(!Focusing)SavePreferences();
        deadline=Focusing ? null : DateTimeOffset.Now.Add(FocusDuration);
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

    void OptionRow(int y,string label,bool on,Action change)=>
        AsyncOption(y,label,on,()=>{change();return Task.FromResult<string?>(null);});
    void AsyncOption(int y,string label,bool on,Func<Task<string?>> change)
    {
        var row=Surface(276,40);
        row.At(Label(label,14,White,true),0,10);
        row.At(Pill(44,26,on?"#2486F9":"#46464D",13),232,7);
        var knob=row.At(Pill(20,20,White),on?253:235,10);
        if(changingOption==label && Fx.Pointer && !preview)
        {
            var move=new TranslateTransform();
            knob.RenderTransform=move;
            Fx.To(move,TranslateTransform.XProperty,0,160,start:on?-18:18);
        }
        panel.At(ActionButton(label+" · "+(on?"Açık":"Kapalı"),row,312,46,async ()=>{
            var origin=page;
            bool keyboard=InputManager.Current.MostRecentInputDevice is KeyboardDevice;
            var error=await change();
            if(origin!=page){SavePreferences();return;}
            changingOption=error==null?label:null;
            Preferences();
            changingOption=null;
            if(keyboard)panel.Children.OfType<Button>().FirstOrDefault(button=>Canvas.GetTop(button)==y)?.Focus();
            if(error!=null)Message(error);
        },Tile),24,y);
    }
    string? changingOption;
    void IslandOptions()
    {
        Heading("Dinamik Ada");
        OptionRow(141,"Adayı göster",islandEnabled,()=>{
            islandEnabled=!islandEnabled;
            if (islandEnabled) StartIsland(); else { island?.Close(); island=null; }
        });
        AsyncOption(201,"Windows bildirimleri",notifications,async ()=>{
            notifications=!notifications;
            if (notifications && !await IslandWindow.AllowNotifications())
            {
                notifications=false;
                return "Bildirim izni verilmedi";
            }
            island?.ResetNotices();
            return null;
        });
        OptionRow(261,"Bildirim metnini göster",showText,()=>{
            showText=!showText;
            island?.ResetNotices();
        });
        OptionRow(321,"Tam ekranda gizle",hideInFullscreen,()=>{hideInFullscreen=!hideInFullscreen;});
        var hint=panel.At(Label("Odak sırasında bildirimler sessizce sayılır. Adada kaydırarak sesi, Shift ile parlaklığı ayarla.",13,Muted),28,391);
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
        internal IslandWindow(Sidebar host)
        {
            this.host=host;
            Title="Kenar · Dinamik Ada";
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
            root.MouseLeave+=(_,_)=>{if(expanded)collapse.Start();};
            root.MouseLeftButtonUp+=(_,e)=>{
                if (e.Handled) return;
                e.Handled=true;
                if (expanded) Minimize();
                else if (notice?.Kind is "notice" or "summary") Expand("alerts");
                else if (notice?.Kind is "wifi" or "bt" or "battery" or "usb") Navigate(notice.Target);
                else Expand(notice?.Kind=="media" ? "media" : "");
            };
            root.PreviewMouseWheel+=(_,e)=>{
                e.Handled=true;
                bool light=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) || layout=="quick" && lightHit?.IsMouseOver==true;
                int delta=wheel.Read(e.Delta,Environment.TickCount64,Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
                if(delta==0)return;
                if(light && D.Brightness>=0) host.SetBrightness(Math.Clamp(D.Brightness+delta,0,100));
                else if (!light && D.Sound>=0) host.SetSound(Math.Clamp(D.Sound+delta,0,100),false);
            };
            root.ContextMenu=Menu(("Hızlı denetimler",()=>Expand("quick")),
                ("Bildirimler",()=>Expand("alerts")),("Odak sayacı",()=>Expand("focus")),("Medya",()=>Expand("media")),
                ("Hesap makinesi",()=>Navigate(Page.Calculator)),("Kenar çubuğu",()=>Navigate(Page.Home)),("Ada ayarları",()=>Navigate(Page.IslandSettings)));
            collapse.Tick+=(_,_)=>{collapse.Stop();if (!root.IsMouseOver && !root.IsMouseCaptureWithin && root.ContextMenu?.IsOpen!=true) Minimize();};
            expiry.Tick+=(_,_)=>Expire();
            PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape) Minimize();};
            SourceInitialized+=(_,_)=>{
                HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(NoActivation);
            };
            Loaded+=(_,_)=>{if (!host.preview) StartWatching();};
            Closed+=(_,_)=>{
                disposed=true;
                progressClock.Stop();
                collapse.Stop(); expiry.Stop();
                StopWatching();
                if (host.island==this) host.island=null;
            };
            Draw();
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
            if (disposed || hidden) return;
            if(expanded && next.Level>=0)return;
            if (expanded || notice!=null && next.Priority<notice.Priority)
            {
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
