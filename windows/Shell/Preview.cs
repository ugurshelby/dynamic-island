using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Isoletta.Kit;
using Path = System.IO.Path;

namespace Isoletta;

internal sealed partial class Sidebar
{
    static DrawingImage Artwork()
    {
        var drawing = new DrawingGroup();
        using (var g = drawing.Open())
        {
            g.DrawRectangle(new LinearGradientBrush(Color.FromRgb(61,67,130),Color.FromRgb(255,177,121),90),null,new Rect(0,0,100,100));
            g.DrawEllipse(Ink("#FFE1B9"),null,new Point(62,52),13,13);
            g.DrawGeometry(Ink("#AB6573"),null,Geometry.Parse("M0,53 L9,50 15,54 30,47 60,64 74,56 100,49 100,100 0,100Z"));
            g.DrawGeometry(Ink("#684862"),null,Geometry.Parse("M0,75 L25,65 41,72 63,63 72,65 92,52 100,50 100,100 0,100Z"));
            g.DrawGeometry(Ink("#312A4C"),null,Geometry.Parse("M0,56 L42,78 57,76 86,88 100,88 100,100 0,100Z"));
            g.DrawGeometry(Ink("#1B1C32"),null,Geometry.Parse("M0,94 L42,88 56,90 86,76 100,70 100,100 0,100Z"));
        }
        return new DrawingImage(drawing);
    }

    // Off-screen design proof. This path never calls hardware or opens a window.
    public void ExportPreview()
    {
        SampleState();
        RenderSheet("Isoletta.png",[(Page.Rail,250,0),(Page.Volume,243,1),(Page.Home,475,2)]);
        RenderSheet("Isoletta-Baglantilar.png",[(Page.WifiList,411,0),(Page.WifiList,411,1),(Page.BluetoothList,411,2)]);
        RenderSheet("Isoletta-Hesap.png",[(Page.Calculator,405,0),(Page.Calculator,405,1),(Page.Calculator,405,2)]);
        RenderSheet("Isoletta-Ders.png",[(Page.Calculator,405,3),(Page.Calculator,405,4),(Page.Calculator,405,5)]);
        RenderSheet("Isoletta-Grafik.png",[(Page.Calculator,405,6),(Page.Calculator,405,7),(Page.Calculator,405,8)]);
        RenderSheet("Isoletta-Araclar.png",[(Page.Focus,405,0),(Page.Mixer,405,1),(Page.BluetoothList,405,2)]);
        RenderSheet("Isoletta-Ilk.png",[(Page.Welcome,405,0),(Page.Welcome,405,1),(Page.Welcome,405,2)]);
        RenderSheet("Isoletta-Limitler.png",[(Page.Usage,405,0),(Page.Usage,405,1)]);
        var demo=new IslandWindow(this);
        demo.Export();
        demo.Close();
    }

    // One transparent image per state for the website: --preview --shots <folder> --lang en
    public void ExportShots(string folder)
    {
        SampleState();
        Directory.CreateDirectory(folder);
        foreach (var (name,state,sample) in new[]{("handle",Page.Handle,0),("home",Page.Home,0),("calc-keys",Page.Calculator,1),
            ("calc-steps",Page.Calculator,3),("calc-graph",Page.Calculator,9),("limits",Page.Usage,0)})
            Save(Path.Combine(folder,name+".png"),RenderPage(state,sample));
        Save(Path.Combine(folder,"wallpaper.png"),Wallpaper(2400,1500,2));
        var demo=new IslandWindow(this);
        demo.ExportShots(folder);
        demo.Close();
    }

    void SampleState()
    {
        device.MicrophoneMuted = false;
        device.Battery = (84,false,false);
        device.Wifi = Tr("Bağlı","Connected");
        device.Bluetooth = Tr("Açık","On");
        device.WifiLink = Link.Connected;
        device.BluetoothLink = Link.On;
        device.PairedRadio = device.Wireless = true;
        device.Sound = 62;
        device.Brightness = 78;
        device.HasMedia = device.Playing = device.CanPlay = device.CanPrevious = device.CanNext = true;
        device.Title = Tr("Gün Batımı","Golden Hour");
        device.Artist = "Ada Deniz";
        device.Art = Artwork();
        SampleUsage();
    }

    BitmapSource RenderPage(Page state,int sample)
    {
        if(state==Page.Calculator)
        {
            study=sample>=5?Study.Graph:sample>=3?Study.Steps:Study.Keys;
            calcMode=sample==0?CalcMode.Science:sample is 1 or 3?CalcMode.Derivative:CalcMode.Integral;
            formula=sample==0?"sqrt(144)+2sin(30)":sample is 1 or 3?"x^3+sin(x)":"sin(x)";
            if(sample>=6)
            {
                formula="x^2-2";calcMode=CalcMode.Science;
                if(sample==9)formula="x^3+sin(x)";
                comparisons.Clear();comparisons.Add(sample==9?"3x^2+cos(x)":"3-x^2");
            }
            degrees=sample==0;
            lower="0";upper="π";
            lastResult=new Calculation(degrees,null).Solve(formula,calcMode,calcMode==CalcMode.Integral?lower:"",calcMode==CalcMode.Integral?upper:"");
            afterEquals=true;
        }
        if(state==Page.Welcome)welcomeStep=sample;
        if(state==Page.Usage)usageTool=sample==1?AiUsage.Antigravity:null;
        ShowPage(state,false);
        if(state==Page.Calculator && sample==7)PointSheet();
        if(state==Page.Calculator && sample==8)CurveSheet();
        if (state==Page.WifiList && sample==1)
            WifiDetail(new(Tr("Stüdyo 5G","Studio 5G"),"WPA3",5,false,false,null,null,null));
        stage.Measure(new Size(W,H));
        stage.Arrange(new Rect(0,0,W,H));
        stage.UpdateLayout();
        var screen = new RenderTargetBitmap((int)W*2,(int)H*2,192,192,PixelFormats.Pbgra32);
        screen.Render(stage);
        return screen;
    }

    static void Save(string path,BitmapSource image)
    {
        using var file = File.Create(path);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        encoder.Save(file);
    }

    void RenderSheet(string path,(Page,int,int)[] pages)
    {
        var visual = new DrawingVisual();
        using (var g = visual.RenderOpen())
        {
            int x = 0;
            foreach (var (state,width,tint) in pages)
            {
                var screen = RenderPage(state,tint);
                g.PushClip(new RectangleGeometry(new Rect(x,0,width,640)));
                g.DrawImage(Wallpaper(width*2,1280,tint),new Rect(x,0,width,640));
                g.DrawImage(screen,new Rect(x,37,W,H));
                g.Pop();
                x += width;
                g.DrawRectangle(Ink("#0A0B0C"),null,new Rect(x,0,4,640));
                x+=4;
            }
        }
        var output = new RenderTargetBitmap(2*(pages.Sum(p=>p.Item2)+4*(pages.Length-1)),1280,192,192,PixelFormats.Pbgra32);
        output.Render(visual);
        Save(path,output);
    }

    static BitmapSource Wallpaper(int width,int height,int tint)
    {
        byte[] pixels = new byte[width*height*4];
        var rand = new Random(64);
        for (int y=0; y<height; y++)
        for (int x=0; x<width; x++)
        {
            double u = x/(double)width, v = y/(double)height;
            double a = u * .6 + .03;
            double curve = .68 + .16*Math.Sin(a*3.9+1.9) - .14*a;
            double fold = v-curve;
            double glow = .37*Math.Exp(-Math.Pow((v-.12+.25*a)/.29,2));
            double ramp = .44 + glow + .14*Math.Cos(4*a+v*6.4) - .12*v;
            double w = .012+.17*Math.Pow(1-a,3);
            ramp += .40*Math.Exp(-Math.Pow(fold/(w+.02),2)) - .31*Math.Exp(-Math.Pow((fold+w)/(w*1.25),2));
            double line = v-.79+.28*Math.Sin(a*2.1);
            ramp += .24*Math.Exp(-Math.Pow(line/.11,2))-.19*Math.Exp(-Math.Pow((line+.085)/.064,2));
            ramp += .22*Math.Exp(-Math.Pow((v-1.08+a*.37)/.21,2));
            ramp = Math.Clamp(ramp,0,1);
            var (red,green,blue) = tint switch {0 => (47,67,90),1 => (82,78,69),_ => (39,62,82)};
            double grain = (rand.NextDouble()-.5)*9;
            int index=(y*width+x)*4;
            byte Channel(int c) => (byte)Math.Clamp(c+(248-c)*ramp+grain,0,255);
            pixels[index]=Channel(blue);
            pixels[index+1]=Channel(green);
            pixels[index+2]=Channel(red);
            pixels[index+3]=255;
        }
        return BitmapSource.Create(width,height,192,192,PixelFormats.Bgra32,null,pixels,width*4);
    }
}
