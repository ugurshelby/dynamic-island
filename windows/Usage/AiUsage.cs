using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Isoletta;

internal enum UsageState { Ready, Missing, Failed }
internal sealed record UsageWindow(bool Weekly,int Left,DateTimeOffset? Reset);
internal sealed record UsageGroup(string Title,string Detail,UsageWindow[] Windows);
internal sealed record UsageReport(string Tool,UsageState State,UsageGroup[] Groups,string[] Details,string Note="")
{
    public UsageGroup? Main=>Groups.FirstOrDefault();
    public int Lowest=>Groups.SelectMany(g=>g.Windows).Select(w=>w.Left).DefaultIfEmpty(100).Min();
    // Only the quota shown on the card may warn. A second model family is detail.
    public int LowestMain=>Main?.Windows.Select(w=>w.Left).DefaultIfEmpty(100).Min()??100;
}

// Reads the limits that the installed command line tools report about themselves.
// Isoletta never opens their credential files and never sends a prompt to a model.
// Claude Code answers /usage itself. A version without that command would send the text to a model,
// so the call names a model that does not exist: Anthropic then refuses it and no quota is spent.
internal static class AiUsage
{
    public const string Claude="Claude",Codex="Codex",Antigravity="Antigravity";
    public static readonly string[] Tools=[Claude,Codex,Antigravity];
    static readonly TimeSpan Patience=TimeSpan.FromSeconds(45);
    static readonly string Home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    internal static readonly string[] ClaudeCall=["-p","/usage","--model","isoletta-reads-limits-only","--fallback-model","isoletta-no-fallback","--output-format","json","--no-session-persistence"];
    // Remembers the exact program that took /usage for a prompt, so a restart does not ask it again.
    static readonly string BlockFile=Path.Combine(Sidebar.Folder,"claude-usage-blocked.txt");
    static string Fingerprint(string path)=>path+"|"+File.GetLastWriteTimeUtc(path).Ticks;
    static bool ClaudeBlocked(string path)
    {
        try{return File.Exists(BlockFile) && File.ReadAllText(BlockFile)==Fingerprint(path);}
        catch(Exception){return false;}
    }
    static UsageReport BlockClaude(string path,UsageReport report)
    {
        if(!claudeBlocked)return report;
        claudeBlocked=false; // the file keeps the answer, and an updated program gets a new chance
        try{Directory.CreateDirectory(Sidebar.Folder);File.WriteAllText(BlockFile,Fingerprint(path));}
        catch(Exception){claudeBlocked=true;}
        return report;
    }
    static bool claudeBlocked;
    internal static bool TakeClaudeBlock(){bool was=claudeBlocked;claudeBlocked=false;return was;}

    public static string? Locate(string tool)
    {
        try
        {
            return tool switch
            {
                Claude=>OnPath("claude.exe")??OnPath("claude.cmd",Unwrap)??Existing(Path.Combine(Home,".local","bin","claude.exe")),
                Codex=>StoreCodex()??OnPath("codex.exe")??OnPath("codex.cmd"),
                _=>OnPath("agy.exe")??Existing(Path.Combine(Home,".gemini","bin","agy.exe")),
            };
        }
        catch(Exception){ return null; }
    }

    static string? Existing(string path)=>File.Exists(path)?path:null;

    static string? OnPath(string file,Func<string,string>? map=null)
    {
        // Relative entries could resolve inside whatever folder Isoletta was started from.
        foreach(var entry in (Environment.GetEnvironmentVariable("PATH")??"").Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
        {
            var folder=entry.Trim('"');
            if(!Path.IsPathFullyQualified(folder))continue;
            var path=Path.Combine(folder,file);
            if(File.Exists(path))return map==null?path:map(path);
        }
        return null;
    }

    // npm installs a batch shim beside the real program. Prefer the program itself.
    static string Unwrap(string shim)
    {
        var real=Path.Combine(Path.GetDirectoryName(shim)!,"node_modules","@anthropic-ai","claude-code","bin","claude.exe");
        return File.Exists(real)?real:shim;
    }

    static string? StoreCodex()
    {
        // The Store path carries a version number, so ask Windows where the package lives now.
        try
        {
            foreach(var package in new global::Windows.Management.Deployment.PackageManager().FindPackagesForUser(""))
            {
                if(package.Id.Name!="OpenAI.Codex")continue;
                var path=Path.Combine(package.InstalledPath,"app","resources","codex.exe");
                if(File.Exists(path))return path;
            }
        }
        catch(Exception){ }
        return null;
    }

    public static async Task<UsageReport> Read(string tool,CancellationToken cancel=default)
    {
        var path=await Task.Run(()=>Locate(tool),cancel);
        if(path==null)return new(tool,UsageState.Missing,[],[]);
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(Patience);
        try
        {
            return tool switch
            {
                Claude when claudeBlocked || ClaudeBlocked(path)=>Failed(tool,Tr("Bu Claude Code sürümü desteklenmiyor","This Claude Code version is not supported")),
                Claude=>BlockClaude(path,ParseClaude(await Capture(path,ClaudeCall,limit.Token),DateTimeOffset.Now)),
                Codex=>ParseCodex(await AskCodex(path,limit.Token)),
                _=>ParseAntigravity(await Capture(path,["usage","--json"],limit.Token)),
            };
        }
        catch(OperationCanceledException) when(!cancel.IsCancellationRequested)
        { return Failed(tool,Tr("Yanıt gelmedi","No response")); }
        catch(Exception e) when(e is not OperationCanceledException)
        { return Failed(tool,Tr("Okunamadı. Oturumun açık mı?","Could not read. Are you signed in?")); }
    }

    static UsageReport Failed(string tool,string note)=>new(tool,UsageState.Failed,[],[],note);

    static Process Start(string path,string[] args)
    {
        // A neutral folder keeps the tools from loading project instructions or hooks.
        var folder=Path.Combine(Path.GetTempPath(),"Isoletta");
        Directory.CreateDirectory(folder);
        var info=new ProcessStartInfo(path){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=folder,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=System.Text.Encoding.UTF8,StandardErrorEncoding=System.Text.Encoding.UTF8};
        foreach(var arg in args)info.ArgumentList.Add(arg);
        var process=Process.Start(info)??throw new IOException("Process did not start");
        // An unread error pipe eventually fills and blocks the tool.
        process.ErrorDataReceived+=(_,_)=>{};
        process.BeginErrorReadLine();
        return process;
    }

    static void Stop(Process process)
    {
        try { if(!process.HasExited)process.Kill(true); }
        catch(Exception){ }
    }

    static async Task<string> Capture(string path,string[] args,CancellationToken cancel)
    {
        using var process=Start(path,args);
        try
        {
            process.StandardInput.Close();
            var text=await process.StandardOutput.ReadToEndAsync(cancel);
            await process.WaitForExitAsync(cancel);
            return text;
        }
        finally { Stop(process); }
    }

    static async Task<string> AskCodex(string path,CancellationToken cancel)
    {
        using var process=Start(path,["app-server"]);
        try
        {
            var input=process.StandardInput;
            async Task Send(string line)
            {
                await input.WriteAsync((line+"\n").AsMemory(),cancel);
                await input.FlushAsync(cancel);
            }
            async Task<string> Answer(int id)
            {
                while(await process.StandardOutput.ReadLineAsync(cancel) is { } line)
                {
                    if(!line.StartsWith('{'))continue;
                    using var message=JsonDocument.Parse(line);
                    var root=message.RootElement;
                    if(!root.TryGetProperty("id",out var got) || got.ValueKind!=JsonValueKind.Number || got.GetInt32()!=id)continue;
                    return root.TryGetProperty("result",out var result)?result.GetRawText():throw new IOException("Request refused");
                }
                throw new IOException("Server closed");
            }
            await Send("""{"id":1,"method":"initialize","params":{"clientInfo":{"name":"isoletta","version":"1"}}}""");
            await Answer(1);
            await Send("""{"method":"initialized"}""");
            await Send("""{"id":2,"method":"account/rateLimits/read","params":{}}""");
            return await Answer(2);
        }
        finally { Stop(process); }
    }

    static int Percent(double value)=>(int)Math.Clamp(Math.Round(value),0,100);

    internal static UsageReport ParseCodex(string json)
    {
        using var document=JsonDocument.Parse(json);
        var root=document.RootElement;
        var limits=root.TryGetProperty("rateLimits",out var nested)?nested:root;
        var windows=new List<UsageWindow>();
        foreach(var key in new[]{"primary","secondary"})
        {
            if(!limits.TryGetProperty(key,out var item) || item.ValueKind!=JsonValueKind.Object ||
                !item.TryGetProperty("usedPercent",out var used) || !used.TryGetDouble(out var spent))continue;
            bool weekly=item.TryGetProperty("windowDurationMins",out var span) && span.ValueKind==JsonValueKind.Number?
                span.GetDouble()>=1440:key=="secondary";
            DateTimeOffset? reset=item.TryGetProperty("resetsAt",out var at) && at.ValueKind==JsonValueKind.Number?
                DateTimeOffset.FromUnixTimeSeconds((long)at.GetDouble()):null;
            windows.Add(new(weekly,Percent(100-spent),reset));
        }
        if(windows.Count==0)throw new FormatException("No limits");
        var details=new List<string>();
        if(limits.TryGetProperty("planType",out var plan) && plan.ValueKind==JsonValueKind.String)
            details.Add(Tr("Plan: ","Plan: ")+plan.GetString());
        return new(Codex,UsageState.Ready,[new("Codex","",[..windows])],[..details]);
    }

    internal static UsageReport ParseAntigravity(string json)
    {
        using var document=JsonDocument.Parse(json);
        var data=document.RootElement.GetProperty("command").GetProperty("data");
        var groups=new List<UsageGroup>();
        foreach(var group in data.GetProperty("groups").EnumerateArray())
        {
            var windows=new List<UsageWindow>();
            foreach(var bucket in group.GetProperty("buckets").EnumerateArray())
            {
                if(!bucket.TryGetProperty("remaining_fraction",out var left) || !left.TryGetDouble(out var fraction))continue;
                bool weekly=bucket.TryGetProperty("window",out var window) && window.GetString()=="weekly";
                DateTimeOffset? reset=bucket.TryGetProperty("reset_time",out var at) && at.ValueKind==JsonValueKind.String &&
                    DateTimeOffset.TryParse(at.GetString(),CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var date)?date:null;
                windows.Add(new(weekly,Percent(fraction*100),reset));
            }
            if(windows.Count==0)continue;
            var about=group.TryGetProperty("description",out var text)?text.GetString()??"":"";
            int colon=about.IndexOf(':');
            groups.Add(new(group.GetProperty("name").GetString()??"",colon>=0?about[(colon+1)..].Trim():about,
                [..windows.OrderBy(w=>w.Weekly)]));
        }
        if(groups.Count==0)throw new FormatException("No limits");
        return new(Antigravity,UsageState.Ready,[..groups],[]);
    }

    internal static UsageReport ParseClaude(string json,DateTimeOffset now)
    {
        using var document=JsonDocument.Parse(json);
        var root=document.RootElement;
        // A turn means that this version took /usage for a prompt. Never ask it twice.
        if(root.TryGetProperty("num_turns",out var turns) && turns.ValueKind==JsonValueKind.Number && turns.GetInt32()>0)
        {
            claudeBlocked=true;
            return Failed(Claude,Tr("Bu Claude Code sürümü desteklenmiyor","This Claude Code version is not supported"));
        }
        var windows=new List<UsageWindow>();
        var details=new List<string>();
        var extra=new List<UsageGroup>();
        bool breakdown=false;
        foreach(var raw in (root.GetProperty("result").GetString()??"").Split('\n'))
        {
            var line=raw.TrimEnd();
            var match=Regex.Match(line,@"^Current (session|week)(?: \(([^)]*)\))?: (\d+(?:\.\d+)?)% used(?: · resets (.+))?$",RegexOptions.CultureInvariant);
            if(match.Success)
            {
                bool weekly=match.Groups[1].Value=="week";
                var item=new UsageWindow(weekly,Percent(100-double.Parse(match.Groups[3].Value,CultureInfo.InvariantCulture)),
                    ClaudeReset(match.Groups[4].Value,now));
                if(weekly && match.Groups[2].Value is not ("" or "all models"))extra.Add(new(match.Groups[2].Value,"",[item]));
                else windows.Add(item);
            }
            else if(line.StartsWith("Last ",StringComparison.Ordinal))breakdown=true;
            if(breakdown && line.Length>0)details.Add(line.Trim());
        }
        if(windows.Count==0)throw new FormatException("No limits");
        return new(Claude,UsageState.Ready,[new("Claude","",[..windows]),..extra],[..details]);
    }

    // "Dec 24, 3:30pm (Europe/Istanbul)" has no year and may omit the minutes or the date.
    internal static DateTimeOffset? ClaudeReset(string text,DateTimeOffset now)
    {
        var match=Regex.Match(text,@"^(?:([A-Z][a-z]{2}) (\d{1,2})(?:,| at) )?(\d{1,2})(?::(\d{2}))?(am|pm)(?: \(([^)]+)\))?$",RegexOptions.CultureInvariant);
        if(!match.Success)return null;
        var zone=TimeZoneInfo.Local;
        if(match.Groups[6].Success && !TimeZoneInfo.TryFindSystemTimeZoneById(match.Groups[6].Value,out zone!))return null;
        var local=TimeZoneInfo.ConvertTime(now,zone);
        int hour=int.Parse(match.Groups[3].Value)%12+(match.Groups[5].Value=="pm"?12:0);
        int minute=match.Groups[4].Success?int.Parse(match.Groups[4].Value):0;
        if(minute>59)return null;
        DateTime day=local.Date;
        if(match.Groups[1].Success)
        {
            int month=Array.IndexOf(CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedMonthNames,match.Groups[1].Value)+1;
            int number=int.Parse(match.Groups[2].Value);
            if(month<1 || number<1 || number>DateTime.DaysInMonth(local.Year,month))return null;
            day=new(local.Year,month,number);
            // Late December can point at January.
            if(day<local.Date.AddDays(-30))day=day.AddYears(1);
        }
        else if(local.Hour*60+local.Minute>hour*60+minute)day=day.AddDays(1);
        var time=day.AddHours(hour).AddMinutes(minute);
        return zone.IsInvalidTime(time)?null:new DateTimeOffset(time,zone.GetUtcOffset(time));
    }
}
