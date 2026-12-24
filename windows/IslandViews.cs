using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Kenar.Kit;

namespace Kenar;
internal sealed partial class Sidebar
{
    sealed partial class IslandWindow
    {
        string signature="";
        string ClockText=>host.preview?"14:38":DateTime.Now.ToString("HH:mm");
        string FocusTime=>FocusStamp(host.FocusLeft);
        double Fraction=>Math.Clamp(host.FocusLeft.TotalSeconds/host.FocusDuration.TotalSeconds,0,1);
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

        readonly System.Windows.Threading.DispatcherTimer progressClock=new(System.Windows.Threading.DispatcherPriority.Background)
            {Interval=TimeSpan.FromMilliseconds(100)};

        void BindSeek(Canvas c,TextBlock position,Action<double,bool> bar)
        {
            var seek=c.At(Pill(224,24,"Transparent"),71,82);
            seek.Cursor=System.Windows.Input.Cursors.Hand;
            var thumb=c.At(Pill(10,10,"#FFF0F9"),66,89);
            thumb.IsHitTestVisible=false;thumb.Opacity=0;
            var marker=new TranslateTransform();
            thumb.RenderTransform=marker;
            string trackKey="";
            bool previewTime=false;
            double fraction=0;
            void PointAt(System.Windows.Input.MouseEventArgs e)
            {
                previewTime=true;
                fraction=Math.Clamp(e.GetPosition(seek).X/seek.Width,0,1);
                marker.X=fraction*seek.Width;
                position.Text=Stamp(fraction*D.Duration);
                if(scrubbing)bar(fraction,false);
            }
            void Thumb(bool visible)=>Fx.Fade(thumb,visible?1:0,Fx.Pointer?100:0);
            seek.MouseEnter+=(_,e)=>{PointAt(e);Thumb(true);};
            seek.MouseLeave+=(_,_)=>{if(!scrubbing){previewTime=false;Thumb(false);refresh?.Invoke();}};
            seek.MouseMove+=(_,e)=>{PointAt(e);if(thumb.Opacity==0)Thumb(true);};
            seek.MouseLeftButtonDown+=(_,e)=>{
                e.Handled=true;
                if(!seek.CaptureMouse())return;
                scrubbing=true;trackKey=D.TrackKey;
                collapse.Stop();PointAt(e);
            };
            seek.LostMouseCapture+=(_,_)=>{
                if(!scrubbing)return;
                scrubbing=previewTime=false;Thumb(false);refresh?.Invoke();
            };
            seek.MouseLeftButtonUp+=async (_,e)=>{
                e.Handled=true;
                if(!scrubbing)return;
                PointAt(e);scrubbing=previewTime=false;seek.ReleaseMouseCapture();Thumb(false);
                if(!seek.IsMouseOver)collapse.Start();
                if(trackKey!=D.TrackKey){Draw();return;}
                if(!await D.Seek(fraction))host.Message("Oynatıcı konum değiştirmedi");
                await host.PollMedia();
            };
            refresh=()=>{
                if(!previewTime)position.Text=Stamp(D.Elapsed);
                bar(D.Duration>0?D.Elapsed/D.Duration:0,false);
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
                "rest"=>ClockText+D.Battery+D.Wireless+history.Count,
                "alerts"=>alertIndex+"/"+history.Count+"/"+history.FirstOrDefault()?.Title+history.FirstOrDefault()?.Text,
                "event" when notice!.Level>=0=>notice.Kind+notice.Icon+notice.Title,
                "event"=>notice!.ToString()+(notice.Kind=="media"?D.Art?.GetHashCode():0),
                "countdown" or "focus"=>FocusTime.Length+"/"+host.paused+D.Playing+D.Title+silentCount+host.Focusing+D.Art?.GetHashCode(),
                "media" or "song"=>D.TrackKey+D.Playing+D.BrowserMuted+D.CanPlay+D.CanPrevious+D.CanNext+D.Art?.GetHashCode()+D.Seekable+(int)D.Duration,
                _=>D.Silent+"/"+(D.Sound>=0)+(D.Brightness>=0)+D.WifiOn+D.PairedRadio+D.Battery+ClockText
            };
            progressClock.IsEnabled=!host.preview && mode is ("media" or "song") && D.Playing && D.Duration>0;
            if(mode is not ("media" or "song") && !(mode=="event" && notice?.Kind=="media"))header=null;
            if(signature==mode+state && body!=null){refresh?.Invoke();return;}
            refresh=null;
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
                default: Rest();break;
            }
        }

        void Rest()
        {
            var c=Frame(116,30,"rest");
            if (history.Count>0) c.At(Round("Bildirimler","bell",()=>Expand("alerts"),27,"Transparent",Azure,15),7,1.5);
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
            c.At(Round(D.BrowserAudio!=null?"Tarayıcı sesi":D.Playing?"Duraklat":"Oynat",icon,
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
                var number=Text(c,$"%{evt.Level}",181,11,48,13,evt.Accent);
                number.TextAlignment=TextAlignment.Right;
                var bar=Progress(c,21,39,204,evt.Level/100d,evt.Accent,6);
                refresh=()=>{if(notice!=null){number.Text=$"%{notice.Level}";bar(notice.Level/100d,true);}};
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
            card.At(Round("Bildirimi kapat","close",Minimize,29,Tile,Muted,11),292,18);
        }

        static int TabPosition(string name)=>name switch{"quick"=>0,"media"=>1,"focus"=>2,"alerts"=>3,_=>-1};
        Canvas? tabBar;
        TranslateTransform tabMarker=null!;
        readonly Path[] tabIcons=new Path[4];
        int tabIndex=-1;
        void Tabs(Canvas c,double top,string active)
        {
            string[] modes=["quick","media","focus","alerts"];
            string[] icons=["\uE9E9","\uE8D6","timer","bell"];
            string[] captions=["Denetimler","Medya","Odak","Bildirimler"];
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
                tabBar.At(Round("Kenar çubuğunu aç","sidebar",()=>Navigate(Page.Home),34,"Transparent",Muted,16),c.Width-96,0);
                tabBar.At(Round("Küçült","up",Minimize,34,Tile,White,14),c.Width-52,0);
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
            Text(meta,D.HasMedia?D.Title:"Medya",90,22,247,17);
            Text(meta,D.HasMedia?D.Artist:"Bir oynatıcı bekleniyor",90,48,242,14,Muted,false);
            var position=Text(c,Stamp(D.Elapsed),20,86,49,11,Muted,false);
            Text(c,D.Duration>0?Stamp(D.Duration):"—",296,86,49,11,Muted,false).TextAlignment=TextAlignment.Right;
            var meter=Progress(c,71,92,224,D.Duration>0?D.Elapsed/D.Duration:0,"#F6BDDE",4);
            if(D.Seekable && D.Duration>0)BindSeek(c,position,meter);
            else refresh=()=>{position.Text=Stamp(D.Elapsed);meter(D.Duration>0?D.Elapsed/D.Duration:0,false);};
            c.At(Round("Önceki parça","\uE892",()=>host.ControlMedia(-1),41,"Transparent",White,18),92,115).IsEnabled=D.CanPrevious;
            string glyph=D.BrowserAudio!=null ? D.BrowserMuted?"\uE74F":Speaker : D.Playing?"\uE769":"\uE768";
            c.At(Round(D.BrowserAudio!=null?"Tarayıcı sesi":D.Playing?"Duraklat":"Oynat",glyph,
                ()=>host.ControlMedia(0),46,White,"#08080B",19),160,112).IsEnabled=D.CanPlay;
            c.At(Round("Sonraki parça","\uE893",()=>host.ControlMedia(1),41,"Transparent",White,18),233,115).IsEnabled=D.CanNext;
            Tabs(c,167,"media");
        }

        void FocusCard()
        {
            var c=Frame(366,216,"focus");
            bool running=host.Focusing;
            var caption=host.paused!=null?"Duraklatıldı":silentCount>0?$"{silentCount} sessiz bildirim":"Odak";
            Text(c,caption,91,31,184,13,Muted,true,true);
            var clock=Text(c,FocusTime,82,55,202,FocusTime.Length>5?36:40,White,true,true);
            var ring=Ring(c,27,46,54,Fraction,Amber,3.5);
            c.At(Round(running && host.paused==null?"Duraklat":"Başlat",
                running && host.paused==null?"\uE769":"\uE768",
                ()=>{if(running)host.PauseFocus();else host.ToggleFocus();},42,Tile,Amber,17),33,52);
            c.At(Round("Odağı bitir","close",()=>{host.ToggleFocus();Minimize();},49,"#391D21",Coral,18),285,49).IsEnabled=running;
            if(!running)c.At(ActionButton("Süreyi düzenle",Surface(186,77),186,77,()=>Navigate(Page.Focus)),90,29);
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
                c.At(Icon(host.notifications?"bell":"quiet",27,Azure),169,28);
                Text(c,host.notifications?"Yeni bildirim yok":"Bildirimler kapalı",26,67,314,17,White,true,true);
                c.At(ActionButton("Ada ayarları",Label("Ada ayarları",13),166,35,()=>Navigate(Page.IslandSettings),Tile),100,107);
            }
            else
            {
                var current=history[alertIndex];
                Text(c,current.Title,22,15,248,16,White);
                Text(c,$"{alertIndex+1} / {history.Count}",277,18,68,12,Muted).TextAlignment=TextAlignment.Right;
                var text=Text(c,current.Text,23,47,318,14,"#D8D8DE",false);
                text.TextWrapping=TextWrapping.Wrap;
                text.MaxHeight=58;
                c.At(Round("Daha yeni",Back,()=>{alertIndex--;Draw();},33,Tile,White,13),20,117).IsEnabled=alertIndex>0;
                c.At(Round("Daha eski",Forward,()=>{alertIndex++;Draw();},33,Tile,White,13),61,117).IsEnabled=alertIndex<history.Count-1;
                c.At(ActionButton("Yalnızca adadan temizle",Label("Adadan temizle",13),148,33,()=>{
                    history.Clear();alertIndex=0;silentCount=0;Draw();
                },Tile),196,117);
            }
            Tabs(c,167,"alerts");
        }

        Border? lightHit;
        Border LevelHit(Canvas c,double x,bool light)
        {
            var hit=c.At(Pill(136,42,"Transparent",0),x,109);
            hit.Cursor=System.Windows.Input.Cursors.SizeWE;
            hit.ToolTip=(light?"Parlaklık":"Ses")+" · Sürükle veya kaydır";
            hit.IsHitTestVisible=light?D.Brightness>=0:D.Sound>=0;
            var thumb=c.At(Pill(10,10,light?Amber:White),x-5,135);
            thumb.IsHitTestVisible=false;thumb.Opacity=0;
            var offset=new TranslateTransform();
            thumb.RenderTransform=offset;
            void Move(System.Windows.Input.MouseEventArgs e)
            {
                offset.X=Math.Clamp(e.GetPosition(hit).X,0,hit.Width);
                if(!hit.IsMouseCaptured)return;
                int n=(int)Math.Round(100*offset.X/hit.Width);
                if(light){if(n!=D.Brightness)host.SetBrightness(n);}
                else if(n!=D.Sound || D.Silent)host.SetSound(n,false);
                refresh?.Invoke();
            }
            hit.MouseEnter+=(_,e)=>{Move(e);Fx.Fade(thumb,1,Fx.Pointer?100:0);};
            hit.MouseMove+=(_,e)=>Move(e);
            hit.MouseLeave+=(_,_)=>{if(!hit.IsMouseCaptured)Fx.Fade(thumb,0,Fx.Pointer?100:0);};
            hit.MouseLeftButtonDown+=(_,e)=>{
                e.Handled=true;
                if(!hit.CaptureMouse())return;
                collapse.Stop();Move(e);
            };
            hit.MouseLeftButtonUp+=(_,e)=>{
                e.Handled=true;
                if(!hit.IsMouseCaptured)return;
                Move(e);hit.ReleaseMouseCapture();
            };
            hit.LostMouseCapture+=(_,_)=>{
                if(!hit.IsMouseOver)Fx.Fade(thumb,0,Fx.Pointer?100:0);
                Draw();
            };
            return hit;
        }

        void Quick()
        {
            var c=Frame(366,216,"quick");
            Text(c,ClockText,24,14,93,23);
            var power=D.Battery;
            Text(c,power.Percent<0?"Güç":$"%{power.Percent}",258,21,55,14,Mint).TextAlignment=TextAlignment.Right;
            c.At(Icon(power.Connected?"charging":"battery",20,Mint),319,21);
            var actions=new (string label,string glyph,string color,Action run)[] {
                ("Wi-Fi ağları",Wifi,D.WifiOn?Azure:Muted,()=>Navigate(Page.WifiList)),
                ("Bluetooth cihazları",Bt,D.PairedRadio?Azure:Muted,()=>Navigate(Page.BluetoothList)),
                (D.Silent?"Sesi aç":"Sesi kapat",D.Silent?"\uE74F":Speaker,D.Silent?Coral:White,()=>host.SetSound(null,!D.Silent)),
                ("Ekran parlaklığı",Sun,Amber,()=>Navigate(Page.Light)),
                ("Hızlı not",Pen,Mint,()=>Navigate(Page.Notes)),
                ("Hesap makinesi","\uE8EF",Azure,()=>Navigate(Page.Calculator)),
                ("Ada ayarları",Gear,White,()=>Navigate(Page.IslandSettings))
            };
            for(int i=0;i<actions.Length;i++)
            {
                var a=actions[i];
                c.At(Round(a.label,a.glyph,a.run,39,Tile,a.color,18),18+i*48,60);
            }
            var audioText=Text(c,D.Silent?"Sessiz":D.Sound<0?"Ses kullanılamıyor":"Ses  %"+D.Sound,24,114,132,12,Muted);
            var lightText=Text(c,D.Brightness<0?"Ekran kullanılamıyor":"Ekran  %"+D.Brightness,204,114,132,12,Muted);
            var audioBar=Progress(c,24,138,136,D.Silent?0:D.Sound/100d,White,4);
            var lightBar=Progress(c,204,138,136,D.Brightness/100d,Amber,4);
            LevelHit(c,24,false);
            lightHit=LevelHit(c,204,true);
            refresh=()=>{
                audioText.Text=D.Silent?"Sessiz":D.Sound<0?"Ses kullanılamıyor":"Ses  %"+D.Sound;
                lightText.Text=D.Brightness<0?"Ekran kullanılamıyor":"Ekran  %"+D.Brightness;
                audioBar(D.Silent?0:D.Sound/100d,!root.IsMouseCaptureWithin);
                lightBar(D.Brightness/100d,!root.IsMouseCaptureWithin);
            };
            Tabs(c,167,"quick");
        }
    }
}
