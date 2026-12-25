using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using static Isoletta.Kit;

namespace Isoletta;
internal sealed partial class Sidebar
{
    sealed partial class IslandWindow
    {
        string signature="";
        string ClockText=>host.preview?"14:38":DateTime.Now.ToString("HH:mm");
        string FocusTime=>FocusStamp(host.FocusLeft);
        double Fraction
        {
            get
            {
                double total = host.Focusing && host.focusTotal.TotalSeconds > 0
                    ? host.focusTotal.TotalSeconds
                    : host.FocusDuration.TotalSeconds;
                return Math.Clamp(host.FocusLeft.TotalSeconds / Math.Max(1, total), 0, 1);
            }
        }
        static string Stamp(double n)=>n>=3600 ? TimeSpan.FromSeconds(n).ToString(@"h\:mm\:ss") :
            TimeSpan.FromSeconds(Math.Max(0,n)).ToString(@"mm\:ss");
        static TextBlock Text(Canvas c,string value,double x,double y,double width,double size=14,
            string color=White,bool bold=true,bool center=false)
        {
            var txt=c.At(Label(value,size,color,bold),x,y);
            txt.Width=width;
            txt.TextAlignment=center ? TextAlignment.Center : TextAlignment.Left;
            return txt;
        }
        Action? refresh;
        bool scrubbing;
        static Action<double,bool> Progress(Canvas c,double x,double y,double width,double fraction,string color,double height=5)
        {
            var track=c.At(Pill(width,height,"#323238",height/2),x,y);
            track.Clip=new RectangleGeometry(new Rect(0,0,width,height),height/2,height/2);
            var fill=Pill(width,height,color,height/2);
            var offset=new TranslateTransform();
            track.Child=fill;
            fill.RenderTransform=offset;
            double current=-1;
            void Set(double next,bool animate)
            {
                next=double.IsFinite(next)?Math.Clamp(next,0,1):0;
                if(next==current)return;
                current=next;
                Fx.To(offset,TranslateTransform.XProperty,width*(next-1),animate && c.IsLoaded?100:0);
            }
            Set(fraction,false);
            return Set;
        }
        static Action<double> Ring(Canvas c,double x,double y,double size,double fraction,string color,double stroke=3)
        {
            double circumference=Math.PI*(size-stroke)/stroke;
            c.At(new Ellipse{ Width=size,Height=size,Stroke=Ink("#39363A"),StrokeThickness=stroke },x,y);
            var arc=c.At(new Ellipse {Width=size,Height=size,Stroke=Ink(color),StrokeThickness=stroke,
                StrokeDashCap=PenLineCap.Round,RenderTransformOrigin=new Point(.5,.5),
                RenderTransform=new RotateTransform(-90)},x,y);
            double current=-1;
            void Set(double next)
            {
                if(Math.Abs(next-current)<.00001)return;
                current=next;
                arc.Opacity=next<=0?0:1;
                arc.StrokeDashArray=[Math.Clamp(next,0,1)*circumference,circumference];
            }
            Set(fraction);return Set;
        }

        readonly System.Windows.Threading.DispatcherTimer progressClock=new(System.Windows.Threading.DispatcherPriority.Background);

        void BindSeek(Canvas c,TextBlock position,Action<double,bool> bar)
        {
            var seek = new Slider {
                Width = 224, Height = 24, Minimum = 0, Maximum = 100, SmallChange = 5, LargeChange = 10,
                Value = D.Duration > 0 ? Math.Clamp(100 * D.Elapsed / D.Duration, 0, 100) : 0,
                Style = (Style)Application.Current.FindResource("IslandSlider"),
                Cursor = Cursors.Hand
            };
            AutomationProperties.SetName(seek, Tr("Parça konumu","Track position"));
            c.At(seek,71,82);
            var thumb=c.At(Pill(10,10,"#FFF0F9"),66,89);
            thumb.IsHitTestVisible=false;thumb.Opacity=0;
            var marker=new TranslateTransform();
            thumb.RenderTransform=marker;
            string trackKey="";
            bool previewTime=false;
            double fraction=0;
            void PointAt(MouseEventArgs e)
            {
                previewTime=true;
                fraction=Math.Clamp(e.GetPosition(seek).X/seek.Width,0,1);
                marker.X=fraction*seek.Width;
                position.Text=Stamp(fraction*D.Duration);
                if(scrubbing)bar(fraction,false);
            }
            async Task CommitSeek(double target,string expectedTrack)
            {
                if(expectedTrack!=D.TrackKey){Draw();return;}
                if(!await D.Seek(target))host.Message(Tr("Oynatıcı konum değiştirmedi","Player did not seek"));
                await host.PollMedia();
            }
            // Turning the wheel quickly sends one request with the whole distance.
            double wheeled=0;string wheelKey="";
            var settle=seekDelay=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
            settle.Tick+=async (_,_)=>{
                settle.Stop();
                double seconds=wheeled;wheeled=0;previewTime=false;
                if(D.Duration>0 && wheelKey==D.TrackKey)await CommitSeek(Math.Clamp((D.Elapsed+seconds)/D.Duration,0,1),wheelKey);
            };
            seekWheel=step=>{
                if(!seek.IsMouseOver || scrubbing)return false;
                if(wheelKey!=D.TrackKey){wheeled=0;wheelKey=D.TrackKey;}
                wheeled+=step;previewTime=true;
                double target=Math.Clamp(D.Elapsed+wheeled,0,D.Duration);
                position.Text=Stamp(target);bar(target/D.Duration,false);
                settle.Stop();settle.Start();
                return true;
            };
            void Thumb(bool visible)=>Fx.Fade(thumb,visible?1:0,Fx.Pointer?100:0);
            seek.MouseEnter+=(_,e)=>{PointAt(e);Thumb(true);};
            seek.MouseLeave+=(_,_)=>{if(!scrubbing){previewTime=false;Thumb(false);refresh?.Invoke();}};
            seek.MouseMove+=(_,e)=>{PointAt(e);if(thumb.Opacity==0)Thumb(true);};
            seek.PreviewMouseLeftButtonDown+=(_,e)=>{
                e.Handled=true;
                seek.Focus();
                if(!seek.CaptureMouse())return;
                settle.Stop();wheeled=0;
                scrubbing=true;trackKey=D.TrackKey;
                collapse.Stop();PointAt(e);
            };
            seek.LostMouseCapture+=(_,_)=>{
                if(!scrubbing)return;
                scrubbing=previewTime=false;Thumb(false);refresh?.Invoke();
            };
            seek.PreviewMouseLeftButtonUp+=async (_,e)=>{
                e.Handled=true;
                if(!scrubbing)return;
                PointAt(e);scrubbing=previewTime=false;seek.ReleaseMouseCapture();Thumb(false);
                if(!seek.IsMouseOver && !IsKeyboardFocusWithin)collapse.Start();
                await CommitSeek(fraction,trackKey);
            };
            seek.PreviewKeyDown+=async (_,e)=>{
                if(D.Duration<=0 || e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End))return;
                e.Handled=true;
                settle.Stop();wheeled=0;previewTime=false;
                double step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 2 : 5;
                double targetSec = e.Key switch {
                    Key.Home => 0, Key.End => D.Duration,
                    Key.Left or Key.Down => D.Elapsed - step,
                    Key.Right or Key.Up => D.Elapsed + step,
                    Key.PageDown => D.Elapsed - 15,
                    _ => D.Elapsed + 15
                };
                double target = Math.Clamp(targetSec / D.Duration, 0, 1);
                position.Text = Stamp(target * D.Duration);
                bar(target, false);
                seek.Value = target * 100;
                await CommitSeek(target, D.TrackKey);
            };
            refresh=()=>{
                if(!previewTime)position.Text=Stamp(D.Elapsed);
                double f = D.Duration>0?Math.Clamp(D.Elapsed/D.Duration,0,1):0;
                bar(f,false);
                seek.Value = f * 100;
            };
        }

        Canvas? header;
        ImageSource? headerArt;
        string headerKey="",headerLayout="";
        int direction=1;
        long directionUntil;
        public void ChangingTrack(int step)
        {
            direction=step<0?-1:1;
            directionUntil=Environment.TickCount64+2400;
        }
        Canvas Header(Canvas parent,double width,double height)
        {
            var before=header;
            string key=D.TrackKey;
            bool swap=headerLayout==layout && before!=null && headerKey!=key && D.HasMedia && headerKey!="";
            bool coverChanged=headerLayout==layout && headerKey==key && before!=null &&
                D.Art!=null && headerArt!=D.Art;
            headerArt=D.Art;
            headerKey=D.HasMedia?key:"";
            headerLayout=layout;
            var viewport=parent.At(Surface(width,height),0,0);
            viewport.ClipToBounds=true;
            viewport.IsHitTestVisible=false;
            header=viewport.At(Surface(width,height),0,0);
            if(swap && !host.preview && Fx.Enabled)
            {
                double dx=(layout=="song"?12:20)*(Environment.TickCount64<directionUntil?direction:1);
                directionUntil=0;
                // Keep the timeline and transport controls still during a track change.
                var old=before!;
                ((Canvas)old.Parent).Children.Remove(old);
                viewport.At(old,0,0);
                var offset=old.RenderTransform as TranslateTransform ?? new TranslateTransform();
                old.RenderTransform=offset;
                Fx.To(offset,TranslateTransform.XProperty,-dx,135);
                Fx.Fade(old,0,120);
                Fx.Enter(header,dx,0,225);
                Retire(viewport,old);
            }
            else if(coverChanged && !host.preview && Fx.Enabled)
            {
                // A late cover has no navigation direction. Blend just the artwork.
                var oldCover=before!.Children.OfType<Border>().FirstOrDefault();
                if(oldCover!=null)
                {
                    double x=Canvas.GetLeft(oldCover),y=Canvas.GetTop(oldCover);
                    before.Children.Remove(oldCover);
                    var layer=viewport.At(Surface(width,height),0,0);
                    layer.At(oldCover,x,y);
                    Fx.Fade(layer,0,170);
                    Retire(viewport,layer);
                }
            }
            return header;
        }
        static async void Retire(Canvas viewport,Canvas outgoing)
        {
            await Task.Delay(240);
            viewport.Children.Remove(outgoing);
        }

        void Cover(Canvas c,double x,double y,double size)
        {
            var art=c.At(Pill(size,size,"#312737",size*.255),x,y);
            if(D.Art!=null) art.Background=new ImageBrush(D.Art){Stretch=Stretch.UniformToFill};
            else
            {
                if(D.HasMedia)
                {
                    // A local file can have a title but no Windows thumbnail.
                    var accents=new[]{("#BC5379","#49275D"),("#447AC9","#26345A"),("#31A390","#163C53"),("#BA7748","#5C334C"),("#8163C4","#29285D")};
                    var colors=accents[(int)(D.Title.Aggregate(0u,(n,ch)=>unchecked(31*n+ch))%accents.Length)];
                    art.Background=new LinearGradientBrush(Ink(colors.Item1).Color,Ink(colors.Item2).Color,60);
                }
                art.Child=Icon("\uE8D6",size*.53,White);
            }
        }

        void Draw()
        {
            if (disposed || root.IsMouseCaptureWithin && !host.preview) return;
            string mode=expanded?view:notice!=null?"event":host.Focusing?"countdown":D.HasMedia?"song":"rest";
            string state=mode switch {
                "rest"=>ClockText+D.Battery+D.Wireless+history.Count+"/"+host.shelf.Count+D.MicrophoneMuted+host.awake,
                "shelf"=>string.Join("|",host.shelf.Items),
                "alerts"=>alertIndex+"/"+history.Count+"/"+host.notifications+"/"+host.EffectiveNoticeAccess()+"/"+history.FirstOrDefault()?.Title+history.FirstOrDefault()?.Text,
                "event" when notice!.Level>=0=>notice.Kind+notice.Icon+notice.Title,
                "event"=>notice!.ToString()+(notice.Kind=="media"?D.Art?.GetHashCode():0),
                "countdown" or "focus"=>FocusTime.Length+"/"+host.paused+D.Playing+D.Title+silentCount+host.Focusing+D.Art?.GetHashCode(),
                "media" or "song"=>D.TrackKey+D.Playing+D.BrowserMuted+D.CanPlay+D.CanPrevious+D.CanNext+D.Art?.GetHashCode()+D.Seekable+(int)D.Duration,
                _=>D.Silent+"/"+(D.Sound>=0)+(D.Brightness>=0)+D.WifiOn+D.PairedRadio+D.Battery+ClockText+D.MicrophoneMuted+host.awake
            };
            // The bars move about a pixel per second, so drawing faster only costs power.
            progressClock.Interval=TimeSpan.FromMilliseconds(mode=="media"?250:1000);
            progressClock.IsEnabled=!host.preview && !hidden && mode is ("media" or "song") && D.Playing && D.Duration>0;
            if(mode is not ("media" or "song") && !(mode=="event" && notice?.Kind=="media"))header=null;
            if(signature==mode+state && body!=null){refresh?.Invoke();return;}
            refresh=null;
            seekWheel=null;seekDelay?.Stop();
            var held=expanded && body?.IsKeyboardFocusWithin==true ? Keyboard.FocusedElement as UIElement : null;
            Point at=held?.TranslatePoint(default,root) ?? default;
            signature=mode+state;
            switch(mode)
            {
                case "event": EventCard(notice!);break;
                case "song": Song();break;
                case "countdown": Countdown();break;
                case "media": Player();break;
                case "focus": FocusCard();break;
                case "quick": Quick();break;
                case "alerts": Alerts();break;
                case "shelf": ShelfCard();break;
                default: Rest();break;
            }
            if(held!=null)KeepFocus(at);
        }

        // The card is built again after a change. Keyboard focus stays on the control in the same place.
        void KeepFocus(Point at)
        {
            if(body==null)return;
            body.UpdateLayout();
            UIElement? best=null;double distance=double.MaxValue;
            void Look(DependencyObject parent)
            {
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
                {
                    var child=VisualTreeHelper.GetChild(parent,i);
                    if(child is Control {Focusable:true,IsEnabled:true,IsVisible:true} control)
                    {
                        double d=(control.TranslatePoint(default,root)-at).LengthSquared;
                        if(d<distance){best=control;distance=d;}
                    }
                    Look(child);
                }
            }
            Look(body);
            best?.Focus();
        }

        void Rest()
        {
            var c=Frame(116,30,"rest");
            if (history.Count>0) c.At(Round(Tr("Bildirimler","Notifications"),"bell",()=>Expand("alerts"),27,"Transparent",Azure,15),7,1.5);
            else if (D.MicrophoneMuted==true) c.At(Round(Tr("Mikrofonu aç","Unmute microphone"),"micoff",host.ToggleMicrophone,27,"Transparent",Coral,15),7,1.5);
            else if (host.shelf.Count>0) c.At(Round(Tr("Raf","Shelf"),"tray",()=>Expand("shelf"),27,"Transparent",Azure,15),7,1.5);
            else if (host.awake) c.At(Icon("cup",15,Amber),13,7.5);
            else c.At(Icon(D.Wireless?Wifi:"offline",15,D.Wireless?White:Muted),13,7.5);
            Text(c,ClockText,32,5,51,13.5,White,true,true);
            c.At(Icon(D.Battery.Connected?"charging":D.Battery.Percent is >0 and <=20?"low":"battery",18,
                D.Battery.Connected?Mint:D.Battery.Percent<=20?Coral:White),86,6);
        }

        void Song()
        {
            var c=Frame(208,38,"song");
            var meta=Header(c,166,38);
            Cover(meta,7,6,26);
            Text(meta,D.Title,43,8,120,14);
            string icon=D.BrowserAudio!=null ? D.BrowserMuted?"\uE74F":Speaker : D.Playing?"\uE769":"\uE768";
            c.At(Round(D.BrowserAudio!=null?Tr("Tarayıcı sesi","Browser audio"):D.Playing?Tr("Duraklat","Pause"):Tr("Oynat","Play"),icon,
                ()=>host.ControlMedia(0),31,"Transparent","#F8ACCB",13),167,3.5).IsEnabled=D.CanPlay;
            if(D.Duration>0){var update=Progress(c,44,29,110,D.Elapsed/D.Duration,"#F8ACCB",2);refresh=()=>update(D.Duration>0?D.Elapsed/D.Duration:0,false);}
        }

        void Countdown()
        {
            var c=Frame(D.Playing?162:126,38,D.Playing?"countdown+song":"countdown");
            var ring=Ring(c,10,8,22,Fraction,Amber);
            var clock=Text(c,FocusTime,38,FocusTime.Length>5?9:6,68,FocusTime.Length>5?14:18,Amber);
            refresh=()=>{clock.Text=FocusTime;ring(Fraction);};
            if(host.paused!=null)c.At(Icon("\uE769",11,Amber),106,13);
            if(D.Playing) Cover(c,129,7,24);
        }

        void EventCard(Notice evt)
        {
            if (evt.Level>=0)
            {
                var c=Frame(246,61,"level");
                c.At(Icon(evt.Icon,17,evt.Accent),20,13);
                Text(c,evt.Title,46,11,128,13,evt.Accent);
                var number=Text(c,Percent(evt.Level),181,11,48,13,evt.Accent);
                number.TextAlignment=TextAlignment.Right;
                var bar=Progress(c,21,39,204,evt.Level/100d,evt.Accent,6);
                refresh=()=>{if(notice!=null){number.Text=Percent(notice.Level);bar(notice.Level/100d,true);}};
                return;
            }
            bool art=evt.Kind=="media" && D.HasMedia;
            var card=Frame(334,66,"message");
            var info=evt.Kind=="media"?Header(card,289,66):card;
            if (art) Cover(info,14,12,42);
            else
            {
                var disc=info.At(Pill(40,40,"#202126"),14,13);
                disc.Child=Icon(evt.Icon,21,evt.Accent);
            }
            Text(info,evt.Title,67,11,212,15,evt.Accent);
            Text(info,evt.Text,67,34,218,13,"#D0D0D5",false);
            card.At(Round(Tr("Bildirimi kapat","Dismiss notification"),"close",Minimize,29,Tile,Muted,11),292,18);
        }

        static int TabPosition(string name)=>name switch{"quick"=>0,"media"=>1,"focus"=>2,"alerts"=>3,"shelf"=>4,_=>-1};
        Canvas? tabBar;
        TranslateTransform tabMarker=null!;
        readonly Path[] tabIcons=new Path[5];
        int tabIndex=-1;
        void Tabs(Canvas c,double top,string active)
        {
            string[] modes=["quick","media","focus","alerts","shelf"];
            string[] icons=["\uE9E9","\uE8D6","timer","bell","tray"];
            string[] captions=[Tr("Denetimler","Controls"),Tr("Medya","Media"),Tr("Odak","Focus"),Tr("Bildirimler","Alerts"),Tr("Raf","Shelf")];
            int index=TabPosition(active);
            double target=16+44*index;
            if(tabBar==null)
            {
                tabBar=root.At(Surface(c.Width,34),(MaxW-c.Width)/2,top);
                Panel.SetZIndex(tabBar,1);
                var selection=tabBar.At(Pill(34,34,"#303036",17),0,0);
                selection.IsHitTestVisible=false;
                selection.RenderTransform=tabMarker=new TranslateTransform(target,0);
                for(int i=0;i<modes.Length;i++)
                {
                    string name=modes[i];
                    tabIcons[i]=Icon(icons[i],16,Muted);
                    tabBar.At(ActionButton(captions[i],tabIcons[i],34,34,()=>Expand(name)),16+44*i,0);
                }
                tabBar.At(Round(Tr("Kenar çubuğunu aç","Open sidebar"),"sidebar",()=>Navigate(Page.Home),34,"Transparent",Muted,16),c.Width-96,0);
                tabBar.At(Round(Tr("Küçült","Minimize"),"up",Minimize,34,Tile,White,14),c.Width-52,0);
                tabIndex=-1;
            }
            if(tabIndex==index)return;
            Fx.To(tabMarker,TranslateTransform.XProperty,target,!host.preview && Fx.Pointer?180:0,true);
            tabIndex=index;
            for(int i=0;i<modes.Length;i++)tabIcons[i].Fill=Ink(i==index?White:Muted);
        }

        void Player()
        {
            var c=Frame(366,216,"media");
            var meta=Header(c,350,79);
            Cover(meta,21,19,56);
            Text(meta,D.HasMedia?D.Title:Tr("Medya","Media"),90,22,247,17);
            Text(meta,D.HasMedia?D.Artist:Tr("Bir oynatıcı bekleniyor","Waiting for a player"),90,48,242,14,Muted,false);
            var position=Text(c,Stamp(D.Elapsed),20,86,49,11,Muted,false);
            Text(c,D.Duration>0?Stamp(D.Duration):"—",296,86,49,11,Muted,false).TextAlignment=TextAlignment.Right;
            var meter=Progress(c,71,92,224,D.Duration>0?D.Elapsed/D.Duration:0,"#F6BDDE",4);
            if(D.Seekable && D.Duration>0)BindSeek(c,position,meter);
            else refresh=()=>{position.Text=Stamp(D.Elapsed);meter(D.Duration>0?D.Elapsed/D.Duration:0,false);};
            c.At(Round(Tr("Önceki parça","Previous track"),"\uE892",()=>host.ControlMedia(-1),41,"Transparent",White,18),92,115).IsEnabled=D.CanPrevious;
            string glyph=D.BrowserAudio!=null ? D.BrowserMuted?"\uE74F":Speaker : D.Playing?"\uE769":"\uE768";
            c.At(Round(D.BrowserAudio!=null?Tr("Tarayıcı sesi","Browser audio"):D.Playing?Tr("Duraklat","Pause"):Tr("Oynat","Play"),glyph,
                ()=>host.ControlMedia(0),46,White,"#08080B",19),160,112).IsEnabled=D.CanPlay;
            c.At(Round(Tr("Sonraki parça","Next track"),"\uE893",()=>host.ControlMedia(1),41,"Transparent",White,18),233,115).IsEnabled=D.CanNext;
            Tabs(c,167,"media");
        }

        void FocusCard()
        {
            var c=Frame(366,216,"focus");
            bool running=host.Focusing;
            var caption=host.paused!=null?Tr("Duraklatıldı","Paused"):silentCount>0?Tr($"{silentCount} sessiz bildirim",$"{silentCount} quiet alerts"):Tr("Odak","Focus");
            Text(c,caption,91,31,184,13,Muted,true,true);
            var clock=Text(c,FocusTime,82,55,202,FocusTime.Length>5?36:40,White,true,true);
            var ring=Ring(c,27,46,54,Fraction,Amber,3.5);
            c.At(Round(running && host.paused==null?Tr("Duraklat","Pause"):Tr("Başlat","Start"),
                running && host.paused==null?"\uE769":"\uE768",
                ()=>{if(running)host.PauseFocus();else host.ToggleFocus();},42,Tile,Amber,17),33,52);
            c.At(Round(Tr("Odağı bitir","Stop focus"),"close",()=>{host.ToggleFocus();Minimize();},49,"#391D21",Coral,18),285,49).IsEnabled=running;
            if(!running)c.At(ActionButton(Tr("Süreyi düzenle","Edit duration"),Surface(186,77),186,77,()=>Navigate(Page.Focus)),90,29);
            var progress=Progress(c,34,135,298,Fraction,Amber,5);
            refresh=()=>{clock.Text=FocusTime;ring(Fraction);progress(Fraction,false);};
            Tabs(c,167,"focus");
        }

        void Alerts()
        {
            var c=Frame(366,216,"alerts");
            alertIndex=Math.Clamp(alertIndex,0,Math.Max(0,history.Count-1));
            if(history.Count==0)
            {
                var access = host.EffectiveNoticeAccess();
                bool active = host.notifications && access == NoticeAccess.Allowed;
                c.At(Icon(active?"bell":"quiet",27,Azure),169,28);
                string message = !host.notifications
                    ? Tr("Bildirimler kapalı","Notifications off")
                    : access == NoticeAccess.Unsupported
                        ? Tr("Bildirim erişimi desteklenmiyor","Notification access unsupported")
                        : access != NoticeAccess.Allowed
                            ? Tr("Bildirim izni gerekli","Notification access needed")
                            : Tr("Yeni bildirim yok","No new notifications");
                Text(c,message,26,67,314,17,White,true,true);
                if (host.notifications && access is NoticeAccess.Needed or NoticeAccess.Denied)
                {
                    c.At(ActionButton(Tr("İzin ver","Allow access"),Label(Tr("İzin ver","Allow access"),13),166,35,async ()=>{
                        if (access == NoticeAccess.Denied) { host.Open("ms-settings:privacy-notifications"); return; }
                        bool granted = await AllowNotifications();
                        if (granted) { ResetNotices(); Draw(); }
                        else host.Message(Tr("Bildirim izni verilmedi","Notification access denied"));
                    },Tile),100,107);
                }
                else
                    c.At(ActionButton(Tr("Ada ayarları","Island settings"),Label(Tr("Ada ayarları","Island settings"),13),166,35,()=>Navigate(Page.IslandSettings),Tile),100,107);
            }
            else
            {
                var current=history[alertIndex];
                Text(c,current.Title,22,15,248,16,White);
                Text(c,$"{alertIndex+1} / {history.Count}",277,18,68,12,Muted).TextAlignment=TextAlignment.Right;
                var text=Label(current.Text,14,"#D8D8DE",false);
                text.TextWrapping=TextWrapping.Wrap;
                text.Width=304;
                var scroll=new ScrollViewer {
                    Content=text, Width=322, Height=64, ToolTip=current.Text,
                    VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled
                };
                scroll.Resources[typeof(ScrollBar)]=Application.Current.FindResource("NearbyScroll");
                c.At(scroll,23,45);
                c.At(Round(Tr("Daha yeni","Newer"),Back,()=>{alertIndex--;Draw();},33,Tile,White,13),20,117).IsEnabled=alertIndex>0;
                c.At(Round(Tr("Daha eski","Older"),Forward,()=>{alertIndex++;Draw();},33,Tile,White,13),61,117).IsEnabled=alertIndex<history.Count-1;
                c.At(Round(Tr("Bu bildirimi kaldır","Dismiss this alert"),"close",()=>{
                    history.Remove(current);if(history.Count==0)silentCount=0;Draw();
                },33,Tile,White,13),102,117);
                c.At(ActionButton(Tr("Yalnızca adadan temizle","Clear from Island only"),Label(Tr("Hepsini temizle","Clear all"),13),148,33,()=>{
                    history.Clear();alertIndex=0;silentCount=0;Draw();
                },Tile),196,117);
            }
            Tabs(c,167,"alerts");
        }

        Slider? lightHit;
        Slider LevelHit(Canvas c,double x,bool light)
        {
            bool available = light ? D.Brightness >= 0 : D.Sound >= 0;
            var hit = new Slider {
                Width = 136, Height = 42, Minimum = 0, Maximum = 100, SmallChange = 4, LargeChange = 10,
                Value = light ? Math.Max(0, D.Brightness) : Math.Max(0, D.Sound),
                Style = (Style)Application.Current.FindResource("IslandSlider"),
                Cursor = Cursors.SizeWE,
                IsHitTestVisible = available,
                IsEnabled = available
            };
            hit.ToolTip=(light?Tr("Parlaklık","Brightness"):Tr("Ses","Volume"))+Tr(" · Sürükle veya kaydır"," · Drag or scroll");
            AutomationProperties.SetName(hit, light ? Tr("Ekran parlaklığı","Screen brightness") : Tr("Ses düzeyi","Volume"));
            c.At(hit,x,109);
            var thumb=c.At(Pill(10,10,light?Amber:White),x-5,135);
            thumb.IsHitTestVisible=false;thumb.Opacity=0;
            var offset=new TranslateTransform();
            thumb.RenderTransform=offset;
            void Apply(int n)
            {
                n = Math.Clamp(n, 0, 100);
                if(light){if(n!=D.Brightness)host.SetBrightness(n);}
                else if(n!=D.Sound || D.Silent)host.SetSound(n,false);
                hit.Value = n;
                refresh?.Invoke();
            }
            void Move(MouseEventArgs e)
            {
                offset.X=Math.Clamp(e.GetPosition(hit).X,0,hit.Width);
                if(!hit.IsMouseCaptured)return;
                Apply((int)Math.Round(100*offset.X/hit.Width));
            }
            hit.MouseEnter+=(_,e)=>{Move(e);Fx.Fade(thumb,1,Fx.Pointer?100:0);};
            hit.MouseMove+=(_,e)=>Move(e);
            hit.MouseLeave+=(_,_)=>{if(!hit.IsMouseCaptured)Fx.Fade(thumb,0,Fx.Pointer?100:0);};
            hit.PreviewMouseLeftButtonDown+=(_,e)=>{
                e.Handled=true;
                hit.Focus();
                if(!hit.CaptureMouse())return;
                collapse.Stop();Move(e);
            };
            hit.PreviewMouseLeftButtonUp+=(_,e)=>{
                e.Handled=true;
                if(!hit.IsMouseCaptured)return;
                Move(e);hit.ReleaseMouseCapture();
            };
            hit.LostMouseCapture+=(_,_)=>{
                if(!hit.IsMouseOver)Fx.Fade(thumb,0,Fx.Pointer?100:0);
                Draw();
            };
            hit.PreviewKeyDown+=(_,e)=>{
                if(e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End))return;
                e.Handled=true;
                int current = light ? D.Brightness : D.Sound;
                if (current < 0) return;
                int step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 1 : 4;
                int next = e.Key switch {
                    Key.Home => 0, Key.End => 100,
                    Key.Left or Key.Down => current - step,
                    Key.Right or Key.Up => current + step,
                    Key.PageDown => current - 10,
                    _ => current + 10
                };
                Apply(next);
            };
            return hit;
        }

        void Quick()
        {
            var c=Frame(366,216,"quick");
            Text(c,ClockText,24,14,93,23);
            var power=D.Battery;
            Text(c,power.Percent<0?Tr("Güç","Power"):Percent(power.Percent),258,21,55,14,Mint).TextAlignment=TextAlignment.Right;
            c.At(Icon(power.Connected?"charging":"battery",20,Mint),319,21);
            var actions=new (string label,string glyph,string color,Action run)[] {
                (Tr("Wi-Fi ağları","Wi-Fi networks"),Wifi,D.WifiOn?Azure:Muted,()=>Navigate(Page.WifiList)),
                (Tr("Bluetooth cihazları","Bluetooth devices"),Bt,D.PairedRadio?Azure:Muted,()=>Navigate(Page.BluetoothList)),
                (D.Silent?Tr("Sesi aç","Unmute"):Tr("Sesi kapat","Mute"),D.Silent?"\uE74F":Speaker,D.Silent?Coral:White,()=>host.SetSound(null,!D.Silent)),
                (D.MicrophoneMuted==true?Tr("Mikrofonu aç","Unmute microphone"):Tr("Mikrofonu kapat","Mute microphone"),D.MicrophoneMuted==true?"micoff":"mic",
                    D.MicrophoneMuted switch{true=>Coral,false=>White,_=>Muted},host.ToggleMicrophone),
                (host.awake?Tr("Ekran kapanabilsin","Let screen turn off"):Tr("Ekranı açık tut","Keep screen on"),"cup",host.awake?Amber:White,()=>host.KeepAwake(!host.awake)),
                (Tr("Hızlı not","Quick note"),Pen,Mint,()=>Navigate(Page.Notes)),
                (Tr("Hesap makinesi","Calculator"),"\uE8EF",Azure,()=>Navigate(Page.Calculator)),
                (Tr("Ada ayarları","Island settings"),Gear,White,()=>Navigate(Page.IslandSettings))
            };
            for(int i=0;i<actions.Length;i++)
            {
                var a=actions[i];
                c.At(Round(a.label,a.glyph,a.run,37,Tile,a.color,17),18+i*41.8,61);
            }
            var audioText=Text(c,D.Silent?Tr("Sessiz","Muted"):D.Sound<0?Tr("Ses kullanılamıyor","Audio unavailable"):Tr("Ses  ","Volume  ")+Percent(D.Sound),24,114,132,12,Muted);
            var lightText=Text(c,D.Brightness<0?Tr("Parlaklık kullanılamıyor","Brightness unavailable"):Tr("Ekran  ","Display  ")+Percent(D.Brightness),204,114,132,12,Muted);
            var audioBar=Progress(c,24,138,136,D.Silent?0:D.Sound/100d,White,4);
            var lightBar=Progress(c,204,138,136,D.Brightness/100d,Amber,4);
            var audioHit=LevelHit(c,24,false);
            lightHit=LevelHit(c,204,true);
            refresh=()=>{
                audioText.Text=D.Silent?Tr("Sessiz","Muted"):D.Sound<0?Tr("Ses kullanılamıyor","Audio unavailable"):Tr("Ses  ","Volume  ")+Percent(D.Sound);
                lightText.Text=D.Brightness<0?Tr("Parlaklık kullanılamıyor","Brightness unavailable"):Tr("Ekran  ","Display  ")+Percent(D.Brightness);
                audioBar(D.Silent?0:D.Sound/100d,!root.IsMouseCaptureWithin);
                lightBar(D.Brightness/100d,!root.IsMouseCaptureWithin);
                if (D.Sound >= 0) audioHit.Value = D.Sound;
                if (D.Brightness >= 0) lightHit.Value = D.Brightness;
            };
            Tabs(c,167,"quick");
        }
    }
}
