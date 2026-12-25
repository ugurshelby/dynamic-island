using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static Isoletta.Kit;

namespace Isoletta;

internal sealed partial class Sidebar
{
    static void DynamicMenu(Button b,Func<ContextMenu> build)
    {
        var menu = new ContextMenu();
        menu.Items.Add(new MenuItem { Header = "…" });
        menu.Opened += (_,_)=>{
            var fresh = build();
            menu.Items.Clear();
            while (fresh.Items.Count>0)
            {
                var item = fresh.Items[0];
                fresh.Items.RemoveAt(0);
                menu.Items.Add(item);
            }
        };
        b.ContextMenu = menu;
    }

    static void ShowMenu(Button b)
    {
        if (b.ContextMenu == null) return;
        b.ContextMenu.PlacementTarget = b;
        b.ContextMenu.Placement = PlacementMode.Bottom;
        b.ContextMenu.IsOpen = true;
    }

    async void RetryMeter(bool sound)
    {
        if (!sound)
        {
            await Task.Run(Hardware.ResetBrightness);
            lastBrightnessPoll = 0;
        }
        await Poll(true);
        if ((sound ? device.Sound : device.Brightness) < 0)
            Message(sound ? Tr("Ses çıkışı bulunamadı","No audio output found") : Hardware.DisplayError);
    }

    ContextMenu Levels(bool sound)
    {
        void Preset(int n)
        {
            if (sound) SetSound(n,false); else SetBrightness(n);
        }
        var menu = Menu((sound ? Tr("Ses düzeyi","Volume") : Tr("Parlaklık","Brightness"),null),(Percent(25),()=>Preset(25)),
            (Percent(50),()=>Preset(50)),(Percent(75),()=>Preset(75)),(Percent(100),()=>Preset(100)),
            (Tr("Yeniden algıla","Detect again"),()=>RetryMeter(sound)));
        if (sound)
        {
            var mixer = new MenuItem { Header = Tr("Ses karıştırıcısı","Volume mixer") };
            mixer.Click += (_,_)=>ShowPage(Page.Mixer);
            menu.Items.Add(mixer);
        }
        return menu;
    }

    void FocusMenu(Button b)
    {
        DynamicMenu(b,()=>{
            void Start(int minutes)
            {
                if (Focusing) return;
                focusMinutes = minutes;focusSeconds=0;SavePreferences();
                focusTotal = FocusDuration;
                deadline = DateTimeOffset.Now.AddMinutes(minutes);
                UpdateLabels();
                Message(Tr($"{minutes} dakikalık odak başladı",$"{minutes}-minute focus started"));
            }
            return Focusing
                ? Menu((Tr("Sayacı göster","Show timer"),()=>ShowPage(Page.Focus)),(paused==null ? Tr("Duraklat","Pause") : Tr("Sürdür","Resume"),PauseFocus),(Tr("Odağı bitir","Stop focus"),ToggleFocus))
                : Menu((Tr("Odak başlat","Start focus"),null),(Tr("15 dakika","15 minutes"),()=>Start(15)),(Tr("25 dakika","25 minutes"),()=>Start(25)),(Tr("50 dakika","50 minutes"),()=>Start(50)),(Tr("Özel süre","Custom duration"),()=>ShowPage(Page.Focus)));
        });
    }

    async void SwitchRadio(bool wifi)
    {
        if (preview || device.RadioBusy) return;
        string? error = await device.ToggleRadio(wifi);
        await device.RefreshConnections();
        UpdateLabels();
        if (error != null) Message(error);
        else if (page == Page.Rail) Message(wifi ? "Wi-Fi · "+device.Wifi : "Bluetooth · "+device.Bluetooth);
    }

    void SetupRadio(Button b,bool wifi)
    {
        var destination = wifi ? Page.WifiList : Page.BluetoothList;
        void OpenList()
        {
            discoveryReturn = page == Page.Rail ? Page.Rail : Page.Home;
            ShowPage(destination);
        }
        b.ContextMenu = Menu((wifi ? Tr("Yakındaki ağlar","Nearby networks") : Tr("Yakındaki cihazlar","Nearby devices"),OpenList));
        b.ContextMenuOpening += (_,e)=>{ e.Handled=true; OpenList(); };
        b.PreviewMouseRightButtonUp += (_,e)=>{ e.Handled=true; OpenList(); };
        b.PreviewKeyDown += (_,e)=>{
            if (e.Key == System.Windows.Input.Key.F10 && System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift))
            { e.Handled=true; OpenList(); }
        };
    }

    ContextMenu MediaMenu()
    {
        var items = new List<(string,Action?)> { (device.MediaError ?? Tr("Medya kaynağı","Media source"), null) };
        void Select(string? key)
        {
            device.Select(key);
            _ = PollMedia();
        }
        items.Add(((device.Pinned == null ? "✓  " : "") + Tr("Otomatik","Auto"),()=>Select(null)));
        foreach (var s in device.Sources)
            items.Add(((device.Pinned==s.Key ? "✓  " : "")+s.Label,()=>Select(s.Key)));
        if (device.BrowserAudio != null) items.Add((Tr("Tarayıcı yalnızca ses sunuyor","Browser exposes audio only"),null));
        items.Add((Tr("Kaynakları yenile","Refresh sources"),()=>_ = PollMedia()));
        items.Add((Tr("Medya dosyası aç","Open media file"),()=>{
            var file = new Microsoft.Win32.OpenFileDialog { Filter =
                Tr("Medya","Media")+"|*.mp3;*.wav;*.flac;*.ogg;*.aac;*.m4a;*.wma;*.mp4;*.mkv;*.webm;*.mov;*.avi" };
            modalDepth++;
            bool? picked;
            try { picked = file.ShowDialog(this); }
            finally { modalDepth--; }
            if (picked == true)
            {
                var extension = System.IO.Path.GetExtension(file.FileName).ToLowerInvariant();
                if (extension is ".mp3" or ".wav" or ".flac" or ".ogg" or ".aac" or ".m4a" or ".wma"
                    or ".mp4" or ".mkv" or ".webm" or ".mov" or ".avi")
                {
                    device.Select(null);
                    Open(file.FileName);
                }
            }
        }));
        return Menu(items.ToArray());
    }

    StackPanel ListArea(int top,int height)
    {
        var list = new StackPanel();
        var scroll = new ScrollViewer { Content=list,Width=316,Height=height,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        scroll.Resources[typeof(ScrollBar)]=FindResource("NearbyScroll");
        panel.At(scroll,24,top);
        return list;
    }

    static string AppName(Hardware.StreamInfo app)
    {
        var label=app.Name.ToLowerInvariant() switch{
            "textinputhost"=>Tr("Windows metin girişi","Windows Text Input"),"msrdc"=>Tr("Uzak Masaüstü","Remote Desktop"),"mstsc"=>Tr("Uzak Masaüstü","Remote Desktop"),
            "chrome"=>"Google Chrome","msedge"=>"Microsoft Edge","firefox"=>"Mozilla Firefox",
            "spotify"=>"Spotify","music.ui" or "microsoft.media.player"=>Tr("Medya Oynatıcı","Media Player"),
            "brave"=>"Brave","discord"=>"Discord","ms-teams"=>"Microsoft Teams",
            "msedgewebview2"=>"Microsoft Edge WebView","explorer"=>Tr("Windows Gezgini","File Explorer"),
            "shellexperiencehost"=>Tr("Windows kabuğu","Windows Shell"),"vlc"=>"VLC","codex"=>"Codex",_=>null};
        if(label!=null)return label;
        try
        {
            using var process=System.Diagnostics.Process.GetProcessById((int)app.Pid);
            if(process.MainModule?.FileVersionInfo.FileDescription is string description &&
                !string.IsNullOrWhiteSpace(description))return description;
        }
        catch(Exception){ }
        return app.Name;
    }

    async void UseOutput(string id)
    {
        bool changed=await Task.Run(()=>Hardware.UseOutput(id));
        if(!changed)Message(Tr("Windows ses çıkışını değiştirmedi","Windows did not change the audio output"));
        if(page==Page.Mixer)ShowPage(Page.Mixer,false);
        await Poll(true);
    }

    async void MixerPage()
    {
        Heading(Tr("Uygulama sesleri","App volume"));
        var output=Surface(284,44);
        output.At(Label(Tr("Ses çıkışı","Audio output"),12,Muted),0,3);
        var speaker=output.At(Label(preview?Tr("Hoparlör","Speakers"):"…",14,White,true),0,20);
        speaker.Width=262;
        output.At(Icon("down",12,Muted),270,16);
        Button choose=null!;
        choose=panel.At(ActionButton(Tr("Ses çıkışını seç","Choose audio output"),output,312,50,()=>ShowMenu(choose),Tile),24,128);
        var owner = panel;
        var list=ListArea(184,251);
        panel.At(ActionButton(Tr("Yenile","Refresh"),Label(Tr("Listeyi yenile","Refresh list"),14,White,true),312,42,()=>ShowPage(Page.Mixer,false),Tile),24,447);
        if(!preview)
        {
            var outputs=await Task.Run(Hardware.Outputs);
            if(page!=Page.Mixer || panel!=owner)return;
            speaker.Text=outputs.FirstOrDefault(o=>o.Current).Name??Tr("Ses çıkışı bulunamadı","No audio output found");
            choose.ContextMenu=Menu([..outputs.Select(o=>((o.Current?"✓  ":"")+o.Name,(Action?)(()=>UseOutput(o.Id))))]);
        }
        Hardware.StreamInfo[] sample=[new(1,"chrome",72,false,true),new(2,"TextInputHost",38,true,false),new(3,"msrdc",54,false,false)];
        var streams=preview?sample.Select(a=>(a,AppName(a))).ToArray():
            await Task.Run(()=>Hardware.Mixer().Select(a=>(a,AppName(a))).ToArray());
        if (!preview && (page != Page.Mixer || panel != owner)) return;
        if (streams.Length == 0) list.Children.Add(Label(Tr("Ses oturumu yok. Bir video açıp yenile.","No audio sessions. Start playback and refresh."),14,Muted));
        foreach (var (app,title) in streams)
        {
            var row=Surface(300,84);
            var name=row.At(Label(title,14,White,true),2,2);
            name.Width=188;name.ToolTip=app.Name+" · "+title;
            var value=row.At(Label(Percent(app.Level),13,White,true),193,3);
            value.Width=47;value.TextAlignment=TextAlignment.Right;
            bool muted=app.Mute;
            var status=row.At(Label("",12,Muted),2,23);
            var slider = new Slider { Width=240,Height=28,Minimum=0,Maximum=100,Value=app.Level,SmallChange=1,
                Style=(Style)FindResource("MixLevel"),IsMoveToPointEnabled=true,TickFrequency=1,IsSnapToTickEnabled=true };
            Describe(slider,Tr($"{title} ses düzeyi",$"{title} volume"));
            var wheel = new WheelSteps();
            slider.PreviewMouseWheel += (_,e)=>{slider.Value+=wheel.Read(e.Delta,Environment.TickCount64,System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift));e.Handled=true;};
            row.At(slider,1,40);
            Button mute = Round("",Speaker,()=>{},39,Tile,White,18);
            void Display()
            {
                status.Text=muted?Tr("Sessiz","Muted"):app.Active?Tr("Ses oturumu etkin","Active audio session"):Tr("Beklemede","Idle");
                status.Foreground=Ink(muted?Coral:app.Active?Mint:Muted);
                slider.Foreground=Ink(muted?"#737781":Azure);
                mute.Content=Icon(muted?"\uE74F":Speaker,17,muted?Coral:White);
                Describe(mute,title+(muted?Tr(" · Sesi aç"," · Unmute"):Tr(" · Sessize al"," · Mute")));
            }
            bool writing=false;
            int? level=null;bool? silence=null;
            async void Write(int? next,bool? quiet)
            {
                if(preview)return;
                if(next is int n){level=n;value.Text=Percent(n);}
                if(quiet is bool m){silence=m;muted=m;Display();}
                if(writing)return;
                writing=true;
                try
                {
                    while(level!=null || silence!=null)
                    {
                        var desired=level;var muteState=silence;
                        level=null;silence=null;
                        var state=await Task.Run(()=>Hardware.Mixer(app.Pid,desired,muteState).FirstOrDefault());
                        if(state==null){row.IsEnabled=false;if(page==Page.Mixer && panel==owner)Message(Tr("Oturum kapandı · Listeyi yenile","Session closed · Refresh list"));return;}
                        if(level!=null || silence!=null)continue;
                        if(muted!=state.Mute){muted=state.Mute;Display();}
                        value.Text=Percent(state.Level);
                    }
                }
                finally{writing=false;}
            }
            Display();
            mute.Click += (_,_)=>Write(null,!muted);
            row.At(mute,256,13);
            slider.ValueChanged += (_,_)=>Write((int)slider.Value,null);
            list.Children.Add(row);
        }
    }

    void PowerPage()
    {
        Heading(Tr("Pil ve güç","Battery and power"));
        powerLevel = panel.At(Label("",37,Green,true),25,137);
        powerDetail = panel.At(Label("",15,Muted),27,196);
        panel.At(Label(Tr("Güç planı","Power plan"),14,White,true),27,249);
        var list=ListArea(284,195);
        if (preview) return;
        foreach (var plan in Hardware.Plans())
        {
            var caption=Label((plan.Current ? "✓   " : "")+plan.Name,14,plan.Current ? Green : White,true);
            caption.MaxWidth=265;
            var button=ActionButton(plan.Name,caption,290,48,()=>{
                bool changed=Hardware.ChoosePlan(plan.Id);
                ShowPage(Page.Power,false);
                if (!changed) Message(Tr("Windows planı etkinleştiremedi","Windows could not activate the plan"));
            },Tile);
            button.Margin = new Thickness(0,0,0,9);
            list.Children.Add(button);
        }
        if (list.Children.Count == 0) list.Children.Add(Label(Tr("Kullanılabilir plan yok","No power plans available"),14,Muted));
    }
}
