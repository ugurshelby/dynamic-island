using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using static Isoletta.Kit;

namespace Isoletta;

internal sealed class FunctionPlot : FrameworkElement
{
    internal static readonly string[] Palette=["#81D9FF","#FF9DB6","#72E8B3","#C9ACFF"];
    readonly IReadOnlyList<PlotData> curves;
    PlotData data=>curves[0];
    readonly Brush[] colors=Palette.Select(Ink).ToArray();
    PlotAnalysis analysis=null!;
    public IReadOnlyList<PlotPoint> Points=>analysis.Points;
    public bool Limited=>analysis.Limited;
    PlotPoint? pinned,hovered;
    bool dragged;
    DrawingGroup? backdrop;
    readonly Pen border=new(Ink("#0D1218"),1.45);
    public void MatchView(FunctionPlot previous)
    {
        (cx,cy,units)=(previous.cx,previous.cy,previous.units);
        Refresh();
    }
    public void SelectPoint(PlotPoint p)
    {
        if(Y(p.Y)<10 || Y(p.Y)>Height-10){cy=p.Y;backdrop=null;}
        pinned=p;hovered=null;pointer=null;Readout();InvalidateVisual();
    }
    void Refresh()
    {
        pinned=hovered=null;
        backdrop=null;
        analysis=new(curves,AtX(0),AtX(Width),findPoints:origin==null);
        Readout();InvalidateVisual();
    }
    PlotPoint? Closest(Point p)=>Points.Where(q=>Math.Abs(X(q.X)-p.X)<=9 && Math.Abs(Y(q.Y)-p.Y)<=9)
        .OrderBy(q=>Math.Pow(X(q.X)-p.X,2)+Math.Pow(Y(q.Y)-p.Y,2)).FirstOrDefault();
    readonly Action<string> status;
    readonly WheelSteps wheel=new();
    double cx,cy,units;
    Point? origin,pointer;
    readonly Brush aux=Ink("#FFB961"),muted=Ink("#A2A8B5");
    readonly Pen grid=new(Ink("#272C33"),.8),axes=new(Ink("#697281"),1);
    public FunctionPlot(IReadOnlyList<PlotData> curves,Action<string> status)
    {
        this.curves=curves;this.status=status;
        Width=312;Height=239;Clip=new RectangleGeometry(new Rect(0,0,Width,Height),11,11);
        Cursor=Cursors.Cross;Reset();
        MouseLeftButtonDown+=(_,e)=>{
            e.Handled=true;
            if(e.ClickCount==2){pointer=null;Reset();return;}
            if(CaptureMouse()){dragged=false;origin=e.GetPosition(this);}
        };
        MouseLeftButtonUp+=(_,e)=>{
            if(origin==null)return;
            if(!dragged){pinned=Closest(e.GetPosition(this));Readout();InvalidateVisual();}
            ReleaseMouseCapture();
        };
        LostMouseCapture+=(_,_)=>{
            origin=null;Cursor=Cursors.Cross;
            if(dragged){dragged=false;Refresh();}
        };
        MouseLeave+=(_,_)=>{pointer=null;hovered=null;Readout();InvalidateVisual();};
        MouseMove+=(_,e)=>{
            var p=e.GetPosition(this);
            if(origin is Point last)
            {
                if(!dragged && (p-last).Length<3)return;
                dragged=true;Cursor=Cursors.SizeAll;
                cx=Math.Clamp(cx+(last.X-p.X)*units,-1e8,1e8);
                cy=Math.Clamp(cy+(p.Y-last.Y)*units,-1e8,1e8);
                origin=p;pointer=p;Refresh();return;
            }
            hovered=Closest(p);pointer=p;Readout();InvalidateVisual();
        };
        PreviewMouseWheel+=(_,e)=>{
            e.Handled=true;
            int amount=wheel.Read(e.Delta,Environment.TickCount64);
            if(amount!=0)Zoom(Math.Pow(.945,amount),e.GetPosition(this));
        };
    }
    double X(double x)=>Width/2+(x-cx)/units;
    double Y(double y)=>Height/2-(y-cy)/units;
    double AtX(double px)=>cx+(px-Width/2)*units;
    static string Short(double n)
    {
        var s=n.ToString("G5",CultureInfo.InvariantCulture);
        return Locale.Turkish?s.Replace('.',','):s;
    }
    int Nearest(Point p)
    {
        double best=double.PositiveInfinity;int index=0;
        for(int i=0;i<curves.Count;i++)
        {
            double distance=Math.Abs(Y(curves[i].At(AtX(p.X)))-p.Y);
            if(distance<best){index=i;best=distance;}
        }
        return index;
    }
    void Readout()
    {
        if((hovered??pinned) is PlotPoint q)
        {
            var same=Points.Where(p=>Math.Abs(X(p.X)-X(q.X))<.01 && Math.Abs(Y(p.Y)-Y(q.Y))<.01);
            string caption=string.Join(" · ",same.Select(p=>p.Caption).Distinct());
            status((caption.Length>18?q.Caption:caption)+"  "+q.Functions+"  "+q.Coordinates);
        }
        else if(pointer is Point p)
        {
            var i=Nearest(p);
            double x=AtX(p.X),y=curves[i].At(x);
            status("x = "+Short(x)+"     "+PlotPoint.Names[i]+"(x) = "+(double.IsFinite(y)?Short(y):Tr("tanımsız","undefined")));
        }
        else status(data.Upper!=null && data.Lower!=null?Tr("Taralı bölge  ·  İntegral aralığı","Shaded area  ·  Integral range"):
            data.Slope!=null?Tr("Turuncu doğru  ·  Teğet","Orange line  ·  Tangent"):
            Points.Count>0?Tr("Koordinat için bir nokta seç","Pick a point for coordinates"):
            Tr("Sürükle veya tekerlekle yakınlaştır","Drag to pan or scroll to zoom"));
    }
    public void Reset()
    {
        cx=cy=0;units=1d/29;
        if(data.Lower is double a && Math.Abs(a)<1e8)
        {
            if(data.Upper is double b && Math.Abs(b)<1e8 && a!=b)
            {cx=(a+b)/2;units=Math.Clamp(Math.Abs(a-b)/165,.000001,1e6);}
            else if(data.Slope!=null){cx=a;double y=data.At(a);if(double.IsFinite(y) && Math.Abs(y)<1e8)cy=y;}
        }
        Refresh();
    }
    public void Pan(double right,double up)
    {
        cx=Math.Clamp(cx+right*units,-1e8,1e8);
        cy=Math.Clamp(cy+up*units,-1e8,1e8);
        Refresh();
    }
    public void Zoom(double factor,Point? anchor=null)
    {
        Point p=anchor??new Point(Width/2,Height/2);
        double next=Math.Clamp(units*factor,.000001,1e6);
        cx+=(p.X-Width/2)*(units-next);
        cy-=(p.Y-Height/2)*(units-next);
        units=next;Refresh();
    }
    void DrawBackdrop(DrawingContext g)
    {
        g.DrawRectangle(Ink("#12151A"),null,new Rect(0,0,Width,Height));
        double target=units*48,baseStep=Math.Pow(10,Math.Floor(Math.Log10(target)));
        double step=baseStep*((target/baseStep) switch{<1.45=>1,<3.3=>2,<7.5=>5,_=>10});
        double x0=X(0),y0=Y(0);
        void LabelAt(string s,double x,double y)
        {
            var t=new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),10.5,muted,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            g.DrawText(t,new(x-t.Width/2,y));
        }
        for(int j=-9;j<=9;j++)
        {
            double vx=(Math.Round(cx/step)+j)*step,vy=(Math.Round(cy/step)+j)*step;
            double x=X(vx),y=Y(vy);
            if(x>=0 && x<Width)
            {
                g.DrawLine(vx==0?axes:grid,new(x,0),new(x,Height));
                if(x>12 && x<Width-12)LabelAt(Short(vx),x+(vx==0?-9:0),Math.Clamp(y0+4,3,Height-17));
            }
            if(y>=0 && y<Height)
            {
                g.DrawLine(vy==0?axes:grid,new(0,y),new(Width,y));
                if(vy!=0 && y>8 && y<Height-9)LabelAt(Short(vy),Math.Clamp(x0-13,16,Width-15),y-7);
            }
        }
        for(int j=0;j<curves.Count;j++)
        {
            var path=new StreamGeometry();
            var fill=new Pen(Ink("#365ACAFF"),.62);
            bool connected=false;double lastY=double.NaN;
            using(var ctx=path.Open())
            {
                for(double px=0;px<=Width;px+=Width/PlotAnalysis.Count)
                {
                    double x=AtX(px),py=Y(analysis.Samples[j][(int)Math.Round(px*PlotAnalysis.Count/Width)]);
                    if(!double.IsFinite(py) || py< -Height*2 || py>Height*3)
                    {connected=false;lastY=double.NaN;continue;}
                    if(j==0 && data.Lower is double a && data.Upper is double b && x>=Math.Min(a,b) && x<=Math.Max(a,b))
                        g.DrawLine(fill,new(px,Math.Clamp(y0,-1,Height+1)),new(px,py));
                    if(double.IsFinite(lastY) && Math.Abs(py-lastY)<Height*.65)
                    {
                        if(!connected)ctx.BeginFigure(new(px-.5,lastY),false,false);
                        ctx.LineTo(new(px,py),true,true);connected=true;
                    }
                    else connected=false;
                    lastY=py;
                }
            }
            g.DrawGeometry(null,new Pen(colors[j],2.05),path);
        }
        if(data.Lower is double t && data.Slope is double k)
        {
            double x=X(t),y=Y(data.At(t));
            if(double.IsFinite(y) && Math.Abs(y)<1e5 && Math.Abs(k)<1e4 && Math.Abs(x)<1e5)
            {
                g.DrawLine(new Pen(aux,1.35),new(0,y+x*k),new(Width,y-(Width-x)*k));
                g.DrawEllipse(aux,null,new(x,y),4,4);
            }
        }
        var used=new List<Point>();
        foreach(var q in Points.OrderBy(p=>p.Kind==Feature.Crossing?0:1))
        {
            var center=new Point(X(q.X),Y(q.Y));
            if(center.Y<0 || center.Y>Height || used.Any(p=>(p-center).Length<8))continue;
            used.Add(center);
            var color=q.Kind==Feature.Crossing?Brushes.White:colors[q.First];
            if(q.Kind is Feature.Minimum or Feature.Maximum)
            {
                g.PushTransform(new RotateTransform(45,center.X,center.Y));
                g.DrawRectangle(color,border,new Rect(center.X-3.6,center.Y-3.6,7.2,7.2));g.Pop();
            }
            else g.DrawEllipse(color,border,center,4.15,4.15);
        }
    }
    protected override void OnDpiChanged(DpiScale oldDpi,DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi,newDpi);
        backdrop=null;InvalidateVisual();
    }
    protected override void OnRender(DrawingContext g)
    {
        // Cursor tracking only changes the crosshair, not the sampled curves.
        if(backdrop==null)
        {
            backdrop=new DrawingGroup();
            using(var drawing=backdrop.Open())DrawBackdrop(drawing);
            backdrop.Freeze();
        }
        g.DrawDrawing(backdrop);
        var selected=hovered??pinned;
        if(selected!=null)
        {
            var mark=new Point(X(selected.X),Y(selected.Y));
            g.DrawEllipse(Ink("#206BCEFF"),new Pen(Brushes.White,1.4),mark,8,8);
            g.DrawEllipse(Brushes.White,border,mark,4,4);
        }
        else if(pointer is Point pos)
        {
            int i=Nearest(pos);
            double y=Y(curves[i].At(AtX(pos.X)));
            g.DrawLine(axes,new(pos.X,0),new(pos.X,Height));
            if(y>=0 && y<=Height)g.DrawEllipse(colors[i],new Pen(Brushes.White,1.5),new(pos.X,y),4,4);
        }
    }
}
