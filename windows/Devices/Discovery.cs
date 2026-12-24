using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
using Windows.Devices.Enumeration;
using static Isoletta.Kit;
using AccessPoint = Isoletta.Networks.AccessPoint;
using Entry = Isoletta.NearbyDevices.Entry;

namespace Isoletta;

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
    TextBox? visibleInput;
    bool detail;
    bool joining;
    bool searchingDevices;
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
        visibleInput?.Clear();
        visibleInput=null;
        items=null;
        detail=false;
        searchingDevices=false;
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
        panel.At(Round(Tr("Geri","Back"),Back,LeaveDiscovery,40,Tile,White,16),24,78);
        panel.At(Label(wifi ? "Wi-Fi" : "Bluetooth",22,White,true),79,82);
        reload=panel.At(Round(Tr("Yeniden tara","Rescan"),"\uE72C",()=>ShowPage(page,false),40,Tile,White,17),294,78);
        content=panel.At(Surface(316,362),24,135);
        statusText=content.At(Label(Tr("Denetleniyor…","Checking…"),13,Muted),3,9);
        statusText.Width=223;
        toggle=content.At(ActionButton(Tr("Aç veya kapat","Turn on or off"),Label("…"),76,35,()=>Flip(wifi,token),Tile),236,1);
        toggle.IsEnabled=false;
        items=new StackPanel();
        var scroll=new ScrollViewer { Content=items,Width=315,Height=305,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        scroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = FindResource("NearbyScroll");
        content.At(scroll,0,48);
        if (preview)
        {
            SetToggle(true);
            if (wifi) RenderNetworks([new(Tr("Ev ağı","Home network"),"WPA2",5,true,false,null,null,null),
                new(Tr("Stüdyo 5G","Studio 5G"),"WPA3",5,false,false,null,null,null),
                new(Tr("Misafir","Guest"),Tr("Açık ağ","Open network"),3,false,true,null,null,null),
                new(Tr("Atölye","Workshop"),"WPA2",2,false,false,null,null,null)]);
            else RenderDevices([new(Tr("Kablosuz kulaklık","Wireless headphones"),true,true,false,null),new(Tr("Klavye","Keyboard"),false,true,true,null),
                new(Tr("Salon hoparlörü","Living room speaker"),false,false,false,null),new(Tr("Telefon","Phone"),false,false,true,null)],true);
            return;
        }
        _=Discover(wifi,token);
    }

    void SetToggle(bool on)
    {
        string label=on ? Tr("Kapat","Turn off") : Tr("Aç","Turn on");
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
        statusText.Text=Tr("Değiştiriliyor…","Switching…");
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
                statusText.Text=wifi ? Tr("Wi-Fi kapalı","Wi-Fi is off") : Tr("Bluetooth kapalı","Bluetooth is off");
                Hint(wifi ? Tr("Yakındaki ağları görmek için Wi-Fi’yi aç.","Turn on Wi-Fi to see nearby networks.") : Tr("Bluetooth’u açıp cihazını eşleştirme moduna al.","Turn on Bluetooth and put your device in pairing mode."));
                return;
            }
            statusText.Text=wifi ? Tr("Ağlar aranıyor…","Searching for networks…") : Tr("Cihazlar aranıyor…","Searching for devices…");
            if (wifi)
            {
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                var list=await Networks.Scan(timeout.Token);
                if (!token.IsCancellationRequested) RenderNetworks(list);
            }
            else
            {
                searchingDevices=true;
                Hint(Tr("Yeni cihazını eşleştirme moduna al.","Put your new device in pairing mode."));
                watcher=new NearbyDevices((list,done)=>{
                    if (!token.IsCancellationRequested && !detail) RenderDevices(list,done);
                });
                watcher.Start();
                await Task.Delay(TimeSpan.FromSeconds(28),token);
                if (!token.IsCancellationRequested && !detail)
                {
                    watcher?.Dispose();
                    watcher=null;
                    if (searchingDevices)
                    {
                        searchingDevices=false;
                        statusText.Text=Tr("Tarama tamamlandı","Scan complete");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested) return;
            searchingDevices=false;
            statusText.Text=Tr("Tarama tamamlanamadı","Scan failed");
            Hint(ex is UnauthorizedAccessException ? wifi ?
                Tr("Windows yakındaki ağlar için konum izni istiyor. İzin verdikten sonra yeniden tara.","Windows requires location permission for nearby networks. Allow it and rescan.") :
                Tr("Windows Bluetooth erişimine izin vermedi.","Windows denied Bluetooth access.") : Tr("Bağdaştırıcıyı kontrol edip yeniden tara.","Check the adapter and rescan."));
            if (wifi)
            {
                var profiles=await Task.Run(Networks.Profiles);
                if (token.IsCancellationRequested) return;
                if (profiles.Count>0) Section(Tr("Kayıtlı ağlar","Saved networks"));
                foreach (var profile in profiles)
                    ListItem(profile.Name,Tr("Kayıtlı profil","Saved profile"),Wifi,Blue,()=>Confirm(profile.Name,
                        Tr("Windows’ta kayıtlı ağ profili kullanılsın mı?","Use the network profile saved in Windows?"),Tr("Bağlan","Connect"),()=>JoinSaved(profile)));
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

    void ListItem(string title,string subtitle,string glyph,string color,Action select,int bars=0,bool connected=false)
    {
        var row=Surface(280,58);
        var badge=row.At(Pill(38,38,color==Green ? "#103528" : "#172338",10),1,10);
        badge.Child=Icon(glyph,19,color);
        row.At(Label(title,14.5,White,true),52,7).Width=bars>0 ? 151 : 202;
        row.At(Label(subtitle,12.5,connected ? Green : Muted),52,29).Width=185;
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
        statusText.Text=networks.Count==0 ? Tr("Ağ bulunamadı","No networks found") :
            Tr($"{networks.Count} ağ bulundu",networks.Count==1 ? "1 network found" : $"{networks.Count} networks found");
        if (networks.Count==0) Hint(Tr("Ağa yaklaş ve yeniden tara.","Move closer to the network and rescan."));
        foreach(var group in networks.GroupBy(n=>n.Connected))
        {
            Section(group.Key ? Tr("Bağlı ağ","Connected network") : Tr("Yakındaki ağlar","Nearby networks"));
            foreach (var n in group)
                ListItem(n.Name,n.Detail,Wifi,n.Connected ? Green : Blue,()=>WifiDetail(n),n.Bars,n.Connected);
        }
    }

    void RenderDevices(List<Entry> devices,bool complete)
    {
        // Avoid replacing the row under a pointer during a physical click.
        if (Mouse.LeftButton==MouseButtonState.Pressed && items!.IsMouseOver) return;
        items!.Children.Clear();
        if (devices.Count>0 || complete) searchingDevices=false;
        statusText.Text=devices.Count==0 ? complete ? Tr("Cihaz bulunamadı","No devices found") : Tr("Cihazlar aranıyor…","Searching for devices…") :
            Tr($"{devices.Count} cihaz bulundu",devices.Count==1 ? "1 device found" : $"{devices.Count} devices found");
        if (devices.Count==0) Hint(Tr("Yeni cihazını eşleştirme moduna al ve yeniden tara.","Put your new device in pairing mode and rescan."));
        foreach (var group in devices.GroupBy(d=>d.Paired || d.Connected))
        {
            Section(group.Key ? Tr("Cihazlarım","My devices") : Tr("Yakındaki cihazlar","Nearby devices"));
            foreach (var d in group)
            {
                var state=d.Connected ? Tr("Bağlı","Connected") : d.Paired ? Tr("Eşleşmiş","Paired") : Tr("Eşleştir","Pair");
                if (d.Address.Length>=5 && devices.Count(x=>x.Name==d.Name)>1) state+=" · "+d.Address[^5..];
                ListItem(d.Name,state,Bt,d.Connected ? Green : Blue,()=>DeviceDetail(d),connected:d.Connected);
            }
        }
    }

    void Detail(string title,string description)
    {
        detail=true;
        searchingDevices=false;
        watcher?.Dispose();
        watcher=null;
        input?.Clear();
        input=null;
        visibleInput?.Clear();
        visibleInput=null;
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
        Secondary(Tr("Vazgeç","Cancel"),LeaveDiscovery);
    }

    static System.Windows.Shapes.Path EyeIcon(bool open) => new()
    {
        Width=18,Height=18,Stretch=Stretch.Uniform,Fill=Ink(Muted),
        HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
        IsHitTestVisible=false,
        Data=Geometry.Parse(open
            ? "F1 M12 5C7 5 2.73 8.11 1 12c1.73 3.89 6 7 11 7s9.27-3.11 11-7c-1.73-3.89-6-7-11-7m0 11.5a4.5 4.5 0 1 1 0-9 4.5 4.5 0 0 1 0 9m0-2.5a2 2 0 1 0 0-4 2 2 0 0 0 0 4"
            : "F1 M2.28 2.22a.75.75 0 1 0-1.06 1.06l3.08 3.08C2.73 7.82 1.56 9.75 1 12c1.73 3.89 6 7 11 7 2.02 0 3.9-.53 5.52-1.44l3.2 3.22a.75.75 0 0 0 1.06-1.06zM12 16.5a4.5 4.5 0 0 1-4.5-4.5c0-.76.19-1.48.53-2.11l1.55 1.55a2 2 0 0 0 2.98 2.98l1.55 1.55c-.63.34-1.35.53-2.11.53m0-11.5c-1.57 0-3.06.32-4.4.88l1.62 1.62A4.5 4.5 0 0 1 16.5 12c0 .74-.18 1.44-.5 2.06l2.14 2.14C20.23 14.95 21.8 13.6 23 12c-1.73-3.89-6-7-11-7")
    };

    void Secret(string title,string description,string action,Action<string> submit)
    {
        Detail(title,description);
        bool wifi=page==Page.WifiList;
        int limit=wifi ? 64 : 16;
        string fieldName=wifi ? Tr("Ağ parolası","Network password") : Tr("Cihaz PIN kodu","Device PIN");
        var frame=content.At(Pill(310,49,"#202126",16),0,166);
        frame.BorderBrush=Ink("#5DA8FD");
        frame.BorderThickness=new Thickness(1.4);
        var layout=new Grid();
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(42) });
        var box=new PasswordBox { Background=Brushes.Transparent,Foreground=Ink(White),CaretBrush=Ink(White),
            FontSize=16,Padding=new Thickness(13,0,4,0),BorderThickness=new Thickness(0),
            VerticalContentAlignment=VerticalAlignment.Center,MaxLength=limit };
        AutomationProperties.SetName(box,fieldName);
        var visibleBox=new TextBox { Background=Brushes.Transparent,Foreground=Ink(White),CaretBrush=Ink(White),
            FontSize=16,Padding=new Thickness(13,0,4,0),BorderThickness=new Thickness(0),
            VerticalContentAlignment=VerticalAlignment.Center,MaxLength=limit,Visibility=Visibility.Collapsed };
        AutomationProperties.SetName(visibleBox,fieldName);
        input=box;
        visibleInput=visibleBox;
        bool revealed=false;
        Button? eye=null;
        eye=ActionButton(wifi ? Tr("Parolayı göster","Show password") : Tr("PIN kodunu göster","Show PIN"),
            EyeIcon(true),36,36,()=>{
                revealed=!revealed;
                if (revealed)
                {
                    visibleBox.Text=box.Password;
                    box.Visibility=Visibility.Collapsed;
                    visibleBox.Visibility=Visibility.Visible;
                    visibleBox.Focus();
                    visibleBox.CaretIndex=visibleBox.Text.Length;
                }
                else
                {
                    box.Password=visibleBox.Text;
                    visibleBox.Clear();
                    visibleBox.Visibility=Visibility.Collapsed;
                    box.Visibility=Visibility.Visible;
                    box.Focus();
                }
                eye!.Content=EyeIcon(!revealed);
                Describe(eye,revealed
                    ? (wifi ? Tr("Parolayı gizle","Hide password") : Tr("PIN kodunu gizle","Hide PIN"))
                    : (wifi ? Tr("Parolayı göster","Show password") : Tr("PIN kodunu göster","Show PIN")));
            });
        Grid.SetColumn(eye,1);
        layout.Children.Add(box);
        layout.Children.Add(visibleBox);
        layout.Children.Add(eye);
        frame.Child=layout;
        var ok=Primary(action,()=>{
            string value=revealed ? visibleBox.Text : box.Password;
            box.Clear();
            visibleBox.Clear();
            if (value.Length>0) submit(value);
        });
        ok.IsEnabled=false;
        box.PasswordChanged+=(_,_)=>{if (!revealed) { using var password=box.SecurePassword; ok.IsEnabled=password.Length>0; }};
        visibleBox.TextChanged+=(_,_)=>{if (revealed) ok.IsEnabled=visibleBox.Text.Length>0;};
        void SubmitOnEnter(object _,KeyEventArgs e){if(e.Key==Key.Enter && ok.IsEnabled){ e.Handled=true;ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }}
        box.KeyDown+=SubmitOnEnter;
        visibleBox.KeyDown+=SubmitOnEnter;
        box.Loaded+=(_,_)=>box.Focus();
        Secondary(Tr("Vazgeç","Cancel"),LeaveDiscovery);
    }

    void WifiDetail(AccessPoint ap)
    {
        if (ap.Connected)
        {
            Confirm(ap.Name,Tr("Bu ağdan ayrılacaksın. Wi-Fi açık kalacak ve kayıtlı parola korunacak.","You will disconnect from this network. Wi-Fi stays on and the saved password is kept."),Tr("Bağlantıyı kes","Disconnect"),()=>
                RunOperation(ap.Name,Tr("Bağlantı kesiliyor…","Disconnecting…"),async token=>{
                    if (ap.Adapter==null) return Tr("Bağdaştırıcı bulunamadı.","Adapter not found.");
                    bool ok=await Task.Run(()=>Networks.Disconnect(ap.Adapter.NetworkAdapter.NetworkAdapterId,ap.Name,token),token);
                    return ok ? Tr("Bağlantı kesildi.","Disconnected.") : Tr("Bağlantı kesilemedi.","Could not disconnect.");
                }));
            return;
        }
        if (ap.Enterprise && ap.Saved==null)
        {
            Detail(ap.Name,Tr("Bu kurumsal ağ için önceden yapılandırılmış bir Windows profili gerekiyor.","This enterprise network requires a preconfigured Windows profile."));
            Secondary(Tr("Ağlara dön","Back to networks"),LeaveDiscovery);
            return;
        }
        void Join(string? secret) => RunOperation(ap.Name,Tr("Bağlanılıyor…","Connecting…"),async token=>{
            var job=Networks.Join(ap,secret,token);
            secret=null;
            return await job ?? Tr("Bağlantı kuruldu.","Connected.");
        });
        void Ask()=>Secret(ap.Name,Tr("Ağ parolasını gir. Isoletta parolayı saklamaz.","Enter the network password. Isoletta does not store passwords."),Tr("Bağlan","Connect"),Join);
        if (!ap.Open && ap.Saved==null) { Ask(); return; }
        Confirm(ap.Name,ap.Open ? Tr("Bu ağ şifresiz. Bağlanmak istiyor musun?","This network has no password. Connect anyway?") :
            Tr("Windows’ta kayıtlı ağ profili kullanılacak.","The network profile saved in Windows will be used."),Tr("Bağlan","Connect"),()=>Join(null));
        if (ap.Saved!=null && !ap.Open && !ap.Enterprise)
        {
            content.Children.RemoveAt(content.Children.Count-1);
            Secondary(Tr("Farklı parola gir","Enter another password"),Ask);
        }
    }

    void JoinSaved(Networks.Profile profile)=>RunOperation(profile.Name,Tr("Bağlanılıyor…","Connecting…"),async token=>
        await Task.Run(()=>Networks.Connect(profile,token),token) ? Tr("Bağlantı kuruldu.","Connected.") : Tr("Bağlantı kurulamadı.","Could not connect."));

    async void RunOperation(string name,string state,Func<CancellationToken,Task<string>> work)
    {
        if (preview || discovery==null) return;
        if (joining) { Message(Tr("Önceki işlem henüz tamamlanmadı","Previous action is still in progress")); return; }
        joining=true;
        var token=discovery.Token;
        Detail(name,state);
        string result;
        try { result=await work(token); }
        catch (OperationCanceledException) { result=Tr("İşlem iptal edildi.","Action cancelled."); }
        catch (UnauthorizedAccessException) { result=Tr("Windows bu işlem için izin vermedi.","Windows did not allow this action."); }
        catch (Exception) { result=Tr("İşlem tamamlanamadı. Yeniden dene.","Action failed. Try again."); }
        finally
        {
            joining=false;
            if (IsDiscovering && !detail && !device.RadioBusy) toggle.IsEnabled=true;
        }
        if (token.IsCancellationRequested) return;
        Detail(name,result);
        Primary(page==Page.WifiList ? Tr("Ağlara dön","Back to networks") : Tr("Cihazlara dön","Back to devices"),LeaveDiscovery);
        _=device.RefreshConnections();
    }
}
