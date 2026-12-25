using Windows.Devices.WiFi;
using Windows.Security.Credentials;
using Windows.Networking.Connectivity;

namespace Isoletta;

internal static partial class Networks
{
    public record AccessPoint(string Name,string Security,int Bars,bool Connected,
        bool Open, Profile? Saved,WiFiAdapter? Adapter,WiFiAvailableNetwork? Network,bool Enterprise=false)
    {
        public string Detail => Connected ? Tr("Bağlı","Connected") : Saved!=null ? Tr("Kayıtlı","Saved") : Security;
    }

    public static async Task<List<AccessPoint>> Scan(CancellationToken token)
    {
        var permission = await WiFiAdapter.RequestAccessAsync().AsTask(token);
        if (permission != WiFiAccessStatus.Allowed) throw new UnauthorizedAccessException();
        var adapters = await WiFiAdapter.FindAllAdaptersAsync().AsTask(token);
        if (adapters.Count == 0) throw new InvalidOperationException(Tr("Wi-Fi bağdaştırıcısı bulunamadı.","No Wi-Fi adapter found."));
        var saved = await Task.Run(Profiles,token);
        var results = new List<AccessPoint>();
        foreach (var adapter in adapters)
        {
            await adapter.ScanAsync().AsTask(token);
            var current = await adapter.NetworkAdapter.GetConnectedProfileAsync().AsTask(token);
            string? ssid = current?.IsWlanConnectionProfile == true ?
                current.WlanConnectionProfileDetails.GetConnectedSsid() : null;
            var id = adapter.NetworkAdapter.NetworkAdapterId;
            foreach (var n in adapter.NetworkReport.AvailableNetworks.Where(a=>a.Ssid.Length>0))
            {
                string auth=n.SecuritySettings.NetworkAuthenticationType.ToString();
                bool open=n.SecuritySettings.NetworkEncryptionType==NetworkEncryptionType.None || auth=="Owe";
                bool enterprise=!open && auth is "Rsna" or "Wpa" or "Wpa3" or "Wpa3Enterprise" or "Wpa3Enterprise192Bits";
                string security = open ? Tr("Açık ağ","Open network") : enterprise ? Tr("Kurumsal","Enterprise") : auth switch {
                    "RsnaPsk" => "WPA2", "WpaPsk" => "WPA", "Wpa3Sae" => "WPA3", _ => Tr("Parola gerekli","Password required")
                };
                var profile=saved.FirstOrDefault(p=>p.Adapter==id && p.Ssid==n.Ssid && p.Open==open);
                results.Add(new(n.Ssid,security,n.SignalBars,ssid==n.Ssid,open,profile,adapter,n,enterprise));
            }
        }
        return results.OrderByDescending(n=>n.Connected).ThenByDescending(n=>n.Bars)
            .DistinctBy(n=>n.Name).ToList();
    }

    public static async Task<string?> Join(AccessPoint ap,string? password,CancellationToken token=default)
    {
        if (ap.Adapter==null || ap.Network==null) return Tr("Ağ artık görünmüyor.","Network is no longer in range.");
        if (password==null && ap.Saved!=null)
            return await Task.Run(()=>Connect(ap.Saved,token),token) ? null : Tr("Kayıtlı bağlantı kurulamadı.","Could not connect with the saved profile.");
        WiFiConnectionResult response;
        if (ap.Open)
            response=await ap.Adapter.ConnectAsync(ap.Network,WiFiReconnectionKind.Manual).AsTask(token);
        else
        {
            if (string.IsNullOrEmpty(password)) return Tr("Parolayı gir.","Enter the password.");
            var credential=new PasswordCredential { Password=password };
            password=null;
            try { response=await ap.Adapter.ConnectAsync(ap.Network,WiFiReconnectionKind.Manual,credential).AsTask(token); }
            finally { credential.Password=string.Empty; }
        }
        if (response.ConnectionStatus != WiFiConnectionStatus.Success)
            return response.ConnectionStatus switch {
                WiFiConnectionStatus.InvalidCredential => Tr("Parola kabul edilmedi.","Password was not accepted."),
                WiFiConnectionStatus.NetworkNotAvailable => Tr("Ağ artık görünmüyor.","Network is no longer in range."),
                WiFiConnectionStatus.AccessRevoked => Tr("Windows bağlantıya izin vermedi.","Windows denied the connection."),
                _ => Tr("Bağlantı kurulamadı. Ağı ve parolayı kontrol et.","Could not connect. Check the network and password.")
            };
        for (int i=0;i<12;i++)
        {
            var current=await ap.Adapter.NetworkAdapter.GetConnectedProfileAsync().AsTask(token);
            if (current?.IsWlanConnectionProfile == true &&
                current.WlanConnectionProfileDetails.GetConnectedSsid()==ap.Name) return null;
            await Task.Delay(250,token);
        }
        return Tr("Bağlantı doğrulanamadı.","Could not verify the connection.");
    }
}
