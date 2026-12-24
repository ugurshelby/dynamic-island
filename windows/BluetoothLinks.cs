using Windows.Devices.Enumeration;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using System.Windows.Threading;

namespace Kenar;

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
            devices.Add(new(string.IsNullOrWhiteSpace(item.Name) ? "Bluetooth cihazı" : item.Name,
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
    readonly Dictionary<string,(BluetoothLEDevice Device,GattSession Session)> leases = [];
    public bool Owns(NearbyDevices.Entry item) => leases.ContainsKey(item.Key);
    public async Task<string> Connect(NearbyDevices.Entry item,CancellationToken token)
    {
        if (Owns(item)) return "Bağlantı zaten etkin.";
        if (!item.LowEnergy)
        {
            if (item.Container == Guid.Empty || !await Task.Run(()=>BluetoothAudio.Send(item.Container,true),token))
                return "Bu cihazın bağlantısını Windows veya cihazın kendisi başlatıyor.";
            return await Verify(item,true,token);
        }
        var device=await BluetoothLEDevice.FromIdAsync(item.Key).AsTask(token);
        if (device==null) return "Cihaza ulaşılamadı.";
        GattSession? session=null;
        try
        {
            session=await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId).AsTask(token);
            if (session==null || !session.CanMaintainConnection) return "Bu cihaz GATT bağlantısını desteklemiyor.";
            session.MaintainConnection=true;
            for (int i=0;i<50;i++)
            {
                token.ThrowIfCancellationRequested();
                if (device.ConnectionStatus==BluetoothConnectionStatus.Connected)
                {
                    leases.Add(item.Key,(device,session));
                    return "Bağlantı kuruldu.";
                }
                await Task.Delay(200,token);
            }
            return "Cihaz bağlantı isteğine yanıt vermedi.";
        }
        finally
        {
            if (!Owns(item)) { session?.Dispose(); device.Dispose(); }
        }
    }

    public async Task<string> Disconnect(NearbyDevices.Entry item,CancellationToken token)
    {
        bool released=leases.Remove(item.Key,out var link);
        if (released) Release(link);
        if (!item.LowEnergy && item.Container!=Guid.Empty)
        {
            if (await Task.Run(()=>BluetoothAudio.Send(item.Container,false),token))
                return await Verify(item,false,token);
        }
        if (!released && !await Task.Run(()=>BluetoothAudio.DisconnectAddress(item.Address),token))
            return "Windows bu cihazın bağlantısını kesemedi.";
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
                return expected ? "Bağlantı kuruldu." : "Bağlantı kesildi.";
        }
        return expected ? "Bağlantı doğrulanamadı." : "Windows bağlantıyı hâlâ etkin gösteriyor.";
    }

    static void Release((BluetoothLEDevice Device,GattSession Session) lease)
    {
        try { lease.Session.MaintainConnection=false; }
        catch (Exception) { /* Device already removed. */ }
        lease.Session.Dispose();
        lease.Device.Dispose();
    }
    public void Dispose()
    {
        foreach (var link in leases.Values) Release(link);
        leases.Clear();
    }
}
