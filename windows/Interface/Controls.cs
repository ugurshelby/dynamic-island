using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Isoletta;

internal static class Kit
{
    public const string White = "#FAFAFC", Muted = "#A4A4AD", Tile = "#202024", Green = "#58E89A",
        Blue = "#48ACFF", Purple = "#AE8BFF", Gold = "#FFC561";
    static readonly Dictionary<string,SolidColorBrush> palette=[];
    static readonly Dictionary<string,Geometry> glyphs=[];
    public static SolidColorBrush Ink(string color)
    {
        if(palette.TryGetValue(color,out var cached))return cached;
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
        brush.Freeze();
        return palette[color]=brush;
    }

    public static T At<T>(this Canvas canvas, T element, double x, double y) where T : UIElement
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        canvas.Children.Add(element);
        return element;
    }

    public static TextBlock Label(string text, double size = 14, string color = White, bool bold = false) =>
        new() { Text = text, FontSize = size, Foreground = Ink(color),
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };

    internal static Geometry Glyph(string code)
    {
        if(glyphs.TryGetValue(code,out var cached))return cached;
        string data=FluentIcons.PathData(code);
        if(data.Length==0)return Geometry.Empty;
        var geometry=Geometry.Parse(data);
        geometry.Freeze();
        return glyphs[code]=geometry;
    }

    public static Path Icon(string code, double size = 20, string color = White)
    {
        // Stretch uniformly around the actual ink bounds, not the font's baseline.
        return new Path { Width = size, Height = size, Stretch = Stretch.Uniform,
            Data = Glyph(code), Fill = Ink(color),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false };
    }

    public static ContextMenu Menu(params (string title, Action? run)[] commands)
    {
        var menu = new ContextMenu();
        foreach (var (text,run) in commands)
        {
            var item = new MenuItem { Header = text, IsEnabled = run != null };
            if (run != null) item.Click += (_,_) => run();
            menu.Items.Add(item);
        }
        return menu;
    }

    public static Button ActionButton(string name, UIElement content, double width, double height,
        Action action, string background = "Transparent")
    {
        var b = new FeedbackButton { Content = content, Width = width, Height = height, Background = Ink(background) };
        if(width!=height && Application.Current.TryFindResource("CalcKey") is Style key)b.Style=key;
        else b.SetResourceReference(FrameworkElement.StyleProperty,typeof(Button));
        b.Click += (_,_) => action();
        Describe(b, name);
        return b;
    }

    public static void Describe(FrameworkElement b, string name)
    {
        if (Equals(b.ToolTip,name)) return;
        b.ToolTip = name;
        ToolTipService.SetPlacement(b,System.Windows.Controls.Primitives.PlacementMode.Bottom);
        ToolTipService.SetVerticalOffset(b,5);
        AutomationProperties.SetName(b, name);
    }

    public static Button Round(string name, string glyph, Action action, double size = 46,
        string background = Tile, string color = White, double fontSize = 20)
        => ActionButton(name, Icon(glyph, fontSize, color), size, size, action, background);

    public static Border Pill(double w, double h, string color, double radius = 22)
        => new() { Width = w, Height = h, Background = Ink(color), CornerRadius = new CornerRadius(radius) };

    public static Canvas Surface(double w, double h) => new() { Width = w, Height = h };
}

// WHEEL_DELTA is 120. Preserve fractional movement on precision devices.
// Credit allows isolated detents and bounds repeated accelerated packets.
internal sealed class WheelSteps
{
    long last = -1;
    int direction, remainder;
    double credit;
    bool precision;
    public int Read(int delta, long now, bool fine = false)
    {
        if (delta == 0) return 0;
        int sign = Math.Sign(delta);
        long elapsed = now - last;
        if (last < 0 || elapsed > 190 || sign != direction || fine != precision)
        {
            credit = 3;
            remainder = 0;
        }
        else credit = Math.Min(3,credit + Math.Max(0,elapsed) / 54d);
        direction = sign;
        last = now;
        precision = fine;
        remainder += Math.Min(Math.Abs(delta),360);
        int ticks = Math.Min(remainder/120,(int)credit);
        remainder %= 120;
        credit -= ticks;
        return sign * ticks * (fine ? 1 : 4);
    }
}

internal sealed class Meter : Grid
{
    readonly Slider slider;
    readonly TextBlock[] values = new TextBlock[2];
    readonly Path[] icons = new Path[2];
    readonly WheelSteps wheel = new();
    readonly TranslateTransform fillOffset=new();
    readonly Button command;
    readonly Action<int> update;
    readonly bool sound;
    bool syncing, dragging;
    int current = -2;
    bool muted;

    public Meter(bool sound, double width, double height, Action<int> update, Action click)
    {
        this.sound = sound;
        this.update = update;
        Width = width;
        Height = height;
        Clip = new RectangleGeometry(new Rect(0,0,width,height), 28,28);
        for (int i = 0; i < 2; i++)
        {
            var layer = new Grid { Background = Kit.Ink(i == 0 ? "#343438" : "#F7F7F9") };
            if (i == 1)layer.Clip=new RectangleGeometry(new Rect(0,0,width,height)){Transform=fillOffset};
            Children.Add(layer);
            string color = i == 0 ? Kit.White : "#27272B";
            values[i] = Kit.Label("—", 13, color, true);
            values[i].HorizontalAlignment = HorizontalAlignment.Center;
            values[i].VerticalAlignment = VerticalAlignment.Top;
            values[i].Margin = new Thickness(0,17,0,0);
            layer.Children.Add(values[i]);
            icons[i] = Kit.Icon(sound ? "\uE767" : "\uE706", 23, color);
            icons[i].VerticalAlignment = VerticalAlignment.Bottom;
            icons[i].Margin = new Thickness(0,0,0,19);
            layer.Children.Add(icons[i]);
        }

        slider = new Slider { Style = (Style)FindResource("Level"), Cursor = Cursors.SizeNS };
        AutomationProperties.SetName(slider, sound ? Tr("Ses düzeyi","Volume") : Tr("Ekran parlaklığı","Screen brightness"));
        Children.Add(slider);
        slider.ValueChanged += (_,_) => {
            if (!syncing) Change((int)Math.Round(slider.Value));
        };
        command = Kit.Round(sound ? Tr("Sesi kapat","Mute") : Tr("Parlaklık düzeyleri","Brightness levels"), "", click, 46, "Transparent");
        command.VerticalAlignment = VerticalAlignment.Bottom;
        command.Margin = new Thickness(0,0,0,8);
        Children.Add(command);

        PreviewMouseLeftButtonDown += (_,e) => {
            if (!slider.IsEnabled || command.IsMouseOver) return;
            slider.Focus();
            dragging = CaptureMouse();
            Move(e);
            e.Handled = true;
        };
        MouseMove += (_,e) => { if (dragging) Move(e); };
        MouseLeftButtonUp += (_,_) => { if (dragging) ReleaseMouseCapture(); };
        LostMouseCapture += (_,_) => dragging = false;
        PreviewMouseWheel += (_,e) => {
            e.Handled = true;
            if (!slider.IsEnabled) return;
            int step = wheel.Read(e.Delta,Environment.TickCount64,Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            if (step != 0) Change(current + step);
        };
        slider.PreviewKeyDown+=(_,e)=>{
            if(e.Key is not (Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End))return;
            int amount=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?1:4;
            Change(e.Key switch{ Key.Home=>0,Key.End=>100,Key.Up=>current+amount,Key.Down=>current-amount,
                Key.PageUp=>current+10,_=>current-10});
            e.Handled=true;
        };
        ToolTipService.SetInitialShowDelay(slider,720);
        slider.ToolTip = Tr("Kaydır · 4 puan   /   Shift · 1 puan","Scroll · 4 steps   /   Shift · 1 step");
    }

    void Move(MouseEventArgs e) => Change((int)Math.Round(100 * (1 - e.GetPosition(this).Y / Height)));

    void Change(int n)
    {
        n = Math.Clamp(n, 0, 100);
        if (n == current && !muted) {if(dragging)Fx.To(fillOffset,TranslateTransform.YProperty,Height*(1-n/100d),0);return;}
        Display(n, false);
        update(n);
    }

    public void Display(int n, bool silent = false)
    {
        if (n == current && silent == muted) return;
        bool smooth=IsLoaded && current>=0 && n>=0 && !dragging && Fx.Pointer;
        current = n;
        muted = silent;
        syncing = true;
        slider.IsEnabled = n >= 0;
        command.Width = n < 0 ? Width : 46;
        command.Height = n < 0 ? Height : 46;
        command.Margin = new Thickness(0,0,0,n < 0 ? 0 : 8);
        slider.Value = Math.Max(0,n);
        syncing = false;
        double high = muted || n < 0 ? 0 : Height * n / 100;
        Fx.To(fillOffset,TranslateTransform.YProperty,Height-high,smooth?100:0);
        for (int i = 0; i < 2; i++)
        {
            values[i].Text = n < 0 ? "—" : silent ? Tr("Sessiz","Muted") : Percent(n);
            icons[i].Data=Kit.Glyph(!sound ? "\uE706" : silent || n == 0 ? "\uE74F" : "\uE767");
        }
        string title = n < 0 ? Tr("Yeniden dene","Retry") : !sound ? Tr("Parlaklık düzeyleri","Brightness levels") : silent ? Tr("Sesi aç","Unmute") : Tr("Sesi kapat","Mute");
        Kit.Describe(command, title);
        if (n < 0) Kit.Describe(command,sound ? Tr("Ses çıkışını yeniden ara","Detect audio output again") : Tr("Ekranı yeniden algıla","Detect display again"));
    }
}
