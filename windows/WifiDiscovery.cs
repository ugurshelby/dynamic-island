using Windows.Devices.WiFi;
using Windows.Security.Credentials;
using Windows.Networking.Connectivity;

namespace Kenar;

internal static partial class Networks
{
    public record AccessPoint(string Name,string Security,int Bars,bool Connected,
        bool Open, Profile? Saved,WiFiAdapter? Adapter,WiFiAvailableNetwork? Network)
    {
        public bool Enterprise => Security=="Kurumsal";
        public string Detail => Connected ? "Bağlı" : Saved!=null ? "Kayıtlı" : Security;
    }

    public static async Task<List<AccessPoint>> Scan(CancellationToken token)
    {
        var permission = await WiFiAdapter.RequestAccessAsync().AsTask(token);
        if (permission != WiFiAccessStatus.Allowed) throw new UnauthorizedAccessException();
        var adapters = await WiFiAdapter.FindAllAdaptersAsync().AsTask(token);
        if (adapters.Count == 0) throw new InvalidOperationException("Wi-Fi bağdaştırıcısı bulunamadı.");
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
                bool open=n.SecuritySettings.NetworkEncryptionType==NetworkEncryptionType.None;
                string security = open ? "Açık ağ" : auth switch {
                    "Rsna" or "Wpa" or "Wpa3" or "Wpa3Enterprise" => "Kurumsal",
                    "RsnaPsk" => "WPA2", "WpaPsk" => "WPA", "Wpa3Sae" => "WPA3", _ => "Parola gerekli"
                };
                var profile=saved.FirstOrDefault(p=>p.Adapter==id && p.Name==n.Ssid);
                results.Add(new(n.Ssid,security,n.SignalBars,ssid==n.Ssid,open,profile,adapter,n));
            }
        }
        return results.OrderByDescending(n=>n.Connected).ThenByDescending(n=>n.Bars)
            .DistinctBy(n=>n.Name).ToList();
    }

    public static async Task<string?> Join(AccessPoint ap,string? password)
    {
        if (ap.Adapter==null || ap.Network==null) return "Ağ artık görünmüyor.";
        if (password==null && ap.Saved!=null)
            return await Task.Run(()=>Connect(ap.Saved)) ? null : "Kayıtlı bağlantı kurulamadı.";
        WiFiConnectionResult response;
        if (ap.Open)
            response=await ap.Adapter.ConnectAsync(ap.Network,WiFiReconnectionKind.Manual);
        else
        {
            if (string.IsNullOrEmpty(password)) return "Parolayı gir.";
            var credential=new PasswordCredential { Password=password };
            password=null;
            try { response=await ap.Adapter.ConnectAsync(ap.Network,WiFiReconnectionKind.Manual,credential); }
            finally { credential.Password=string.Empty; }
        }
        if (response.ConnectionStatus != WiFiConnectionStatus.Success)
            return response.ConnectionStatus switch {
                WiFiConnectionStatus.InvalidCredential => "Parola kabul edilmedi.",
                WiFiConnectionStatus.NetworkNotAvailable => "Ağ artık görünmüyor.",
                WiFiConnectionStatus.AccessRevoked => "Windows bağlantıya izin vermedi.",
                _ => "Bağlantı kurulamadı. Ağı ve parolayı kontrol et."
            };
        for (int i=0;i<12;i++)
        {
            var current=await ap.Adapter.NetworkAdapter.GetConnectedProfileAsync();
            if (current?.IsWlanConnectionProfile == true &&
                current.WlanConnectionProfileDetails.GetConnectedSsid()==ap.Name) return null;
            await Task.Delay(250);
        }
        return "Bağlantı doğrulanamadı.";
    }
}
