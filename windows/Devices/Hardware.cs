using System.Runtime.InteropServices;

using System.Management;
using NAudio.CoreAudioApi;
using System.Diagnostics;
namespace Isoletta;

internal static class Hardware
{
    [StructLayout(LayoutKind.Sequential)]
    struct Power { public byte Line, Flags, Percent, Saver; public uint Seconds, Full; }

    [DllImport("kernel32.dll")]
    static extern bool GetSystemPowerStatus(out Power state);

    public static (int Percent, bool Connected, bool Saving) Battery()
    {
        if (!GetSystemPowerStatus(out var p) || p.Percent > 100 || (p.Flags & 128) != 0)
            return (-1, true, false);
        return (p.Percent, p.Line == 1, p.Saver == 1);
    }

    // Reports a device that was plugged in, removed or made the default.
    internal static Action? DevicesChanged;
    sealed class DeviceEvents : NAudio.CoreAudioApi.Interfaces.IMMNotificationClient
    {
        public void OnDeviceStateChanged(string id, NAudio.CoreAudioApi.DeviceState state) => DevicesChanged?.Invoke();
        public void OnDeviceAdded(string id) => DevicesChanged?.Invoke();
        public void OnDeviceRemoved(string id) => DevicesChanged?.Invoke();
        public void OnDefaultDeviceChanged(DataFlow flow, Role role, string id) => DevicesChanged?.Invoke();
        public void OnPropertyValueChanged(string id, PropertyKey key) { }
    }
    static readonly DeviceEvents deviceEvents = new();
    static bool devicesWatched, noOutput;
    internal static bool SoundWatched => devicesWatched && (watchedVolume != null || noOutput);

    static readonly object audioLock = new();
    internal static object AudioLock => audioLock;
    static MMDeviceEnumerator? audioDevices;

    static MMDevice DefaultRenderDevice()
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.MTA)
        {
            using var temp = new MMDeviceEnumerator();
            return temp.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
        }
        if (audioDevices == null)
        {
            audioDevices = new MMDeviceEnumerator();
            try { devicesWatched = DevicesChanged != null && audioDevices.RegisterEndpointNotificationCallback(deviceEvents) == 0; }
            catch (Exception) { devicesWatched = false; }
        }
        return audioDevices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
    }

    // Reports a change made with the volume keys or by another app.
    internal static Action? SoundChanged;
    static MMDevice? watchedOutput;
    static AudioEndpointVolume? watchedVolume;
    static string watchedId = "";

    static void WatchOutput(MMDevice current)
    {
        if (SoundChanged == null || Thread.CurrentThread.GetApartmentState() != ApartmentState.MTA || current.ID == watchedId) return;
        StopWatchingOutput();
        watchedOutput = audioDevices!.GetDevice(current.ID);
        watchedVolume = watchedOutput.AudioEndpointVolume;
        watchedVolume.OnVolumeNotification += _ => SoundChanged?.Invoke();
        watchedId = current.ID;
    }

    static void StopWatchingOutput()
    {
        try { watchedOutput?.Dispose(); }
        catch (Exception) { }
        watchedOutput = null; watchedVolume = null; watchedId = "";
    }

    static void ResetAudio()
    {
        StopWatchingOutput();
        try { if (devicesWatched) audioDevices?.UnregisterEndpointNotificationCallback(deviceEvents); }
        catch (Exception) { }
        devicesWatched = false;
        try { audioDevices?.Dispose(); }
        catch (Exception) { }
        audioDevices = null;
    }

    public static (int Level, bool Muted) Sound(int? level = null, bool? mute = null)
    {
        lock (audioLock)
        {
            try
            {
                using var device = DefaultRenderDevice();
                noOutput = false;
                try { WatchOutput(device); }
                catch (Exception) { StopWatchingOutput(); }
                var volume = device.AudioEndpointVolume;
                if (level.HasValue) volume.MasterVolumeLevelScalar = Math.Clamp(level.Value,0,100)/100f;
                if (mute.HasValue) volume.Mute = mute.Value;
                return ((int)Math.Round(volume.MasterVolumeLevelScalar*100),volume.Mute);
            }
            // No output is connected. Windows reports the next one, so the watch stays.
            catch (COMException e) when (e.HResult == unchecked((int)0x80070490)) { StopWatchingOutput(); noOutput = true; return (-1,false); }
            catch (COMException) { ResetAudio(); return (-1,false); }
            catch (Exception) { return (-1,false); }
        }
    }

    public static List<(string Id,string Name,bool Current)> Outputs()
    {
        var found = new List<(string,string,bool)>();
        lock (audioLock)
        {
            try
            {
                using var devices = new MMDeviceEnumerator();
                using var current = devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
                foreach (var device in devices.EnumerateAudioEndPoints(DataFlow.Render,NAudio.CoreAudioApi.DeviceState.Active))
                    using (device) found.Add((device.ID,device.FriendlyName,device.ID==current.ID));
            }
            catch (Exception) { }
        }
        return found;
    }

    // Windows has no public call for this. Its own sound settings and other audio tools use the same interface.
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyClient { }
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        void Slot0(); void Slot1(); void Slot2(); void Slot3(); void Slot4();
        void Slot5(); void Slot6(); void Slot7(); void Slot8(); void Slot9();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id,Role role);
    }

    public static bool UseOutput(string id, bool calls = true)
    {
        lock (audioLock)
        {
            object? client = null;
            try
            {
                client = new PolicyClient();
                foreach (var role in calls ? new[]{Role.Console,Role.Multimedia,Role.Communications} : [Role.Multimedia])
                    if (((IPolicyConfig)client).SetDefaultEndpoint(id,role)!=0) return false;
                ResetAudio();
                using var devices = new MMDeviceEnumerator();
                using var now = devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
                return now.ID==id;
            }
            catch (Exception) { return false; }
            finally { if (client!=null) Marshal.FinalReleaseComObject(client); }
        }
    }

    public record StreamInfo(uint Pid, string Name, int Level, bool Mute, bool Active);
    public static List<StreamInfo> Mixer(uint? process = null, int? level = null, bool? mute = null)
    {
        var items = new List<StreamInfo>();
        lock (audioLock)
        {
            try
            {
                using var device = DefaultRenderDevice();
                var sessions = device.AudioSessionManager.Sessions;
                for (int i=0;i<sessions.Count;i++)
                {
                    try
                    {
                        using var session = sessions[i];
                        uint pid = session.GetProcessID;
                        if (pid == 0 || process != null && pid != process) continue;
                        using var app = Process.GetProcessById((int)pid);
                        var volume = session.SimpleAudioVolume;
                        if (process == pid)
                        {
                            if (level.HasValue) volume.Volume = Math.Clamp(level.Value,0,100)/100f;
                            if (mute.HasValue) volume.Mute = mute.Value;
                        }
                        items.Add(new(pid,app.ProcessName,(int)Math.Round(volume.Volume*100),volume.Mute,
                            session.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive));
                    }
                    catch (Exception) { /* Short-lived process or protected session. */ }
                }
            }
            catch (COMException) { ResetAudio(); }
            catch (Exception) { }
        }
        return items.OrderByDescending(a=>a.Active).DistinctBy(a=>a.Pid).ToList();
    }

    static readonly object brightnessLock = new();
    static bool noPanel, writeError;
    static byte[]? brightnessLevels;
    public static string DisplayError { get; private set; } = "";

    public static void ResetBrightness()
    {
        lock (brightnessLock)
        {
            noPanel = false;
            writeError = false;
            brightnessLevels = null;
            DisplayError = "";
        }
    }

    static int lastBrightness = -1;
    internal static void BrightnessSeen(int level) => lastBrightness = level;

    // Some displays only know steps such as 50 and 60. A small move from 50 has to reach the next step, not fall back.
    internal static byte SnapBrightness(int level, byte[]? steps, int current)
    {
        byte near = Nearest(level, steps);
        if (steps is not { Length: > 0 } || near != current || level == current) return near;
        var onward = steps.Where(s => level > current ? s > current : s < current);
        return onward.Any() ? level > current ? onward.Min() : onward.Max() : near;
    }

    static byte Nearest(int level, byte[]? steps)
    {
        byte target = (byte)Math.Clamp(level,0,100);
        if (steps is not { Length: > 0 }) return target;
        byte best = steps[0];
        int bestDiff = Math.Abs(best - target);
        foreach (byte s in steps)
        {
            int diff = Math.Abs(s - target);
            if (diff < bestDiff) { best = s; bestDiff = diff; }
        }
        return best;
    }

    static (int Level, string? Error) ReadBrightness()
    {
        try
        {
            using var query = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightness WHERE Active = TRUE");
            using var screens = query.Get();
            foreach (ManagementObject screen in screens)
            using (screen)
            {
                if (screen["Level"] is byte[] steps && steps.Length > 0) brightnessLevels = steps;
                lastBrightness = Convert.ToInt32(screen["CurrentBrightness"]);
                return (lastBrightness, null);
            }
            noPanel = true;
            return (-1, Tr("Dahili ekran bulunamadı","No internal display found"));
        }
        catch (ManagementException ex) when (ex.ErrorCode == ManagementStatus.NotSupported)
        {
            noPanel = true;
            return (-1, Tr("Dahili ekran bulunamadı","No internal display found"));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            return (-1, Tr("Parlaklık okunamadı","Could not read brightness") + $" · {ex.HResult:X8}");
        }
    }

    public static int Brightness(int? level = null)
    {
        lock (brightnessLock)
        {
            if (noPanel)
            {
                DisplayError = Tr("Dahili ekran bulunamadı","No internal display found");
                return -1;
            }
            if (!level.HasValue)
            {
                var (read, err) = ReadBrightness();
                if (read >= 0)
                {
                    if (!writeError) DisplayError = "";
                    return read;
                }
                writeError = false;
                DisplayError = err ?? "";
                return -1;
            }
            if (brightnessLevels == null)
            {
                var (probe, probeErr) = ReadBrightness();
                if (noPanel)
                {
                    writeError = false;
                    DisplayError = probeErr ?? Tr("Dahili ekran bulunamadı","No internal display found");
                    return -1;
                }
            }
            byte target = SnapBrightness(level.Value, brightnessLevels, lastBrightness);
            try
            {
                using var query = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active = TRUE");
                using var screens = query.Get();
                foreach (ManagementObject screen in screens)
                using (screen)
                {
                    using var args = screen.GetMethodParameters("WmiSetBrightness");
                    args["Timeout"] = 0u;
                    args["Brightness"] = target;
                    using var output = screen.InvokeMethod("WmiSetBrightness",args,null);
                    // Some monitor providers return no out parameters even on success.
                    // A successful command must be confirmed by the independent read endpoint.
                    if (output != null && output.Properties.Cast<PropertyData>().Any(p =>
                        p.Name == "ReturnValue" && p.Value is uint result && result != 0))
                    {
                        writeError = true;
                        DisplayError = Tr("Ekran değişikliği reddetti","Display rejected the change");
                        return -1;
                    }
                    for (int i=0;i<5;i++)
                    {
                        if (i>0) Thread.Sleep(35);
                        var (observed, _) = ReadBrightness();
                        if (observed == target)
                        {
                            writeError = false;
                            DisplayError = "";
                            return observed;
                        }
                    }
                    writeError = true;
                    DisplayError = Tr("Parlaklık doğrulanamadı","Could not verify brightness");
                    return -1;
                }
                noPanel = true;
                writeError = false;
                DisplayError = Tr("Dahili ekran bulunamadı","No internal display found");
            }
            catch (ManagementException ex) when (ex.ErrorCode == ManagementStatus.NotSupported)
            {
                noPanel = true;
                writeError = false;
                DisplayError = Tr("Dahili ekran bulunamadı","No internal display found");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                writeError = true;
                DisplayError = Tr("Parlaklık ayarlanamadı","Could not set brightness") + $" · {ex.HResult:X8}";
            }
            return -1;
        }
    }

    [DllImport("powrprof.dll")]
    static extern uint PowerGetActiveScheme(IntPtr root,out IntPtr guid);
    [DllImport("powrprof.dll")]
    static extern uint PowerSetActiveScheme(IntPtr root, ref Guid guid);
    [DllImport("powrprof.dll")]
    static extern uint PowerEnumerate(IntPtr root,IntPtr scheme,IntPtr group,uint access,uint index,out Guid buffer,ref uint size);
    [DllImport("powrprof.dll",CharSet=CharSet.Unicode)]
    static extern uint PowerReadFriendlyName(IntPtr root,ref Guid scheme,IntPtr group,IntPtr setting,
        [Out] byte[] buffer, ref uint size);

    internal static readonly Guid Balanced=new("381b4222-f694-41f0-9685-ff5bb260df2e");
    internal static readonly Guid Performance=new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    static readonly Guid Saver=new("a1841308-3541-4fab-bc81-f71556f20b4a");

    static Guid? ActivePlan()
    {
        if(PowerGetActiveScheme(0,out var ptr)!=0 || ptr==0)return null;
        try{return Marshal.PtrToStructure<Guid>(ptr);}
        finally{Marshal.FreeHGlobal(ptr);}
    }

    public static List<(Guid Id,string Name,bool Current)> Plans()
    {
        var plans = new List<(Guid,string,bool)>();
        var active=ActivePlan();
        // Modern Standby can filter the enumeration when Balanced is selected.
        // Check installed, readable schemes directly. Never create or reset a plan.
        var ids=new HashSet<Guid>{Balanced,Performance,Saver};
        if(active is Guid current)ids.Add(current);
        for (uint i=0;i<64;i++)
        {
            uint size=16;
            if (PowerEnumerate(0,0,0,16,i,out var id,ref size)!=0)break;
            ids.Add(id);
        }
        foreach(var value in ids)
        {
            var id=value;
            byte[] name=new byte[1024];
            uint size=(uint)name.Length;
            if(PowerReadFriendlyName(0,ref id,0,0,name,ref size)==0 && size>2)
                plans.Add((id,System.Text.Encoding.Unicode.GetString(name,0,(int)size).TrimEnd('\0'),id==active));
        }
        return plans;
    }

    public static bool ChoosePlan(Guid id) => PowerSetActiveScheme(0,ref id)==0 && ActivePlan()==id;
}
