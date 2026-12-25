using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using static Isoletta.Kit;

namespace Isoletta;

// Three short steps on the first start. Leaving the page in any way writes the settings file, so they appear once.
internal sealed partial class Sidebar
{
    const int WelcomeSteps = 3;
    int welcomeStep;
    bool firstStart;

    void WelcomePage()
    {
        var (title, text) = welcomeStep switch
        {
            0 => (Tr("Panel kenarda bekler","The panel waits at the edge"),
                (right ? Tr("İmleci ekranın sağ kenarına götür, panel açılsın.","Move the pointer to the right edge to open the panel.")
                    : Tr("İmleci ekranın sol kenarına götür, panel açılsın.","Move the pointer to the left edge to open the panel.")) +
                Tr(" Çekince kapanır. Klavyeden Ctrl+Alt+K."," It closes when you leave. From the keyboard, press Ctrl+Alt+K.")),
            1 => (Tr("Ada yukarıda durur","The Island stays at the top"),
                Tr("Üzerine gelince açılır. Tekerlek sesi, Shift ile tekerlek parlaklığı değiştirir. Dosyaları üstüne bırakıp sonra başka yere sürükleyebilirsin.",
                    "Hover to open it. Scroll for volume, Shift-scroll for brightness. Drop files on it and drag them out later.")),
            _ => (Tr("Bilgilerin sende kalır","Your data stays with you"),
                Tr("Hesap yok, kullanım takibi yok. Notun ve ayarların yalnızca bu bilgisayarda durur.",
                    "No account and no usage tracking. Your note and settings stay on this PC."))
        };
        panel.At(Label(Tr($"Hoş geldin · {welcomeStep + 1}/{WelcomeSteps}",$"Welcome · {welcomeStep + 1}/{WelcomeSteps}"), 13, Muted, true), 26, 84);
        string skip = Tr("Atla","Skip");
        panel.At(ActionButton(skip, Label(skip, 13, Muted, true), 64, 32, () => ShowPage(Page.Home)), 274, 76);

        var screen = panel.At(Pill(312, 150, "#17181D", 16), 24, 122);
        var scene = Surface(312, 150);
        screen.Child = scene;
        scene.At(Pill(312 - 40, 1, "#2B2C33", 0), 20, 132);
        if (welcomeStep == 0)
        {
            scene.At(Pill(58, 104, "#050506", 14), right ? 246 : 8, 16);
            for (int i = 0; i < 4; i++) scene.At(Pill(30, 9, i == 0 ? "#1684F9" : "#34343A", 4), right ? 260 : 22, 32 + 20 * i);
        }
        else if (welcomeStep == 1)
        {
            scene.At(Pill(132, 30, "#050506", 15), 90, 12);
            scene.At(Icon(Speaker, 14, Mint), 102, 20);
            scene.At(Pill(78, 5, "#34343A", 2.5), 126, 25);
            scene.At(Pill(46, 5, Mint, 2.5), 126, 25);
        }
        else scene.At(Icon("done", 58, Mint), 127, 40);

        var heading = panel.At(Label(title, 21, White, true), 26, 290);
        heading.Width = 308;
        var body = panel.At(Label(text, 14, "#C9C9D0"), 26, 324);
        body.Width = 308;
        body.TextWrapping = TextWrapping.Wrap;
        body.LineHeight = 20;
        if (welcomeStep == WelcomeSteps - 1)
        {
            bool on = !preview && Startup.IsAutoStartEnabled();
            panel.At(MakeOptionButton("welcome-startup", Tr("Windows ile başlat","Start with Windows"), on, () => {
                string? error = preview || profile != null ? null : Startup.SetAutoStart(!on);
                return Task.FromResult(error);
            }, 312), 24, 376);
        }
        for (int i = 0; i < WelcomeSteps; i++) panel.At(Pill(i == welcomeStep ? 18 : 6, 6, i == welcomeStep ? White : "#46464D", 3), i <= welcomeStep ? 26 + 12 * i : 38 + 12 * i, 452);
        string next = welcomeStep == WelcomeSteps - 1 ? Tr("Başla","Start") : Tr("İleri","Next");
        var forward = panel.At(ActionButton(next, Label(next, 15, "#101117", true), 132, 44, () => {
            if (++welcomeStep >= WelcomeSteps) { ShowPage(Page.Home); return; }
            bool keyboard = InputManager.Current.MostRecentInputDevice is KeyboardDevice;
            ShowPage(Page.Welcome, false);
            if (keyboard) FocusByUid("welcome-next");
        }, White), 204, 434);
        forward.Uid = "welcome-next";
    }
}
