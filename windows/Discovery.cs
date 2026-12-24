using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
using Windows.Devices.Enumeration;
using static Kenar.Kit;
using AccessPoint = Kenar.Networks.AccessPoint;
using Entry = Kenar.NearbyDevices.Entry;

namespace Kenar;

internal sealed partial class Sidebar
{
    readonly BluetoothLinks links=new();
    Page discoveryReturn = Page.Home;
    bool IsDiscovering => page is Page.WifiList or Page.BluetoothList;
    CancellationTokenSource? discovery;
    NearbyDevices? watcher;
    Canvas content=null!;
    StackPanel? items;
    Button reload=null!;
    Button toggle=null!;
    TextBlock statusText=null!;
    PasswordBox? input;
    bool detail;
    bool joining;
    TaskCompletionSource<string?>? pendingAnswer;

    void EndDiscovery()
    {
        pendingAnswer?.TrySetResult(null);
        pendingAnswer=null;
        discovery?.Cancel();
        discovery?.Dispose();
        discovery=null;
        watcher?.Dispose();
        watcher=null;
        input?.Clear();
        input=null;
        items=null;
        detail=false;
    }

    void LeaveDiscovery()
    {
        if (detail) ShowPage(page,false);
        else ShowPage(discoveryReturn);
    }

    void BeginDiscovery()
    {
        discovery=new CancellationTokenSource();
        var token=discovery.Token;
        bool wifi=page==Page.WifiList;
        panel.At(Round("Geri",Back,LeaveDiscovery,40,Tile,White,16),24,78);
        panel.At(Label(wifi ? "Wi-Fi" : "Bluetooth",22,White,true),79,82);
        reload=panel.At(Round("Yeniden tara","\uE72C",()=>ShowPage(page,false),40,Tile,White,17),294,78);
        content=panel.At(Surface(316,362),24,135);
        statusText=content.At(Label("Denetleniyor…",13,Muted),3,9);
        statusText.Width=223;
        toggle=content.At(ActionButton("Aç veya kapat",Label("…"),76,35,()=>Flip(wifi,token),Tile),236,1);
        toggle.IsEnabled=false;
        items=new StackPanel();
        var scroll=new ScrollViewer { Content=items,Width=315,Height=305,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        scroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = FindResource("NearbyScroll");
        content.At(scroll,0,48);
        if (preview)
        {
            SetToggle(true);
            if (wifi) RenderNetworks([new("Ev ağı","WPA2",5,true,false,null,null,null),
                new("Stüdyo 5G","WPA3",5,false,false,null,null,null),
                new("Misafir","Açık ağ",3,false,true,null,null,null),
                new("Atölye","WPA2",2,false,false,null,null,null)]);
            else RenderDevices([new("Kablosuz kulaklık",true,true,false,null),new("Klavye",false,true,true,null),
                new("Salon hoparlörü",false,false,false,null),new("Telefon",false,false,true,null)],true);
            return;
        }
        _=Discover(wifi,token);
    }

    void SetToggle(bool on)
    {
        string label=on ? "Kapat" : "Aç";
        toggle.Content=Label(label,13,on ? White : "#0B1420",true);
        toggle.Background=Ink(on ? Tile : Blue);
        toggle.IsEnabled=!joining && !device.RadioBusy;
        Describe(toggle,(page==Page.WifiList ? "Wi-Fi · " : "Bluetooth · ")+label);
    }

    async void Flip(bool wifi,CancellationToken token)
    {
        if (preview || joining || device.RadioBusy) return;
        toggle.IsEnabled=reload.IsEnabled=false;
        items!.IsEnabled=false;
        statusText.Text="Değiştiriliyor…";
        string? error=await device.ToggleRadio(wifi);
        if (token.IsCancellationRequested) return;
        ShowPage(page,false);
        if (error!=null) Message(error);
    }

    async Task Discover(bool wifi,CancellationToken token)
    {
        try
        {
            await device.RefreshConnections();
            if (token.IsCancellationRequested) return;
            bool on=wifi ? device.WifiOn : device.PairedRadio;
            SetToggle(on);
            if (!on)
            {
                statusText.Text=wifi ? "Wi-Fi kapalı" : "Bluetooth kapalı";
                Hint(wifi ? "Yakındaki ağları görmek için Wi-Fi’yi aç." : "Bluetooth’u açıp cihazını eşleştirme moduna al.");
                return;
            }
            statusText.Text=wifi ? "Ağlar aranıyor…" : "Cihazlar aranıyor…";
            if (wifi)
            {
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                var list=await Networks.Scan(timeout.Token);
                if (!token.IsCancellationRequested) RenderNetworks(list);
            }
            else
            {
                Hint("Yeni cihazını eşleştirme moduna al.");
                watcher=new NearbyDevices((list,done)=>{
                    if (!token.IsCancellationRequested && !detail) RenderDevices(list,done);
                });
                watcher.Start();
                await Task.Delay(TimeSpan.FromSeconds(28),token);
                if (!token.IsCancellationRequested && !detail)
                {
                    watcher?.Dispose();
                    watcher=null;
                    if (statusText.Text=="Cihazlar aranıyor…") statusText.Text="Tarama tamamlandı";
                }
            }
        }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested) return;
            statusText.Text="Tarama tamamlanamadı";
            Hint(ex is UnauthorizedAccessException ? wifi ?
                "Windows yakındaki ağlar için konum izni istiyor. İzin verdikten sonra yeniden tara." :
                "Windows Bluetooth erişimine izin vermedi." : "Bağdaştırıcıyı kontrol edip yeniden tara.");
            if (wifi)
            {
                var profiles=await Task.Run(Networks.Profiles);
                if (token.IsCancellationRequested) return;
                if (profiles.Count>0) Section("Kayıtlı ağlar");
                foreach (var profile in profiles)
                    ListItem(profile.Name,"Kayıtlı profil",Wifi,Blue,()=>Confirm(profile.Name,
                        "Windows’ta kayıtlı ağ profili kullanılsın mı?","Bağlan",()=>JoinSaved(profile)));
            }
        }
    }

    void Hint(string text)
    {
        var hint=Label(text,14,Muted);
        hint.TextWrapping=TextWrapping.Wrap;
        hint.Width=272;
        hint.Margin=new Thickness(0,14,12,12);
        items!.Children.Add(hint);
    }

    void Section(string text)
    {
        var heading=Label(text,13,Muted,true);
        heading.Margin=new Thickness(3,6,0,4);
        items!.Children.Add(heading);
    }

    void ListItem(string title,string subtitle,string glyph,string color,Action select,int bars=0)
    {
        var row=Surface(280,58);
        var badge=row.At(Pill(38,38,color==Green ? "#103528" : "#172338",10),1,10);
        badge.Child=Icon(glyph,19,color);
        row.At(Label(title,14.5,White,true),52,7).Width=bars>0 ? 151 : 202;
        row.At(Label(subtitle,12.5,subtitle=="Bağlı" ? Green : Muted),52,29).Width=185;
        if (bars>0)
            for (int i=0;i<5;i++)
                row.At(Pill(3,5+i*2,i<bars ? White : "#46474E",1.4),223+i*5,35-(5+i*2));
        row.At(Icon(Forward,11,Muted),263,23);
        var b=ActionButton(title+" · "+subtitle,row,292,61,select);
        b.HorizontalAlignment=HorizontalAlignment.Left;
        items!.Children.Add(b);
    }

    void RenderNetworks(List<AccessPoint> networks)
    {
        items!.Children.Clear();
        statusText.Text=networks.Count==0 ? "Ağ bulunamadı" : $"{networks.Count} ağ bulundu";
        if (networks.Count==0) Hint("Ağa yaklaş ve yeniden tara.");
        foreach(var group in networks.GroupBy(n=>n.Connected))
        {
            Section(group.Key ? "Bağlı ağ" : "Yakındaki ağlar");
            foreach (var n in group)
                ListItem(n.Name,n.Detail,Wifi,n.Connected ? Green : Blue,()=>WifiDetail(n),n.Bars);
        }
    }

    void RenderDevices(List<Entry> devices,bool complete)
    {
        // Avoid replacing the row under a pointer during a physical click.
        if (Mouse.LeftButton==MouseButtonState.Pressed && items!.IsMouseOver) return;
        items!.Children.Clear();
        statusText.Text=devices.Count==0 ? complete ? "Cihaz bulunamadı" : "Cihazlar aranıyor…" : $"{devices.Count} cihaz bulundu";
        if (devices.Count==0) Hint("Yeni cihazını eşleştirme moduna al ve yeniden tara.");
        foreach (var group in devices.GroupBy(d=>d.Paired || d.Connected))
        {
            Section(group.Key ? "Cihazlarım" : "Yakındaki cihazlar");
            foreach (var d in group)
            {
                var state=d.Connected ? "Bağlı" : d.Paired ? "Eşleşmiş" : "Eşleştir";
                if (d.Address.Length>=5 && devices.Count(x=>x.Name==d.Name)>1) state+=" · "+d.Address[^5..];
                ListItem(d.Name,state,Bt,d.Connected ? Green : Blue,()=>DeviceDetail(d));
            }
        }
    }

    void Detail(string title,string description)
    {
        detail=true;
        watcher?.Dispose();
        watcher=null;
        input?.Clear();
        input=null;
        content.Children.Clear();
        var badge=content.At(Pill(50,50,"#122D4E",12),3,9);
        badge.Child=Icon(page==Page.WifiList ? Wifi : Bt,24,Blue);
        var name=content.At(Label(title,18,White,true),67,20);
        name.Width=240;
        name.ToolTip=title;
        var note=content.At(Label(description,14.5,Muted),4,82);
        note.TextWrapping=TextWrapping.Wrap;
        note.Width=300;
        note.MaxHeight=83;
        reload.Visibility=Visibility.Hidden;
    }

    Button Primary(string label,Action action)
    {
        return content.At(ActionButton(label,Label(label,15,"#101116",true),310,48,action,White),0,236);
    }

    void Secondary(string label,Action action)
        =>content.At(ActionButton(label,Label(label,14,White,true),310,44,action,Tile),0,296);

    void Confirm(string title,string description,string label,Action action)
    {
        Detail(title,description);
        Primary(label,action);
        Secondary("Vazgeç",LeaveDiscovery);
    }

    void Secret(string title,string description,string action,Action<string> submit)
    {
        Detail(title,description);
        var frame=content.At(Pill(310,49,"#202126",16),0,166);
        frame.BorderBrush=Ink("#5DA8FD");
        frame.BorderThickness=new Thickness(1.4);
        var box=new PasswordBox { Background=Brushes.Transparent,Foreground=Ink(White),CaretBrush=Ink(White),
            FontSize=16,Padding=new Thickness(13,0,13,0),BorderThickness=new Thickness(0),
            VerticalContentAlignment=VerticalAlignment.Center,MaxLength=page==Page.WifiList ? 64 : 16 };
        AutomationProperties.SetName(box,page==Page.WifiList ? "Ağ parolası" : "Cihaz PIN kodu");
        input=box;
        frame.Child=box;
        var ok=Primary(action,()=>{
            string value=box.Password;
            box.Clear();
            if (value.Length>0) submit(value);
        });
        ok.IsEnabled=false;
        box.PasswordChanged+=(_,_)=>{using var password=box.SecurePassword; ok.IsEnabled=password.Length>0;};
        box.KeyDown+=(_,e)=>{if(e.Key==Key.Enter && ok.IsEnabled){ e.Handled=true;ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }};
        box.Loaded+=(_,_)=>box.Focus();
        Secondary("Vazgeç",LeaveDiscovery);
    }

    void WifiDetail(AccessPoint ap)
    {
        if (ap.Connected)
        {
            Confirm(ap.Name,"Bu ağdan ayrılacaksın. Wi-Fi açık kalacak ve kayıtlı parola korunacak.","Bağlantıyı kes",()=>
                RunOperation(ap.Name,"Bağlantı kesiliyor…",async token=>{
                    if (ap.Adapter==null) return "Bağdaştırıcı bulunamadı.";
                    bool ok=await Task.Run(()=>Networks.Disconnect(ap.Adapter.NetworkAdapter.NetworkAdapterId,ap.Name),token);
                    return ok ? "Bağlantı kesildi." : "Bağlantı kesilemedi.";
                }));
            return;
        }
        if (ap.Enterprise && ap.Saved==null)
        {
            Detail(ap.Name,"Bu kurumsal ağ için önceden yapılandırılmış bir Windows profili gerekiyor.");
            Secondary("Ağlara dön",LeaveDiscovery);
            return;
        }
        void Join(string? secret) => RunOperation(ap.Name,"Bağlanılıyor…",async _=>{
            var job=Networks.Join(ap,secret);
            secret=null;
            return await job ?? "Bağlantı kuruldu.";
        });
        void Ask()=>Secret(ap.Name,"Ağ parolasını gir. Kenar parolayı saklamaz.","Bağlan",Join);
        if (!ap.Open && ap.Saved==null) { Ask(); return; }
        Confirm(ap.Name,ap.Open ? "Bu ağ şifresiz. Bağlanmak istiyor musun?" :
            "Windows’ta kayıtlı ağ profili kullanılacak.","Bağlan",()=>Join(null));
        if (ap.Saved!=null && !ap.Open && !ap.Enterprise)
        {
            content.Children.RemoveAt(content.Children.Count-1);
            Secondary("Farklı parola gir",Ask);
        }
    }

    void JoinSaved(Networks.Profile profile)=>RunOperation(profile.Name,"Bağlanılıyor…",async token=>
        await Task.Run(()=>Networks.Connect(profile),token) ? "Bağlantı kuruldu." : "Bağlantı kurulamadı.");

    async void RunOperation(string name,string state,Func<CancellationToken,Task<string>> work)
    {
        if (preview || discovery==null) return;
        if (joining) { Message("Önceki işlem henüz tamamlanmadı"); return; }
        joining=true;
        var token=discovery.Token;
        Detail(name,state);
        string result;
        try { result=await work(token); }
        catch (OperationCanceledException) { result="İşlem iptal edildi."; }
        catch (UnauthorizedAccessException) { result="Windows bu işlem için izin vermedi."; }
        catch (Exception) { result="İşlem tamamlanamadı. Yeniden dene."; }
        finally
        {
            joining=false;
            if (IsDiscovering && !detail && !device.RadioBusy) toggle.IsEnabled=true;
        }
        if (token.IsCancellationRequested) return;
        Detail(name,result);
        Primary(page==Page.WifiList ? "Ağlara dön" : "Cihazlara dön",LeaveDiscovery);
        _=device.RefreshConnections();
    }
}
