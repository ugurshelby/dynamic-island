using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static Kenar.Kit;

namespace Kenar;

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
        await Poll(true);
        if ((sound ? device.Sound : device.Brightness) < 0)
            Message(sound ? "Ses çıkışı bulunamadı" : Hardware.DisplayError);
    }

    ContextMenu Levels(bool sound)
    {
        void Preset(int n)
        {
            if (sound) SetSound(n,false); else SetBrightness(n);
        }
        var menu = Menu((sound ? "Ses düzeyi" : "Parlaklık",null),("%25",()=>Preset(25)),
            ("%50",()=>Preset(50)),("%75",()=>Preset(75)),("%100",()=>Preset(100)),
            ("Yeniden algıla",()=>RetryMeter(sound)));
        if (sound)
        {
            var mixer = new MenuItem { Header = "Ses karıştırıcısı" };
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
                deadline = DateTimeOffset.Now.AddMinutes(minutes);
                UpdateLabels();
                Message($"{minutes} dakikalık odak başladı");
            }
            return Focusing
                ? Menu(("Sayacı göster",()=>ShowPage(Page.Focus)),(paused==null ? "Duraklat" : "Sürdür",PauseFocus),("Odağı bitir",ToggleFocus))
                : Menu(("Odak başlat",null),("15 dakika",()=>Start(15)),("25 dakika",()=>Start(25)),("50 dakika",()=>Start(50)),("Özel süre",()=>ShowPage(Page.Focus)));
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
        b.ContextMenu = Menu((wifi ? "Yakındaki ağlar" : "Yakındaki cihazlar",OpenList));
        b.ContextMenuOpening += (_,e)=>{ e.Handled=true; OpenList(); };
        b.PreviewMouseRightButtonUp += (_,e)=>{ e.Handled=true; OpenList(); };
        b.PreviewKeyDown += (_,e)=>{
            if (e.Key == System.Windows.Input.Key.F10 && System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift))
            { e.Handled=true; OpenList(); }
        };
    }

    ContextMenu MediaMenu()
    {
        var items = new List<(string,Action?)> { (device.MediaError ?? "Medya kaynağı", null) };
        void Select(string? key)
        {
            device.Select(key);
            _ = PollMedia();
        }
        items.Add(((device.Pinned == null ? "✓  " : "") + "Otomatik",()=>Select(null)));
        foreach (var s in device.Sources)
            items.Add(((device.Pinned==s.Key ? "✓  " : "")+s.Label,()=>Select(s.Key)));
        if (device.BrowserAudio != null) items.Add(("Tarayıcı yalnızca ses sunuyor",null));
        items.Add(("Kaynakları yenile",()=>_ = PollMedia()));
        items.Add(("Medya dosyası aç",()=>{
            var file = new Microsoft.Win32.OpenFileDialog { Filter =
                "Medya|*.mp3;*.wav;*.flac;*.ogg;*.aac;*.m4a;*.wma;*.mp4;*.mkv;*.webm;*.mov;*.avi" };
            if (file.ShowDialog(this) == true)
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
            "textinputhost"=>"Windows metin girişi","msrdc"=>"Uzak Masaüstü","mstsc"=>"Uzak Masaüstü",
            "chrome"=>"Google Chrome","msedge"=>"Microsoft Edge","firefox"=>"Mozilla Firefox",
            "spotify"=>"Spotify","music.ui" or "microsoft.media.player"=>"Medya Oynatıcı",
            "brave"=>"Brave","discord"=>"Discord","ms-teams"=>"Microsoft Teams",
            "msedgewebview2"=>"Microsoft Edge WebView","explorer"=>"Windows Gezgini",
            "shellexperiencehost"=>"Windows kabuğu","vlc"=>"VLC","codex"=>"Codex",_=>null};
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

    async void MixerPage()
    {
        Heading("Uygulama sesleri");
        var help=panel.At(Label("Her uygulamanın sesini ayrı ayarla.\nAna ses düzeyi değişmez.",13,Muted),26,134);
        help.Width=310;help.TextWrapping=TextWrapping.Wrap;
        var list=ListArea(184,251);
        panel.At(ActionButton("Yenile",Label("Listeyi yenile",14,White,true),312,42,()=>ShowPage(Page.Mixer,false),Tile),24,447);
        Hardware.StreamInfo[] sample=[new(1,"chrome",72,false,true),new(2,"TextInputHost",38,true,false),new(3,"msrdc",54,false,false)];
        var streams=preview?sample.Select(a=>(a,AppName(a))).ToArray():
            await Task.Run(()=>Hardware.Mixer().Select(a=>(a,AppName(a))).ToArray());
        if (!preview && (page != Page.Mixer || !list.IsLoaded)) return;
        if (streams.Length == 0) list.Children.Add(Label("Ses oturumu yok. Bir video açıp yenile.",14,Muted));
        foreach (var (app,title) in streams)
        {
            var row=Surface(300,84);
            var name=row.At(Label(title,14,White,true),2,2);
            name.Width=188;name.ToolTip=app.Name+" · "+title;
            var value=row.At(Label($"%{app.Level}",13,White,true),193,3);
            value.Width=47;value.TextAlignment=TextAlignment.Right;
            bool muted=app.Mute;
            var status=row.At(Label("",12,Muted),2,23);
            var slider = new Slider { Width=240,Height=28,Minimum=0,Maximum=100,Value=app.Level,SmallChange=1,
                Style=(Style)FindResource("MixLevel"),IsMoveToPointEnabled=true,TickFrequency=1,IsSnapToTickEnabled=true };
            Describe(slider,title+" ses düzeyi");
            var wheel = new WheelSteps();
            slider.PreviewMouseWheel += (_,e)=>{slider.Value+=wheel.Read(e.Delta,Environment.TickCount64,System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift));e.Handled=true;};
            row.At(slider,1,40);
            Button mute = Round("",Speaker,()=>{},39,Tile,White,18);
            void Display()
            {
                status.Text=muted?"Sessiz":app.Active?"Ses oturumu etkin":"Beklemede";
                status.Foreground=Ink(muted?Coral:app.Active?Mint:Muted);
                slider.Foreground=Ink(muted?"#737781":Azure);
                mute.Content=Icon(muted?"\uE74F":Speaker,17,muted?Coral:White);
                Describe(mute,title+(muted?" · Sesi aç":" · Sessize al"));
            }
            bool writing=false;
            int? level=null;bool? silence=null;
            async void Write(int? next,bool? quiet)
            {
                if(preview)return;
                if(next is int n){level=n;value.Text=$"%{n}";}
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
                        if(state==null){row.IsEnabled=false;if(row.IsLoaded)Message("Oturum kapandı · Listeyi yenile");return;}
                        if(level!=null || silence!=null)continue;
                        if(muted!=state.Mute){muted=state.Mute;Display();}
                        value.Text=$"%{state.Level}";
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
        Heading("Pil ve güç");
        var p = device.Battery;
        panel.At(Label(p.Percent < 0 ? "Güç" : $"%{p.Percent}",37,Green,true),25,137);
        panel.At(Label((p.Connected ? "Prize bağlı" : "Pilde")+(p.Saving ? " · Tasarruf açık" : ""),15,Muted),27,196);
        panel.At(Label("Güç planı",14,White,true),27,249);
        var list=ListArea(284,195);
        if (preview) return;
        foreach (var plan in Hardware.Plans())
        {
            var caption=Label((plan.Current ? "✓   " : "")+plan.Name,14,plan.Current ? Green : White,true);
            caption.MaxWidth=265;
            var button=ActionButton(plan.Name,caption,290,48,()=>{
                bool changed=Hardware.ChoosePlan(plan.Id);
                ShowPage(Page.Power,false);
                if (!changed) Message("Windows planı etkinleştiremedi");
            },Tile);
            button.Margin = new Thickness(0,0,0,9);
            list.Children.Add(button);
        }
        if (list.Children.Count == 0) list.Children.Add(Label("Kullanılabilir plan yok",14,Muted));
    }
}
