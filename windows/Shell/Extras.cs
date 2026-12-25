using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using static Isoletta.Kit;

namespace Isoletta;

internal sealed partial class Sidebar
{
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint state);
    const uint Continuous = 0x80000000, SystemRequired = 1, DisplayRequired = 2;
    bool awake;
    internal bool IsAwake => awake;

    // The request belongs to the interface thread and Windows drops it when Isoletta exits.
    internal void KeepAwake(bool on)
    {
        if (on == awake) return;
        if (!preview && SetThreadExecutionState(on ? Continuous | SystemRequired | DisplayRequired : Continuous) == 0)
        {
            Message(Tr("Windows isteği kabul etmedi", "Windows did not accept the request"));
            return;
        }
        awake = on;
        island?.Notify(new("awake", on ? Tr("Ekran açık kalacak", "Screen stays on") : Tr("Ekran kapanabilir", "Screen can turn off"),
            on ? Tr("Kapatmak için yeniden dokun", "Tap again to turn off") : Tr("Windows ayarların geçerli", "Your Windows settings apply"), "cup", Amber, Page.Home, Priority: 2));
        UpdateLabels();
    }

    // A forgotten request must not empty the battery.
    void CheckAwake()
    {
        if (!awake) return;
        // Some pages do not refresh the battery, and Ada can be off.
        if (!preview) device.Battery = Hardware.Battery();
        var power = device.Battery;
        if (power.Connected || power.Percent is < 0 or > 20) return;
        KeepAwake(false);
    }

    bool writingMicrophone;
    internal async void ToggleMicrophone()
    {
        if (writingMicrophone) return;
        writingMicrophone = true;
        try
        {
            var now = await Task.Run(Microphones.Read);
            var applied = now.Muted is bool muted ? await Task.Run(() => Microphones.Set(!muted)) : now;
            device.MicrophoneMuted = applied.Muted;
            if (applied.Muted == null) Message(Tr("Mikrofon bulunamadı", "No microphone found"));
            else if (applied.Left > 0) Message(now.Muted == true ? Tr("Bazı mikrofonlar açılamadı", "Some microphones are still off") : Tr("Bazı mikrofonlar hâlâ açık", "Some microphones are still on"));
            // Without a visible island the result still has to reach the user.
            else if (island == null || island.IsHidden) (applied.Muted.Value ? System.Media.SystemSounds.Hand : System.Media.SystemSounds.Asterisk).Play();
        }
        finally { writingMicrophone = false; }
        UpdateLabels();
    }

    bool checkingUpdate;
    async void CheckForUpdate()
    {
        if (checkingUpdate || preview) return;
        checkingUpdate = true;
        Message(Tr("Denetleniyor…", "Checking…"));
        try
        {
            var latest = await Updates.Latest();
            if (latest > Updates.Current)
            {
                Message(Tr($"{latest} sürümü hazır", $"Version {latest} is ready"));
                Open(Updates.Page);
            }
            else Message(Tr("Isoletta güncel", "Isoletta is up to date"));
        }
        catch (Exception) { Message(Tr("Sürüm bilgisi alınamadı", "Could not check for updates")); }
        finally { checkingUpdate = false; }
    }
}

// Runs only when the user asks. Nothing about the user or the computer is sent.
internal static class Updates
{
    public const string Page = "https://github.com/ugurshelby/dynamic-island/releases/latest";
    const string Source = "https://api.github.com/repos/ugurshelby/dynamic-island/releases/latest";

    public static Version Current
    {
        get
        {
            var v = typeof(Updates).Assembly.GetName().Version ?? new Version(0, 0, 0);
            return new(v.Major, v.Minor, Math.Max(0, v.Build));
        }
    }

    public static async Task<Version> Latest()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 1 << 20 };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Isoletta");
        using var document = JsonDocument.Parse(await client.GetStringAsync(Source));
        return Parse(document.RootElement.GetProperty("tag_name").GetString());
    }

    internal static Version Parse(string? tag) =>
        Version.TryParse(tag?.TrimStart('v'), out var version) && version.Build >= 0
            ? new(version.Major, version.Minor, version.Build)
            : throw new FormatException("Unknown version");
}

// A small local log, so a report can say what went wrong. It is never sent anywhere.
internal static class Faults
{
    const int Limit = 64 * 1024;
    static readonly object gate = new();
    static readonly Queue<long> recent = new();

    public static void Write(Exception? error, string folder)
    {
        try
        {
            lock (gate)
            {
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "errors.log");
                if (File.Exists(path) && new FileInfo(path).Length > Limit) File.Move(path, path + ".old", true);
                File.AppendAllText(path, $"{DateTimeOffset.Now:u} {Updates.Current} {error}\n\n");
            }
        }
        catch (Exception) { }
    }

    // One failed click should not close the panel. A repeating failure must not run forever.
    public static bool CanContinue(long now)
    {
        recent.Enqueue(now);
        while (now - recent.Peek() > 10_000) recent.Dequeue();
        return recent.Count <= 5;
    }
}
