using Windows.Devices.Enumeration;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Foundation;
using System.Windows.Threading;

namespace Isoletta;

internal sealed class NearbyDevices : IDisposable
{
    internal record Entry(string Name,bool Connected,bool Paired,bool LowEnergy,DeviceInformation? Info)
    {
        public string Key => Info?.Id ?? Name;
        public string Address => Info?.Properties.GetValueOrDefault("System.Devices.Aep.DeviceAddress") as string ?? "";
        public Guid Container => Guid.TryParse(Info?.Properties.GetValueOrDefault("System.Devices.Aep.ContainerId")?.ToString(),out var id)?id:Guid.Empty;
    }

    const string Classic = "{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}";
    const string Le = "{bb7bb05e-5972-42b5-94fc-76eaa7084d49}";
    static readonly string[] fields = ["System.Devices.Aep.IsConnected","System.Devices.Aep.DeviceAddress",
        "System.Devices.Aep.ContainerId","System.Devices.Aep.ProtocolId","System.Devices.Aep.IsPresent"];
    readonly DeviceWatcher watcher;
    readonly Dictionary<string,DeviceInformation> found = [];
    readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
    readonly DispatcherTimer render = new() { Interval=TimeSpan.FromMilliseconds(310) };
    readonly Action<List<Entry>,bool> report;
    bool disposed;

    public NearbyDevices(Action<List<Entry>,bool> report)
    {
        this.report = report;
        string query = $"(System.Devices.Aep.ProtocolId:=\"{Classic}\" OR System.Devices.Aep.ProtocolId:=\"{Le}\")";
        watcher=DeviceInformation.CreateWatcher(query,fields,DeviceInformationKind.AssociationEndpoint);
        watcher.Added+=Added;
        watcher.Updated+=Updated;
        watcher.Removed+=Removed;
        watcher.EnumerationCompleted+=Completed;
        watcher.Stopped+=Completed;
        render.Tick+=Flush;
    }

    public void Start() => watcher.Start();
    void Post(Action change) => ui.BeginInvoke(new Action(()=>{
        if (disposed) return;
        change();
        if (!render.IsEnabled) render.Start();
    }));
    void Added(DeviceWatcher w,DeviceInformation item)=>Post(()=>found[item.Id]=item);
    void Updated(DeviceWatcher w,DeviceInformationUpdate item)=>Post(()=>{
        if(found.TryGetValue(item.Id,out var value)) value.Update(item);
    });
    void Removed(DeviceWatcher w,DeviceInformationUpdate item)=>Post(()=>found.Remove(item.Id));
    void Completed(DeviceWatcher w,object args)=>Post(()=>{});

    void Flush(object? sender,EventArgs e)
    {
        render.Stop();
        if (disposed) return;
        var devices = new List<Entry>();
        foreach (var item in found.Values)
        {
            if (string.IsNullOrWhiteSpace(item.Name) && !item.Pairing.IsPaired) continue;
            bool le=item.Id.StartsWith("BluetoothLE",StringComparison.OrdinalIgnoreCase) ||
                string.Equals(item.Properties.GetValueOrDefault("System.Devices.Aep.ProtocolId")?.ToString()?.Trim('{','}'),Le.Trim('{','}'),StringComparison.OrdinalIgnoreCase);
            devices.Add(new(string.IsNullOrWhiteSpace(item.Name) ? Tr("Bluetooth cihazı","Bluetooth device") : item.Name,
                item.Properties.GetValueOrDefault("System.Devices.Aep.IsConnected") is true,item.Pairing.IsPaired,le,item));
        }
        report(devices.OrderByDescending(d=>d.Connected).ThenByDescending(d=>d.Paired)
            .ThenBy(d=>d.LowEnergy).ThenBy(d=>d.Name)
            .DistinctBy(d=>d.Address.Length>0 ? d.Address : d.Key).ToList(),
            watcher.Status is DeviceWatcherStatus.EnumerationCompleted or DeviceWatcherStatus.Aborted);
    }

    public void Dispose()
    {
        disposed=true;
        render.Stop();
        watcher.Added-=Added;
        watcher.Updated-=Updated;
        watcher.Removed-=Removed;
        watcher.EnumerationCompleted-=Completed;
        watcher.Stopped-=Completed;
        if (watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted) watcher.Stop();
    }
}

internal sealed class BluetoothLinks : IDisposable
{
    sealed record Lease(BluetoothLEDevice Device,GattSession Session,TypedEventHandler<BluetoothLEDevice,object> Handler);
    readonly object gate = new();
    readonly Dictionary<string,Lease> leases = [];
    public bool Owns(NearbyDevices.Entry item)
    {
        lock (gate) return leases.ContainsKey(item.Key);
    }

    public async Task<string> Connect(NearbyDevices.Entry item,CancellationToken token)
    {
        if (Owns(item)) return Tr("Bağlantı zaten etkin.","Already connected.");
        if (!item.LowEnergy)
        {
            if (item.Container == Guid.Empty || !await Task.Run(()=>BluetoothAudio.Send(item.Container,true),token))
                return Tr("Bu cihazın bağlantısını Windows veya cihazın kendisi başlatıyor.","Windows or the device itself initiates this connection.");
            return await Verify(item,true,token);
        }
        var device=await BluetoothLEDevice.FromIdAsync(item.Key).AsTask(token);
        if (device==null) return Tr("Cihaza ulaşılamadı.","Could not reach the device.");
        GattSession? session=null;
        bool kept=false;
        try
        {
            session=await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId).AsTask(token);
            if (session==null || !session.CanMaintainConnection) return Tr("Bu cihaz GATT bağlantısını desteklemiyor.","This device does not support GATT connections.");
            session.MaintainConnection=true;
            for (int i=0;i<50;i++)
            {
                token.ThrowIfCancellationRequested();
                if (device.ConnectionStatus==BluetoothConnectionStatus.Connected)
                {
                    TypedEventHandler<BluetoothLEDevice,object> handler=(sender,_)=>{
                        if (sender.ConnectionStatus==BluetoothConnectionStatus.Disconnected) Drop(item.Key,sender);
                    };
                    device.ConnectionStatusChanged+=handler;
                    var lease=new Lease(device,session,handler);
                    Lease? prior=null;
                    lock (gate)
                    {
                        leases.TryGetValue(item.Key,out prior);
                        leases[item.Key]=lease;
                        kept=true;
                    }
                    if (prior!=null) Release(prior);
                    if (device.ConnectionStatus==BluetoothConnectionStatus.Disconnected)
                    {
                        Drop(item.Key,device);
                        return Tr("Bağlantı doğrulanamadı.","Could not verify the connection.");
                    }
                    return Tr("Bağlantı kuruldu.","Connected.");
                }
                await Task.Delay(200,token);
            }
            return Tr("Cihaz bağlantı isteğine yanıt vermedi.","The device did not respond to the connection request.");
        }
        finally
        {
            if (!kept)
            {
                if (session!=null)
                {
                    try { session.MaintainConnection=false; }
                    catch (Exception) { }
                    session.Dispose();
                }
                device.Dispose();
            }
        }
    }

    void Drop(string key,BluetoothLEDevice expected)
    {
        Lease? lease=null;
        lock (gate)
        {
            if (leases.TryGetValue(key,out var found) && ReferenceEquals(found.Device,expected))
            {
                leases.Remove(key);
                lease=found;
            }
        }
        if (lease!=null) Release(lease);
    }

    public async Task<string> Disconnect(NearbyDevices.Entry item,CancellationToken token)
    {
        Lease? link=null;
        bool released;
        lock (gate) released=leases.Remove(item.Key,out link);
        if (link!=null) Release(link);
        if (!item.LowEnergy && item.Container!=Guid.Empty)
        {
            if (await Task.Run(()=>BluetoothAudio.Send(item.Container,false),token))
                return await Verify(item,false,token);
        }
        if (!released && !await Task.Run(()=>BluetoothAudio.DisconnectAddress(item.Address),token))
            return Tr("Windows bu cihazın bağlantısını kesemedi.","Windows could not disconnect this device.");
        return await Verify(item,false,token);
    }

    static async Task<string> Verify(NearbyDevices.Entry item,bool expected,CancellationToken token)
    {
        for(int i=0;i<20;i++)
        {
            await Task.Delay(350,token);
            var live=await DeviceInformation.CreateFromIdAsync(item.Key,["System.Devices.Aep.IsConnected"],
                DeviceInformationKind.AssociationEndpoint).AsTask(token);
            if(live?.Properties.GetValueOrDefault("System.Devices.Aep.IsConnected") is bool status && status==expected)
                return expected ? Tr("Bağlantı kuruldu.","Connected.") : Tr("Bağlantı kesildi.","Disconnected.");
        }
        return expected ? Tr("Bağlantı doğrulanamadı.","Could not verify the connection.") : Tr("Windows bağlantıyı hâlâ etkin gösteriyor.","Windows still shows the connection as active.");
    }

    static void Release(Lease lease)
    {
        try { lease.Device.ConnectionStatusChanged-=lease.Handler; }
        catch (Exception) { }
        try { lease.Session.MaintainConnection=false; }
        catch (Exception) { /* Device already removed. */ }
        lease.Session.Dispose();
        lease.Device.Dispose();
    }
    public void Dispose()
    {
        Lease[] all;
        lock (gate)
        {
            all=[.. leases.Values];
            leases.Clear();
        }
        foreach (var link in all) Release(link);
    }
}
