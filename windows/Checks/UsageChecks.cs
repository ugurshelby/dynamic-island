namespace Isoletta;

internal static class UsageChecks
{
    static void Require(bool ok,string name){if(!ok)throw new InvalidOperationException("Usage · "+name);}

    public static void Run(List<string> log)
    {
        var ist=TimeSpan.FromHours(3);
        var now=new DateTimeOffset(2026,12,24,14,0,0,ist);
        DateTimeOffset? Reset(string text)=>AiUsage.ClaudeReset(text,now);
        Require(Reset("Dec 24, 3:30pm (Europe/Istanbul)")==new DateTimeOffset(2026,12,24,15,30,0,ist),"dated reset");
        Require(Reset("Dec 25, 6pm (Europe/Istanbul)")==new DateTimeOffset(2026,12,25,18,0,0,ist),"no minutes");
        Require(Reset("Jan 2, 12am (Europe/Istanbul)")==new DateTimeOffset(2027,1,2,0,0,0,ist),"new year");
        Require(Reset("1pm (Europe/Istanbul)")==new DateTimeOffset(2026,12,25,13,0,0,ist),"time only");
        Require(Reset("soon")==null && Reset("Feb 31, 6pm (Europe/Istanbul)")==null && Reset("6pm (No/Where)")==null,"unknown text");

        var claude=AiUsage.ParseClaude("""{"num_turns":0,"result":"You are using your subscription\n\nCurrent session: 22% used · resets Dec 24, 3:30pm (Europe/Istanbul)\nCurrent week (all models): 30% used · resets Dec 25, 6pm (Europe/Istanbul)\n\nLast 24h · 119 requests · 6 sessions\n  Top skills: /demo 54%"}""",now);
        Require(claude.State==UsageState.Ready && claude.Main!.Windows is [{Weekly:false,Left:78},{Weekly:true,Left:70}],"Claude limits");
        Require(claude.Details.Length==2,"Claude details");
        Require(Throws(()=>AiUsage.ParseClaude("""{"num_turns":0,"result":"Please log in"}""",now)),"signed out");

        // The impossible model is what keeps an unknown version from spending quota.
        int model=Array.IndexOf(AiUsage.ClaudeCall,"--model");
        int spare=Array.IndexOf(AiUsage.ClaudeCall,"--fallback-model");
        Require(model>0 && AiUsage.ClaudeCall[model+1]=="isoletta-reads-limits-only" && spare>0 && AiUsage.ClaudeCall[spare+1]=="isoletta-no-fallback","Claude call cannot reach a model");
        var refused=AiUsage.ParseClaude("""{"num_turns":1,"is_error":true,"result":"There's an issue with the selected model"}""",now);
        Require(refused.State==UsageState.Failed && AiUsage.TakeClaudeBlock(),"unsupported Claude version");

        var codex=AiUsage.ParseCodex("""{"rateLimits":{"primary":{"usedPercent":100,"windowDurationMins":300,"resetsAt":1798116720},"secondary":{"usedPercent":77,"windowDurationMins":10080,"resetsAt":1798435800}}}""");
        Require(codex.Main!.Windows is [{Weekly:false,Left:0,Reset:not null},{Weekly:true,Left:23}],"Codex limits");
        Require(AiUsage.ParseCodex("""{"rateLimits":{"primary":null,"secondary":{"usedPercent":5}}}""").Main!.Windows is [{Weekly:true,Left:95,Reset:null}],"Codex partial");
        Require(Throws(()=>AiUsage.ParseCodex("{}")),"Codex empty");

        var agy=AiUsage.ParseAntigravity("""{"command":{"data":{"groups":[{"name":"Gemini Models","description":"Models within this group: A, B","buckets":[{"window":"weekly","remaining_fraction":0.6486,"reset_time":"2026-12-29T07:06:09Z"},{"window":"5h","remaining_fraction":0.6906,"reset_time":"2026-12-24T13:29:34Z"}]},{"name":"Claude and GPT models","buckets":[{"window":"5h","remaining_fraction":1}]}]}}}""");
        Require(agy.Groups.Length==2 && agy.Main!.Detail=="A, B" && agy.Main.Windows is [{Weekly:false,Left:69},{Weekly:true,Left:65}] &&
            agy.Groups[1].Windows[0].Reset==null,"Antigravity limits");
        log.Add("AI limits parsed for "+string.Join(", ",AiUsage.Tools));
    }

    static bool Throws(Action action)
    {
        try { action(); return false; }
        catch(Exception) { return true; }
    }
}
