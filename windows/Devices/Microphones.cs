using System.IO;
using NAudio.CoreAudioApi;

namespace Isoletta;

// Muted is null when Windows reports no recording input. Left counts the inputs that refused the change.
internal readonly record struct MicrophoneState(bool? Muted, int Left = 0);

// Calls, recorders and browsers can each use a different input, so muting only the default one is not enough.
internal static class Microphones
{
    // Inputs that Isoletta muted. Only these open again; one that was already off stays off.
    static readonly HashSet<string> ours = [];
    // Inputs that were there when muting began. A new one is muted too. A known one that opened again was opened by the user.
    static readonly HashSet<string> known = [];
    static bool holding, loaded;
    // While this is true a new input is muted too, also when Ada is hidden or off.
    internal static bool Holding => holding;

    // Another app or a key on the headset can mute an input. Meeting apps move the level all the time, so only a mute counts.
    internal static Action? Changed;
    static readonly List<MMDevice> watched = [];
    static readonly HashSet<string> watchedIds = [];

    static void Watch(MMDeviceEnumerator devices, List<Input> inputs)
    {
        if (Changed == null || watchedIds.SetEquals(inputs.Select(i => i.Id))) return;
        foreach (var old in watched) try { old.Dispose(); } catch (Exception) { }
        watched.Clear();
        watchedIds.Clear();
        foreach (var input in inputs)
        {
            // One that cannot report is not tried again. The regular reading covers it.
            watchedIds.Add(input.Id);
            MMDevice? device = null;
            try
            {
                device = devices.GetDevice(input.Id);
                bool was = input.Muted;
                device.AudioEndpointVolume.OnVolumeNotification += data => { if (data.Muted != was) { was = data.Muted; Changed?.Invoke(); } };
                watched.Add(device);
            }
            catch (Exception) { try { device?.Dispose(); } catch (Exception) { } }
        }
    }

    static string File => Path.Combine(Sidebar.Folder, "microphones.txt");

    internal readonly record struct Input(string Id, bool Muted, bool Default);

    internal static string[] ToMute(IEnumerable<Input> inputs) => [.. inputs.Where(i => !i.Muted).Select(i => i.Id)];

    // After an unknown mute, for example in Windows Settings, the button opens what calls and apps use by default.
    internal static string[] ToOpen(IReadOnlyCollection<Input> inputs, IReadOnlySet<string> ours)
    {
        var mine = inputs.Where(i => i.Muted && ours.Contains(i.Id)).ToArray();
        return [.. (mine.Length > 0 ? mine : inputs.Where(i => i.Muted && i.Default)).Select(i => i.Id)];
    }

    internal static string[] Arrived(IEnumerable<Input> inputs, IReadOnlySet<string> known) =>
        [.. inputs.Where(i => !i.Muted && !known.Contains(i.Id)).Select(i => i.Id)];

    static bool? AllMuted(IReadOnlyCollection<Input> inputs) => inputs.Count == 0 ? null : inputs.All(i => i.Muted);

    public static MicrophoneState Read()
    {
        lock (Hardware.AudioLock)
        {
            try
            {
                using var devices = new MMDeviceEnumerator();
                var inputs = Inputs(devices);
                if (Load() && ours.Count > 0 && AllMuted(inputs) == true)
                {
                    holding = true;
                    known.UnionWith(inputs.Select(i => i.Id));
                }
                // Opened in Windows, by a headset button or by a meeting app: the user is no longer muted.
                if (holding && inputs.Any(i => !i.Muted && known.Contains(i.Id))) holding = false;
                if (holding && Arrived(inputs, known) is { Length: > 0 } fresh)
                {
                    foreach (var id in fresh) { known.Add(id); if (Set(devices, id, true)) ours.Add(id); }
                    Save();
                    inputs = Inputs(devices);
                }
                Watch(devices, inputs);
                return new(AllMuted(inputs));
            }
            catch (Exception) { return new(null); }
        }
    }

    public static MicrophoneState Set(bool mute)
    {
        lock (Hardware.AudioLock)
        {
            try
            {
                using var devices = new MMDeviceEnumerator();
                var inputs = Inputs(devices);
                if (inputs.Count == 0) return new(null);
                Load();
                int failed = 0;
                if (mute)
                {
                    foreach (var id in ToMute(inputs)) if (Set(devices, id, true)) ours.Add(id); else failed++;
                    known.Clear();
                    known.UnionWith(inputs.Select(i => i.Id));
                    holding = failed == 0;
                }
                else
                {
                    var refused = ToOpen(inputs, ours).Where(id => !Set(devices, id, false)).ToHashSet();
                    failed = refused.Count;
                    // One that refused stays on the list for the next try, and so does one that is unplugged now: Windows keeps it muted.
                    ours.ExceptWith(inputs.Select(i => i.Id).Where(id => !refused.Contains(id)));
                    known.Clear();
                    holding = false;
                }
                Save();
                return new(AllMuted(Inputs(devices)), failed);
            }
            catch (Exception) { return new(null); }
        }
    }

    // Reads the value back: a driver can accept a change and ignore it.
    static bool Set(MMDeviceEnumerator devices, string id, bool mute)
    {
        try
        {
            using var device = devices.GetDevice(id);
            device.AudioEndpointVolume.Mute = mute;
            return device.AudioEndpointVolume.Mute == mute;
        }
        catch (Exception) { return false; }
    }

    internal static List<Input> Inputs(MMDeviceEnumerator devices)
    {
        var defaults = new HashSet<string>();
        foreach (var role in new[] { Role.Communications, Role.Multimedia, Role.Console })
            try { using var device = devices.GetDefaultAudioEndpoint(DataFlow.Capture, role); defaults.Add(device.ID); }
            catch (Exception) { }
        var inputs = new List<Input>();
        foreach (var device in devices.EnumerateAudioEndPoints(DataFlow.Capture, NAudio.CoreAudioApi.DeviceState.Active))
            using (device)
                // An input that cannot be read counts as open. Showing it as muted would be a guess.
                inputs.Add(new(device.ID, Muted(device), defaults.Contains(device.ID)));
        return inputs;
    }

    static bool Muted(MMDevice device)
    {
        try { return device.AudioEndpointVolume.Mute; }
        catch (Exception) { return false; }
    }

    // Windows keeps an input muted after Isoletta closes. Without this list the next start could not open them all.
    static bool Load()
    {
        if (loaded) return false;
        loaded = true;
        try { if (System.IO.File.Exists(File)) ours.UnionWith(System.IO.File.ReadAllLines(File).Where(l => l.Length > 0)); }
        catch (Exception) { }
        return true;
    }

    static void Save()
    {
        try
        {
            if (ours.Count == 0) { System.IO.File.Delete(File); return; }
            Directory.CreateDirectory(Sidebar.Folder);
            System.IO.File.WriteAllLines(File, ours);
        }
        catch (Exception) { }
    }
}
