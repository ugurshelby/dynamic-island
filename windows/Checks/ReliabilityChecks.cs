using System.Globalization;
using System.IO;
using Windows.Devices.Radios;

namespace Isoletta;

// Checks for losses and wrong statements that were found in review. None of them touches a device or a user file.
internal static class ReliabilityChecks
{
    static void Require(bool ok, string name) { if (!ok) throw new InvalidOperationException("Reliability · " + name); }

    public static void Run(List<string> log)
    {
        Microphone();
        Notes();
        Require(Hardware.SnapBrightness(54, [0, 10, 40, 50, 60, 100], 50) == 60, "coarse brightness up");
        Require(Hardware.SnapBrightness(46, [0, 10, 40, 50, 60, 100], 50) == 40, "coarse brightness down");
        Require(Hardware.SnapBrightness(50, [0, 50, 100], 50) == 50 && Hardware.SnapBrightness(104, [0, 50, 100], 100) == 100 &&
            Hardware.SnapBrightness(54, [.. Enumerable.Range(0, 101).Select(n => (byte)n)], 50) == 54 && Hardware.SnapBrightness(54, null, 50) == 54, "fine brightness");
        Require(DeviceState.Plan([RadioState.Off, RadioState.On]) is (RadioState.Off, [1]), "second adapter on");
        Require(DeviceState.Plan([RadioState.Off, RadioState.Disabled, RadioState.Off]) is (RadioState.On, [0, 2]), "adapters off");
        Require(DeviceState.Plan([RadioState.Disabled]).Change.Length == 0, "disabled adapter");
        Require(Locale.FollowsTurkish(new CultureInfo("tr-TR")) && !Locale.FollowsTurkish(new CultureInfo("en-US")) &&
            !Locale.FollowsTurkish(new CultureInfo("de-DE")), "display language");
        Share();
        log.Add("Microphones, note safety, brightness steps, adapters, display language and unreachable share OK");
    }

    static void Microphone()
    {
        Microphones.Input Input(string id, bool muted, bool preferred = false) => new(id, muted, preferred);
        var none = new HashSet<string>();
        Require(Microphones.ToMute([Input("built-in", false), Input("headset", true, true)]) is ["built-in"], "every open input");
        Require(Microphones.ToOpen([Input("a", true), Input("b", true, true)], new HashSet<string> { "a" }) is ["a"], "opens only its own");
        Require(Microphones.ToOpen([Input("a", true), Input("b", true, true)], none) is ["b"], "opens the default after an outside mute");
        Require(Microphones.Arrived([Input("a", false), Input("new", false)], new HashSet<string> { "a" }) is ["new"], "new input while muted");
    }

    static void Notes()
    {
        string folder = Directory.CreateTempSubdirectory("Isoletta-note").FullName, path = Path.Combine(folder, "not.txt");
        try
        {
            Require(!Sidebar.SaveText(path, "bir", null) && File.ReadAllText(path) == "bir", "first save");
            Require(!Sidebar.SaveText(path, "iki", "bir") && Directory.GetFiles(folder).Length == 1, "ordinary save");
            File.WriteAllText(path, "diğer oturum");
            Require(Sidebar.SaveText(path, "üç", "iki") && File.ReadAllText(path) == "üç", "save after another session");
            Require(Directory.GetFiles(folder, "not-*.txt") is [var kept] && File.ReadAllText(kept) == "diğer oturum", "text of the other session");
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                bool refused = false;
                try { Sidebar.SaveText(path, "dört", "üç"); } catch (IOException) { refused = true; }
                Require(refused, "locked file reported");
            }
            Require(File.ReadAllText(path) == "üç" && Directory.GetFiles(folder, "*.tmp").Length == 0, "locked file unchanged");
        }
        finally { Directory.Delete(folder, true); }
    }

    static void Share()
    {
        var probe = Shelf.Probe;
        try
        {
            Shelf.Probe = _ => { Thread.Sleep(1200); return false; };
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var there = Shelf.Existing([@"\\isoletta-check\a.txt", @"\\isoletta-check\b.txt", @"\\isoletta-check\c.txt"]);
            Require(clock.ElapsedMilliseconds < 600 && there.Count == 3, "unreachable share");
        }
        finally { Shelf.Probe = probe; }
    }
}
