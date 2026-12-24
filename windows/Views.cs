using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Kenar.Kit;

namespace Kenar;

internal sealed partial class Sidebar
{
    const string Back = "\uE76B", Forward = "\uE76C", Sun = "\uE706", Speaker = "\uE767",
        Timer = "\uE708", Gear = "\uE713", Pen = "\uE70F", Wifi = "\uE701", Bt = "\uE702";
    string CloseIcon => right ? Forward : Back;
    string OpenIcon => right ? Back : Forward;

    Meter Level(bool sound, double w, double h)
    {
        var m = new Meter(sound,w,h,
            n => { if (sound) SetSound(n,false); else SetBrightness(n); },
            () => {
                var meter = sound ? volume : light;
                if (meter == null) return;
                if ((sound ? device.Sound : device.Brightness) < 0) RetryMeter(sound);
                else if (sound) SetSound(null,!device.Silent);
                else { meter.ContextMenu!.PlacementTarget = meter; meter.ContextMenu.IsOpen = true; }
            });
        m.ContextMenu = Levels(sound);
        if (sound) volume = m; else light = m;
        return m;
    }

    void Home()
    {
        time = panel.At(Label("",33,White,true),24,66);
        date = panel.At(Label("",13.5,Muted),26,111);
        var power = Surface(84,36);
        battery = power.At(Label("",14,White,true),0,8);
        battery.Width = 43;
        battery.TextAlignment = TextAlignment.Right;
        var outline = power.At(Pill(26,14,"Transparent",4),49,11);
        outline.BorderBrush = Ink("#99999E");
        outline.BorderThickness = new Thickness(1.4);
        cell = power.At(Pill(21,9,Green,2),51.5,13.5);
        power.At(Pill(2,6,"#99999E",1),76.5,15);
        panel.At(ActionButton("Pil ve güç planları",power,90,44,()=>ShowPage(Page.Power)),199,79);
        panel.At(Round("Daralt",CloseIcon,()=>ShowPage(Page.Rail),36,Tile,White,15),296,83);

        (wifiDot,wifiState) = Row("Wi-Fi",Wifi,148,()=>SwitchRadio(true));
        (btDot,btState) = Row("Bluetooth",Bt,216,()=>SwitchRadio(false));
        SetupRadio(wifiDot,true);
        SetupRadio(btDot,false);
        var focus = Row("Odak",Timer,284,()=>ShowPage(Page.Focus),"#8064E7");
        focusState = focus.state;
        FocusMenu(focus.dot);
        panel.At(Level(true,60,188),202,146);
        panel.At(Level(false,60,188),274,146);

        panel.At(Pill(312,76,"#1C1C20",24),24,354);
        var track = Surface(160,60);
        cover = track.At(Pill(50,50,"#34343A",13),4,5);
        title = track.At(Label("",14.5,White,true),65,9);
        artist = track.At(Label("",12.5,Muted),65,32);
        title.Width = artist.Width = 94;
        mediaInfo = panel.At(ActionButton("Medya kaynakları",track,164,64,()=>ShowMenu(mediaInfo!)),31,360);
        DynamicMenu(mediaInfo,MediaMenu);
        var library = Surface(288,58);
        var disc = library.At(Pill(50,50,"#363439",13),0,4);
        disc.Child = Icon("\uE8D6",21);
        library.At(Label("Medya",15,White,true),63,7);
        library.At(Label("Kaynak seç veya dosya aç",13,Muted),63,30);
        library.At(Icon(Forward,14,Muted),261,22);
        musicFolder = panel.At(ActionButton("Medya kaynakları",library,302,66,()=>ShowMenu(musicFolder!)),29,359);
        DynamicMenu(musicFolder,MediaMenu);
        previous = panel.At(Round("Önceki parça","\uE892",()=>ControlMedia(-1),36,"Transparent",White,16),197,374);
        play = panel.At(Round("Oynat","\uE768",()=>ControlMedia(0),43,White,"#0C0C0D",19),237,370.5);
        next = panel.At(Round("Sonraki parça","\uE893",()=>ControlMedia(1),36,"Transparent",White,16),286,374);
        foreach (var command in new[]{previous,play,next}) DynamicMenu(command,MediaMenu);
        panel.At(Round("Ekran alıntısı","\uE8C6",Capture),27,449);
        panel.At(Round("Hızlı not",Pen,()=>ShowPage(Page.Notes)),92,449);
        panel.At(Round("Hesap makinesi","\uE8EF",()=>ShowPage(Page.Calculator)),157,449);
        var mixer = panel.At(Round("Ses karıştırıcısı","\uE7F6",()=>ShowPage(Page.Mixer)),222,449);
        mixer.ContextMenu = Levels(true);
        panel.At(Round("Panel ayarları",Gear,()=>ShowPage(Page.Settings)),287,449);
    }

    async void Capture()
    {
        ShowPage(Page.Handle);
        await Task.Delay(270);
        Open("ms-screenclip:");
    }

    (Button dot,TextBlock state) Row(string text,string glyph,int top,Action action,string color = "#1684F9")
    {
        var group = Surface(160,52);
        var disc = group.At(Pill(46,46,"Transparent",23),1,3);
        disc.Child = Icon(glyph,22);
        var status = group.At(Label("",13,Muted),58,26);
        group.At(Label(text,15,White,true),58,4);
        if (glyph == Timer) group.At(Icon(Forward,11,"#8A8A91"),145,20);
        var hit = ActionButton(text,group,164,56,action);
        panel.At(hit,23,top-2);
        disc.Background = Ink(color);
        hit.Tag = disc;
        return (hit,status);
    }

    void Rail()
    {
        Button Item(string name,string glyph,Action callback,string color,int y,double size=23)
        {
            var hit = panel.At(Round(name,glyph,callback,48,"Transparent",color,size),11,y);
            ToolTipService.SetPlacement(hit, right ? System.Windows.Controls.Primitives.PlacementMode.Left : System.Windows.Controls.Primitives.PlacementMode.Right);
            ToolTipService.SetHorizontalOffset(hit,right ? -12 : 12);
            ToolTipService.SetVerticalOffset(hit,5);
            return hit;
        }
        Item("Paneli aç",OpenIcon,()=>ShowPage(Page.Home),White,56,16);
        Item("Ses",device.Silent ? "\uE74F" : Speaker,()=>ShowPage(Page.Volume),White,104).ContextMenu = Levels(true);
        Item("Parlaklık",Sun,()=>ShowPage(Page.Light),Gold,152).ContextMenu = Levels(false);
        SetupRadio(Item("Wi-Fi",Wifi,()=>SwitchRadio(true),Blue,200),true);
        SetupRadio(Item("Bluetooth",Bt,()=>SwitchRadio(false),Blue,248),false);
        FocusMenu(Item("Odak",Timer,()=>ShowPage(Page.Focus),Purple,296));
        Item("Hızlı not",Pen,()=>ShowPage(Page.Notes),Green,344,21);
        Item("Kenara gizle",CloseIcon,()=>ShowPage(Page.Handle),Muted,392,15);
    }

    void Handle()
    {
        var b = ActionButton("Kenar'ı göster",Pill(3,36,"#A8A8AC",2),18,90,()=>ShowPage(Page.Rail));
        panel.At(b,0,28);
    }

    void SingleMeter(bool sound)
    {
        panel.At(Level(sound,62,198),9,57);
        panel.At(Round("Geri",CloseIcon,()=>ShowPage(Page.Rail),36,"Transparent",Muted,14),22,255);
    }

    void Heading(string text)
    {
        panel.At(Round("Geri",Back,()=>ShowPage(Page.Home),40,Tile,White,16),24,78);
        panel.At(Label(text,22,White,true),79,82);
        panel.At(Round("Daralt",CloseIcon,()=>ShowPage(Page.Rail),40,Tile,White,15),294,78);
    }

    void FocusPage()
    {
        Heading("Odak sayacı");
        remaining=panel.At(Label("",54,White,true),22,139);
        remaining.TextAlignment=TextAlignment.Center;
        remaining.Width=316;
        var hint=panel.At(Label(paused!=null?"Duraklatıldı":Focusing?"Odak zamanı":"Özel süre",14,Muted),24,214);
        hint.TextAlignment=TextAlignment.Center;hint.Width=312;
        var name=Focusing?"Bitir":"Başlat";
        var start=panel.At(ActionButton(name,Label(name,16,"#101117",true),Focusing?150:312,50,ToggleFocus,White),24,421);
        if(Focusing)
        {
            string pause=paused!=null?"Sürdür":"Duraklat";
            panel.At(ActionButton(pause,Label(pause,16,Amber,true),150,50,PauseFocus,Tile),186,421);
            panel.At(Label("Kalan süreyi değiştir",14,Muted),25,269);
            foreach(int step in new[]{-5,5})
            {
                string title=step<0?"−5 dk":"+5 dk";
                panel.At(ActionButton(title,Label(title,16,Purple,true),150,46,()=>{
                    var time=FocusLeft.Add(TimeSpan.FromMinutes(step));
                    if(time.TotalSeconds is <=0 or >=86400){Message("Süre 1 sn ile 24 saat arasında olmalı");return;}
                    if(paused!=null)paused=time;else deadline=DateTimeOffset.Now.Add(time);
                    UpdateLabels();
                },Tile),step<0?24:186,305);
            }
            return;
        }
        TextBox Field(string unit,int value,int x,int length)
        {
            var frame=panel.At(Pill(151,48,"#191A20",10),x,256);
            frame.BorderThickness=new Thickness(1);
            var t=panel.At(CreateField(unit,value.ToString("00"),78,42,22),x+4,259);
            t.MaxLength=length;
            t.GotKeyboardFocus+=(_,_)=>{frame.BorderBrush=Ink(Purple);t.SelectAll();};
            t.LostKeyboardFocus+=(_,_)=>frame.BorderBrush=null;
            t.PreviewMouseLeftButtonDown+=(_,e)=>{if(!t.IsKeyboardFocused){e.Handled=true;t.Focus();}};
            t.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;if(start.IsEnabled)ToggleFocus();}};
            panel.At(Label(unit,13,Muted),x+89,272);
            return t;
        }
        var minutes=Field("Dakika",focusMinutes,24,4);
        var seconds=Field("Saniye",focusSeconds,185,2);
        var choices=new Dictionary<int,Button>();
        int x=24;
        foreach(int n in new[]{15,25,50})
        {
            choices[n]=panel.At(ActionButton($"{n} dakika",Label($"{n} dk",15,White,true),98,41,
                ()=>{focusMinutes=n;focusSeconds=0;ShowPage(Page.Focus,false);},n==focusMinutes && focusSeconds==0?"#7456D5":Tile),x,324);
            x+=107;
        }
        void Change(object sender,TextChangedEventArgs args)
        {
            static int Read(TextBox t)=>t.Text==""?0:t.Text.All(char.IsAsciiDigit) && int.TryParse(t.Text,out int v)?v:-1;
            int m=Read(minutes),s=Read(seconds);
            bool valid=m is >=0 and <=1439 && s is >=0 and <=59 && m+s>0;
            start.IsEnabled=valid;
            hint.Text=valid?"Özel süre":s is <0 or >59?"Saniye 0–59 arasında olmalı":"1 sn ile 23 sa 59 dk 59 sn arası";
            hint.Foreground=Ink(valid?Muted:Coral);
            if(!valid)return;
            (focusMinutes,focusSeconds)=(m,s);
            foreach(var (k,b) in choices)b.Background=Ink(k==m && s==0?"#7456D5":Tile);
            UpdateLabels();
        }
        minutes.TextChanged+=Change;seconds.TextChanged+=Change;
    }

    void Notes()
    {
        Heading("Hızlı not");
        if (!noteLoaded)
        {
            try
            {
                var path = Path.Combine(Folder,"not.txt");
                note = File.Exists(path) ? File.ReadAllText(path) : "";
                canSave = noteLoaded = true;
            }
            catch (Exception) { canSave = false; }
        }
        var box = new TextBox { Width = 312, Height = 268, Text = note, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Foreground = Ink(White), Background = Brushes.Transparent,
            FontSize = 16, BorderThickness = new Thickness(0), Padding = new Thickness(16),
            CaretBrush = Ink(White), IsReadOnly = !canSave };
        AutomationProperties.SetName(box,"Not");
        panel.At(Pill(312,268,Tile),24,149);
        panel.At(box,24,149);
        saveState = panel.At(Label(canSave ? "Bu bilgisayara kaydedilir" : "Not açılamadı",13,Muted),28,447);
        panel.At(Round("Tümünü kopyala","\uE8C8",()=>{
            try { if (note.Length > 0) { Clipboard.SetText(note); Message("Kopyalandı"); } }
            catch (Exception) { Message("Panoya erişilemedi"); }
        },42),289,435);
        var status = saveState;
        box.TextChanged += (_,_)=>{
            note = box.Text;
            noteDirty = true;
            status.Text = "Kaydediliyor…";
            noteDelay.Stop();
            noteDelay.Start();
        };
        box.Loaded += (_,_)=>{ box.Focus(); box.CaretIndex = box.Text.Length; };
    }

    void Settings()
    {
        Heading("Panel ayarları");
        panel.At(Label("Ekran kenarı",14,Muted,true),26,133);
        foreach (var side in new[] {false,true})
        {
            var name=side?"Sağ":"Sol";
            panel.At(ActionButton(name,Label(name,15,right==side?"#111114":White,true),151,40,
                ()=>{right=side;Preferences();},right==side?White:Tile),side?185:24,161);
        }
        OptionRow(212,"Odak kaybında daralt",autoHide,()=>autoHide=!autoHide);
        OptionRow(266,"Üzerine gelince aç",hoverEnabled,()=>hoverEnabled=!hoverEnabled);
        OptionRow(320,"Hareketi azalt",Fx.Reduce,()=>Fx.Reduce=!Fx.Reduce);
        panel.At(ActionButton("Dinamik Ada",Label("Dinamik Ada",15,White,true),312,45,()=>ShowPage(Page.IslandSettings),Tile),24,375);
        panel.At(ActionButton("Kenara gizle",Label("Kenara gizle",14),151,44,()=>ShowPage(Page.Handle),Tile),24,440);
        panel.At(ActionButton("Kenar'ı kapat",Label("Kenar'ı kapat",14,"#FF8284",true),151,44,Close,Tile),185,440);
    }

    void UpdateLabels()
    {
        island?.Observe();
        var now = preview ? new DateTime(2026,12,22,14,38,0) : DateTime.Now;
        var left = FocusLeft;
        var span = FocusStamp(left);
        if (remaining != null) remaining.Text = span;
        volume?.Display(device.Sound,device.Silent);
        light?.Display(device.Brightness);
        if (page != Page.Home) return;
        time!.Text = now.ToString("HH:mm");
        date!.Text = now.ToString("d MMMM dddd",Turkish);
        wifiState!.Text = device.Wifi;
        btState!.Text = device.Bluetooth;
        focusState!.Text = !Focusing && focusSeconds==0 ? $"{focusMinutes} dk" : span;
        ((Border)wifiDot!.Tag).Background = Ink(device.WifiOn || device.Wireless ? "#1285FC" : Tile);
        ((Border)btDot!.Tag).Background = Ink(device.PairedRadio ? "#1285FC" : Tile);
        Describe(wifiDot,(device.WifiOn ? "Wi-Fi’yi kapat" : "Wi-Fi’yi aç")+" · Sağ tıkla ağları gör");
        Describe(btDot,(device.PairedRadio ? "Bluetooth’u kapat" : "Bluetooth’u aç")+" · Sağ tıkla cihazları gör");
        var p = device.Battery;
        battery!.Text = p.Percent < 0 ? "Güç" : $"%{p.Percent}";
        cell!.Width = p.Percent < 0 ? 0 : 21*p.Percent/100d;
        cell.Background = Ink(p.Saving ? Gold : p.Percent <= 15 && !p.Connected ? "#FF5657" : Green);
        var power = (Canvas)cell.Parent;
        Describe((Button)power.Parent, p.Percent < 0 ? "Güç ayarları" : $"%{p.Percent} · " + (p.Connected ? "Prize bağlı" : "Pilde"));
        bool hasMedia = device.HasMedia;
        musicFolder!.Visibility = hasMedia ? Visibility.Collapsed : Visibility.Visible;
        mediaInfo!.Visibility = previous!.Visibility = next!.Visibility = play!.Visibility =
            hasMedia ? Visibility.Visible : Visibility.Collapsed;
        if (!hasMedia) return;
        Describe(mediaInfo!,device.Title+" · "+device.Artist+"   /   Kaynak seç");
        title!.Text = device.Title;
        artist!.Text = device.Artist;
        if (cover!.Tag != device.Art || cover.Tag == null && cover.Child == null)
        {
            cover.Tag = device.Art;
            cover.Background = device.Art == null ? Ink("#35343B") : new ImageBrush(device.Art) { Stretch=Stretch.UniformToFill };
            cover.Child = device.Art == null ? Icon("\uE8D6",21) : null;
        }
        previous!.IsEnabled = device.CanPrevious;
        next!.IsEnabled = device.CanNext;
        play!.IsEnabled = device.CanPlay;
        string glyph = device.BrowserAudio != null ? device.BrowserMuted ? "\uE74F" : Speaker :
            device.Playing ? "\uE769" : "\uE768";
        if (!Equals(play.Tag,glyph)) { play.Tag = glyph; play.Content = Icon(glyph,18,"#131317"); }
        Describe(play,device.BrowserAudio != null ? device.BrowserMuted ? "Tarayıcı sesini aç" : "Tarayıcıyı sessize al" :
            device.Playing ? "Duraklat" : "Oynat");
    }
}
