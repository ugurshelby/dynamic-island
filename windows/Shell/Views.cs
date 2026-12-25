using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Isoletta.Kit;

namespace Isoletta;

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
        date.Width = 170;
        var power = Surface(84,36);
        battery = power.At(Label("",14,White,true),0,8);
        battery.Width = 43;
        battery.TextAlignment = TextAlignment.Right;
        var outline = power.At(Pill(26,14,"Transparent",4),49,11);
        outline.BorderBrush = Ink("#99999E");
        outline.BorderThickness = new Thickness(1.4);
        cell = power.At(Pill(21,9,Green,2),51.5,13.5);
        power.At(Pill(2,6,"#99999E",1),76.5,15);
        panel.At(ActionButton(Tr("Pil ve güç planları","Battery and power plans"),power,90,44,()=>ShowPage(Page.Power)),199,79);
        panel.At(Round(Tr("Daralt","Collapse"),CloseIcon,()=>ShowPage(Page.Rail),36,Tile,White,15),296,83);

        (wifiDot,wifiState) = Row("Wi-Fi",Wifi,148,()=>SwitchRadio(true));
        (btDot,btState) = Row("Bluetooth",Bt,216,()=>SwitchRadio(false));
        SetupRadio(wifiDot,true);
        SetupRadio(btDot,false);
        var focus = Row(Tr("Odak","Focus"),Timer,284,()=>ShowPage(Page.Focus),"#8064E7");
        focusState = focus.state;
        FocusMenu(focus.dot);
        panel.At(Level(true,60,188),202,146);
        panel.At(Level(false,60,188),274,146);

        panel.At(Pill(312,76,"#1C1C20",24),24,354);
        var track = Surface(183,60);
        cover = track.At(Pill(46,46,"#34343A",12),3,7);
        title = track.At(Label("",14.5,White,true),57,9);
        artist = track.At(Label("",12.5,Muted),57,32);
        title.Width = artist.Width = 124;
        mediaInfo = panel.At(ActionButton(Tr("Medya kaynakları","Media sources"),track,187,64,()=>ShowMenu(mediaInfo!)),29,360);
        DynamicMenu(mediaInfo,MediaMenu);
        var library = Surface(288,58);
        var disc = library.At(Pill(50,50,"#363439",13),0,4);
        disc.Child = Icon("\uE8D6",21);
        library.At(Label(Tr("Medya","Media"),15,White,true),63,7);
        library.At(Label(Tr("Kaynak seç veya dosya aç","Choose source or open file"),13,Muted),63,30);
        library.At(Icon(Forward,14,Muted),261,22);
        musicFolder = panel.At(ActionButton(Tr("Medya kaynakları","Media sources"),library,302,66,()=>ShowMenu(musicFolder!)),29,359);
        DynamicMenu(musicFolder,MediaMenu);
        previous = panel.At(Round(Tr("Önceki parça","Previous track"),"\uE892",()=>ControlMedia(-1),32,"Transparent",White,15),220,376);
        play = panel.At(Round(Tr("Oynat","Play"),"\uE768",()=>ControlMedia(0),38,White,"#0C0C0D",17),254,373);
        next = panel.At(Round(Tr("Sonraki parça","Next track"),"\uE893",()=>ControlMedia(1),32,"Transparent",White,15),294,376);
        foreach (var command in new[]{previous,play,next}) DynamicMenu(command,MediaMenu);
        toolRow = panel.At(Surface(316,46),24,449);
        DrawTools();
    }

    void DrawTools()
    {
        toolRow!.Children.Clear();
        var tools = new List<Button> {
            Round(Tr("Ekran alıntısı","Screenshot"),"\uE8C6",Capture),
            Round(Tr("Hızlı not","Quick note"),Pen,()=>ShowPage(Page.Notes)),
            Round(Tr("Hesap makinesi","Calculator"),"\uE8EF",()=>ShowPage(Page.Calculator)),
            Round(Tr("Ses karıştırıcısı","Volume mixer"),"\uE7F6",()=>ShowPage(Page.Mixer)),
            Round(Tr("Panel ayarları","Panel settings"),Gear,()=>ShowPage(Page.Settings)) };
        tools[3].ContextMenu = Levels(true);
        if (aiTools.Length > 0) tools.Insert(4,Round(Tr("AI limitleri","AI limits"),"gauge",()=>ShowPage(Page.Usage)));
        double size = tools.Count > 5 ? 43 : 46, start = tools.Count > 5 ? 0 : 3;
        for (int i=0; i<tools.Count; i++)
        {
            tools[i].Width = tools[i].Height = size;
            toolRow.At(tools[i],start+i*(309-start-size)/(tools.Count-1),(46-size)/2);
        }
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
        double textWidth = glyph == Timer ? 84 : 98;
        var status = group.At(Label("",13,Muted),58,26);
        status.Width = textWidth;
        var caption = group.At(Label(text,15,White,true),58,4);
        caption.Width = textWidth;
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
        Item(Tr("Paneli aç","Open panel"),OpenIcon,()=>ShowPage(Page.Home),White,56,16);
        Item(Tr("Ses","Volume"),device.Silent ? "\uE74F" : Speaker,()=>ShowPage(Page.Volume),White,104).ContextMenu = Levels(true);
        Item(Tr("Parlaklık","Brightness"),Sun,()=>ShowPage(Page.Light),Gold,152).ContextMenu = Levels(false);
        SetupRadio(Item("Wi-Fi",Wifi,()=>SwitchRadio(true),Blue,200),true);
        SetupRadio(Item("Bluetooth",Bt,()=>SwitchRadio(false),Blue,248),false);
        FocusMenu(Item(Tr("Odak","Focus"),Timer,()=>ShowPage(Page.Focus),Purple,296));
        Item(Tr("Hızlı not","Quick note"),Pen,()=>ShowPage(Page.Notes),Green,344,21);
        Item(Tr("Kenara gizle","Hide to edge"),CloseIcon,()=>ShowPage(Page.Handle),Muted,392,15);
    }

    void Handle()
    {
        var b = ActionButton(Tr("Isoletta'yı göster","Show Isoletta"),Pill(3,36,"#A8A8AC",2),18,90,()=>ShowPage(Page.Rail));
        panel.At(b,0,28);
    }

    void SingleMeter(bool sound)
    {
        panel.At(Level(sound,62,198),9,57);
        panel.At(Round(Tr("Geri","Back"),CloseIcon,()=>ShowPage(Page.Rail),36,"Transparent",Muted,14),22,255);
    }

    void Heading(string text,Action? back=null)
    {
        panel.At(Round(Tr("Geri","Back"),Back,back??(()=>ShowPage(Page.Home)),40,Tile,White,16),24,78);
        panel.At(Label(text,22,White,true),79,82);
        panel.At(Round(Tr("Daralt","Collapse"),"close",()=>ShowPage(Page.Rail),40,Tile,White,13),294,78);
    }

    void FocusPage()
    {
        Heading(Tr("Odak sayacı","Focus timer"));
        remaining=panel.At(Label("",54,White,true),22,139);
        remaining.TextAlignment=TextAlignment.Center;
        remaining.Width=316;
        var hint=panel.At(Label(paused!=null?Tr("Duraklatıldı","Paused"):Focusing?Tr("Odak zamanı","Focus time"):Tr("Özel süre","Custom duration"),14,Muted),24,214);
        hint.TextAlignment=TextAlignment.Center;hint.Width=312;
        var name=Focusing?Tr("Bitir","Stop"):Tr("Başlat","Start");
        var start=panel.At(ActionButton(name,Label(name,16,"#101117",true),Focusing?150:312,50,ToggleFocus,White),24,421);
        if(Focusing)
        {
            string pause=paused!=null?Tr("Sürdür","Resume"):Tr("Duraklat","Pause");
            panel.At(ActionButton(pause,Label(pause,16,Amber,true),150,50,PauseFocus,Tile),186,421);
            panel.At(Label(Tr("Kalan süreyi değiştir","Adjust remaining time"),14,Muted),25,269);
            foreach(int step in new[]{-5,5})
            {
                string title=step<0?Tr("−5 dk","−5 min"):Tr("+5 dk","+5 min");
                panel.At(ActionButton(title,Label(title,16,Purple,true),150,46,()=>{
                    var time=FocusLeft.Add(TimeSpan.FromMinutes(step));
                    if(Math.Ceiling(time.TotalSeconds) is <=0 or >=86400){Message(Tr("Süre 1 sn ile 24 saat arasında olmalı","Duration must be between 1 sec and 24 hours"));return;}
                    if(step>0)focusTotal=TimeSpan.FromSeconds(Math.Max(focusTotal.TotalSeconds+step*60,time.TotalSeconds));
                    else if(time>focusTotal)focusTotal=time;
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
        var minutes=Field(Tr("Dakika","Minutes"),focusMinutes,24,4);
        var seconds=Field(Tr("Saniye","Seconds"),focusSeconds,185,2);
        var choices=new Dictionary<int,Button>();
        int x=24;
        foreach(int n in new[]{15,25,50})
        {
            int preset=n;
            string uid="focus-"+preset;
            var btn=panel.At(ActionButton(Tr($"{preset} dakika",$"{preset} minutes"),Label(Tr($"{preset} dk",$"{preset} min"),15,White,true),98,41,
                ()=>{
                    bool keyboard=InputManager.Current.MostRecentInputDevice is KeyboardDevice;
                    focusMinutes=preset;focusSeconds=0;ShowPage(Page.Focus,false);
                    if(keyboard)FocusByUid(uid);
                },preset==focusMinutes && focusSeconds==0?"#7456D5":Tile),x,324);
            btn.Uid=uid;
            choices[preset]=btn;
            x+=107;
        }
        void Change(object sender,TextChangedEventArgs args)
        {
            static int Read(TextBox t)=>t.Text==""?0:t.Text.All(char.IsAsciiDigit) && int.TryParse(t.Text,out int v)?v:-1;
            int m=Read(minutes),s=Read(seconds);
            bool valid=m is >=0 and <=1439 && s is >=0 and <=59 && m+s>0;
            start.IsEnabled=valid;
            hint.Text=valid?Tr("Özel süre","Custom duration"):s is <0 or >59?Tr("Saniye 0–59 arasında olmalı","Seconds must be 0–59"):Tr("1 sn ile 23 sa 59 dk 59 sn arası","Between 1 sec and 23 hr 59 min 59 sec");
            hint.Foreground=Ink(valid?Muted:Coral);
            if(!valid)return;
            (focusMinutes,focusSeconds)=(m,s);
            foreach(var (k,b) in choices)b.Background=Ink(k==m && s==0?"#7456D5":Tile);
            UpdateLabels();
        }
        minutes.TextChanged+=Change;seconds.TextChanged+=Change;
    }

    TextBox? noteBox;
    Border? noteFrame;
    Canvas? noteRecovery;

    void ShowNoteRecovery()
    {
        if (page != Page.Notes || noteBox == null || noteFrame == null || noteRecovery != null) return;
        noteBox.Height = noteFrame.Height = 224;
        noteRecovery = panel.At(Surface(312, 36), 24, 384);
        bool quit = quitting;
        noteRecovery.At(ActionButton(Tr("Tekrar dene","Retry"), Label(Tr("Tekrar dene","Retry"), 13.5, White, true), 148, 36, () => {
            if (SaveNote() && quit) Close();
        }, Tile), 0, 0);
        string leave = quit ? Tr("Kaydetmeden kapat","Quit without saving") : Tr("Kaydetmeden çık","Leave without saving");
        noteRecovery.At(ActionButton(leave, Label(leave, 13.5, Coral, true), 156, 36, () => {
            noteDirty = noteLoaded = false; // the next visit reads the saved file again
            if (quit) { forceClose = true; Close(); return; }
            ShowPage(Page.Home);
        }, Tile), 156, 0);
    }

    void HideNoteRecovery()
    {
        if (noteRecovery != null)
        {
            panel.Children.Remove(noteRecovery);
            noteRecovery = null;
        }
        if (noteBox != null) noteBox.Height = 268;
        if (noteFrame != null) noteFrame.Height = 268;
    }

    void Notes()
    {
        Heading(Tr("Hızlı not","Quick note"));
        // Nothing is waiting to be saved, so show what another session may have written since.
        if (!noteLoaded || !noteDirty && !preview)
        {
            try
            {
                var path = Path.Combine(Folder,"not.txt");
                note = File.Exists(path) ? File.ReadAllText(path) : "";
                noteSaved = note;
                canSave = noteLoaded = true;
            }
            catch (Exception) { canSave = false; }
        }
        var box = new TextBox { Width = 312, Height = 268, Text = note, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Foreground = Ink(White), Background = Brushes.Transparent,
            FontSize = 16, BorderThickness = new Thickness(0), Padding = new Thickness(16),
            CaretBrush = Ink(White), IsReadOnly = !canSave };
        AutomationProperties.SetName(box,Tr("Not","Note"));
        noteFrame = panel.At(Pill(312,268,Tile),24,149);
        noteBox = panel.At(box,24,149);
        saveState = panel.At(Label(canSave ? Tr("Bu bilgisayara kaydedilir","Saved on this PC") : Tr("Not açılamadı","Could not open note"),13,Muted),28,447);
        AutomationProperties.SetLiveSetting(saveState, AutomationLiveSetting.Polite);
        panel.At(Round(Tr("Tümünü kopyala","Copy all"),"\uE8C8",()=>{
            try { if (note.Length > 0) { Clipboard.SetText(note); Message(Tr("Kopyalandı","Copied")); } }
            catch (Exception) { Message(Tr("Panoya erişilemedi","Could not access clipboard")); }
        },42),289,435);
        box.TextChanged += (_,_)=>{
            note = box.Text;
            noteDirty = true;
            if (quitting) { quitting = false; HideNoteRecovery(); }
            SetSaveState(Tr("Kaydediliyor…","Saving…"));
            noteDelay.Stop();
            noteDelay.Start();
        };
        box.Loaded += (_,_)=>{ box.Focus(); box.CaretIndex = box.Text.Length; };
    }

    void FocusByUid(string uid)
    {
        static FrameworkElement? Find(DependencyObject parent, string id)
        {
            if (parent is FrameworkElement fe && fe.Uid == id) return fe;
            if (parent is Panel p)
                foreach (UIElement child in p.Children)
                    if (Find(child, id) is { } hit) return hit;
            if (parent is ContentControl cc && cc.Content is DependencyObject content)
                return Find(content, id);
            return null;
        }
        Find(panel, uid)?.Focus();
    }

    void Settings()
    {
        Heading(Tr("Panel ayarları","Panel settings"));
        var list = ListArea(130, 362);

        void AddSection(string caption)
        {
            var header = Label(caption, 14, Muted, true);
            header.Margin = new Thickness(2, 0, 0, 6);
            list.Children.Add(header);
        }

        AddSection(Tr("Ekran kenarı","Screen edge"));
        var sides = Surface(300, 40);
        sides.HorizontalAlignment = HorizontalAlignment.Left;
        sides.Margin = new Thickness(0, 0, 0, 12);
        foreach (var side in new[] {false, true})
        {
            var name = side ? Tr("Sağ","Right") : Tr("Sol","Left");
            string uid = side ? "side-right" : "side-left";
            var button = ActionButton(name, Label(name, 15, right == side ? "#111114" : White, true), 145, 40,
                () => {
                    bool keyboard = InputManager.Current.MostRecentInputDevice is KeyboardDevice;
                    right = side;
                    Preferences();
                    if (keyboard) FocusByUid(uid);
                }, right == side ? White : Tile);
            button.Uid = uid;
            sides.At(button, side ? 155 : 0, 0);
        }
        list.Children.Add(sides);

        AddSection(Tr("Dil","Language"));
        var langs = Surface(300, 40);
        langs.HorizontalAlignment = HorizontalAlignment.Left;
        langs.Margin = new Thickness(0, 0, 0, 12);
        var langChoices = new (string Code, string Name)[] {
            ("auto", Tr("Otomatik","Auto")),
            ("tr", "Türkçe"),
            ("en", "English")
        };
        for (int i = 0; i < langChoices.Length; i++)
        {
            var (code, name) = langChoices[i];
            bool selected = Locale.Choice == code;
            string uid = "lang-" + code;
            var button = ActionButton(name, Label(name, 14, selected ? "#111114" : White, true), 96, 40,
                () => {
                    bool keyboard = InputManager.Current.MostRecentInputDevice is KeyboardDevice;
                    Locale.Choice = code;
                    ApplyLanguage(keyboard ? uid : null);
                    SavePreferences();
                }, selected ? White : Tile);
            button.Uid = uid;
            langs.At(button, i * 102, 0);
        }
        list.Children.Add(langs);

        void AddOption(string uid, string label, bool on, Func<Task<string?>> change, string? tipExtra = null)
        {
            var button = MakeOptionButton(uid, label, on, change, 300, tipExtra);
            button.HorizontalAlignment = HorizontalAlignment.Left;
            button.Margin = new Thickness(0, 0, 0, 8);
            list.Children.Add(button);
        }

        void AddToggle(string uid, string label, bool on, Action change) =>
            AddOption(uid, label, on, () => { change(); return Task.FromResult<string?>(null); });

        bool autoStart = !preview && Startup.IsAutoStartEnabled();
        AddOption("opt-startup", Tr("Windows ile başlat","Start with Windows"), autoStart,
            () => Task.FromResult(preview || profile != null ? null : Startup.SetAutoStart(!autoStart)));
        AddToggle("opt-autohide", Tr("Arka plana geçince daralt","Collapse on focus loss"), autoHide, () => autoHide = !autoHide);
        AddToggle("opt-hover", Tr("Üzerine gelince aç","Open on hover"), hoverEnabled, () => hoverEnabled = !hoverEnabled);
        AddToggle("opt-motion", Tr("Hareketi azalt","Reduce motion"), Fx.Reduce, () => Fx.Reduce = !Fx.Reduce);
        AddOption("opt-hotkeys", Tr("Klavye kısayolları","Keyboard shortcuts"), hotkeysEnabled,
            () => {
                hotkeysEnabled = !hotkeysEnabled;
                return Task.FromResult(ApplyHotKeys());
            }, "Ctrl+Alt+K · Ctrl+Alt+A · Ctrl+Alt+M");
        if (aiTools.Length > 0)
            AddToggle("opt-usage", Tr("AI limit uyarısı","AI limit alerts"), usageAlerts, () => { usageAlerts = !usageAlerts; WatchUsage(); });

        var islandButton = ActionButton(Tr("Ada ayarları","Island settings"), Label(Tr("Ada ayarları","Island settings"), 15, White, true), 300, 45, () => ShowPage(Page.IslandSettings), Tile);
        islandButton.HorizontalAlignment = HorizontalAlignment.Left;
        islandButton.Margin = new Thickness(0, 4, 0, 10);
        list.Children.Add(islandButton);

        string update = Tr("Güncellemeleri denetle","Check for updates");
        var updateRow = Surface(272, 20);
        updateRow.At(Label(update, 14, White, true), 0, 0);
        var installed = updateRow.At(Label(Updates.Current.ToString(3), 13, Muted), 212, 1);
        installed.Width = 60; installed.TextAlignment = TextAlignment.Right;
        var updateButton = ActionButton(update, updateRow, 300, 45, CheckForUpdate, Tile);
        updateButton.HorizontalAlignment = HorizontalAlignment.Left;
        updateButton.Margin = new Thickness(0, 0, 0, 10);
        list.Children.Add(updateButton);

        var actions = Surface(300, 44);
        actions.HorizontalAlignment = HorizontalAlignment.Left;
        actions.Margin = new Thickness(0, 0, 0, 4);
        actions.At(ActionButton(Tr("Kenara gizle","Hide to edge"), Label(Tr("Kenara gizle","Hide to edge"), 14), 145, 44, () => ShowPage(Page.Handle), Tile), 0, 0);
        actions.At(ActionButton(Tr("Isoletta'yı kapat","Quit Isoletta"), Label(Tr("Isoletta'yı kapat","Quit Isoletta"), 14, "#FF8284", true), 145, 44, Close, Tile), 155, 0);
        list.Children.Add(actions);

        if (settingsScroll > 0 && list.Parent is ScrollViewer sv) sv.ScrollToVerticalOffset(settingsScroll);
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
        if (powerLevel != null)
        {
            var state = device.Battery;
            powerLevel.Text = state.Percent < 0 ? Tr("Güç","Power") : Percent(state.Percent);
            powerDetail!.Text = (state.Connected ? Tr("Prize bağlı","Plugged in") : Tr("Pilde","On battery")) + (state.Saving ? Tr(" · Tasarruf açık"," · Battery saver on") : "");
        }
        if (page != Page.Home) return;
        time!.Text = now.ToString("HH:mm");
        date!.Text = now.ToString(Tr("d MMMM dddd","dddd, MMM d"),Locale.Culture);
        wifiState!.Text = device.Wifi;
        btState!.Text = device.Bluetooth;
        focusState!.Text = !Focusing && focusSeconds==0 ? Tr($"{focusMinutes} dk",$"{focusMinutes} min") : span;
        ((Border)wifiDot!.Tag).Background = Ink(device.WifiOn || device.Wireless ? "#1285FC" : Tile);
        ((Border)btDot!.Tag).Background = Ink(device.PairedRadio ? "#1285FC" : Tile);
        Describe(wifiDot,(device.WifiOn ? Tr("Wi-Fi’yi kapat","Turn off Wi-Fi") : Tr("Wi-Fi’yi aç","Turn on Wi-Fi"))+Tr(" · Sağ tıkla ağları gör"," · Right-click for networks"));
        Describe(btDot,(device.PairedRadio ? Tr("Bluetooth’u kapat","Turn off Bluetooth") : Tr("Bluetooth’u aç","Turn on Bluetooth"))+Tr(" · Sağ tıkla cihazları gör"," · Right-click for devices"));
        var p = device.Battery;
        battery!.Text = p.Percent < 0 ? Tr("Güç","Power") : Percent(p.Percent);
        cell!.Width = p.Percent < 0 ? 0 : 21*p.Percent/100d;
        cell.Background = Ink(p.Saving ? Gold : p.Percent <= 15 && !p.Connected ? "#FF5657" : Green);
        var power = (Canvas)cell.Parent;
        Describe((Button)power.Parent, p.Percent < 0 ? Tr("Güç ayarları","Power settings") : Percent(p.Percent) + " · " + (p.Connected ? Tr("Prize bağlı","Plugged in") : Tr("Pilde","On battery")));
        bool hasMedia = device.HasMedia;
        musicFolder!.Visibility = hasMedia ? Visibility.Collapsed : Visibility.Visible;
        mediaInfo!.Visibility = previous!.Visibility = next!.Visibility = play!.Visibility =
            hasMedia ? Visibility.Visible : Visibility.Collapsed;
        if (!hasMedia) return;
        Describe(mediaInfo!,device.Title+" · "+device.Artist+"   /   "+Tr("Kaynak seç","Choose source"));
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
        Describe(play,device.BrowserAudio != null ? device.BrowserMuted ? Tr("Tarayıcı sesini aç","Unmute browser") : Tr("Tarayıcıyı sessize al","Mute browser") :
            device.Playing ? Tr("Duraklat","Pause") : Tr("Oynat","Play"));
    }
}
