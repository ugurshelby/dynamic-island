global using static Isoletta.Locale;
using System.Globalization;

namespace Isoletta;

// Turkish and English live side by side at the call site, so a string cannot
// be added in one language only.
internal static class Locale
{
    public static readonly string[] Choices=["auto","tr","en"];
    static string choice="auto";
    public static string Choice
    {
        get=>choice;
        set=>choice=Choices.Contains(value)?value:"auto";
    }
    static readonly bool systemTurkish=CultureInfo.InstalledUICulture.TwoLetterISOLanguageName=="tr" ||
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="tr";
    public static bool Turkish=>choice=="tr" || choice=="auto" && systemTurkish;
    public static CultureInfo Culture=>CultureInfo.GetCultureInfo(Turkish?"tr-TR":"en-US");
    public static string Tr(string tr,string en)=>Turkish?tr:en;
    // Turkish writes the sign first: %62. English writes it last: 62%.
    public static string Percent(int n)=>Turkish?$"%{n}":$"{n}%";
}
