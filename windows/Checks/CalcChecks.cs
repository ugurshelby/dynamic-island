using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace Isoletta;
internal sealed partial class Sidebar
{
    void CheckCalculator(List<string> log)
    {
        int passed=0;
        void Assert(bool condition,string label)
        {
            if(!condition)throw new InvalidOperationException("Calculator · "+label);
            passed++;
        }
        var radians=new Calculation(false,12.5);
        var deg=new Calculation(true,null);
        void Compare(string expr,double expected,CalcMode mode=CalcMode.Basic,string a="",string b="",bool degrees=false)
        {
            var actual=(degrees?deg:radians).Solve(expr,mode,a,b).Value;
            Assert(actual.HasValue && Math.Abs(actual.Value-expected)<=1e-8*Math.Max(1,Math.Abs(expected)),
                $"{expr} {actual} should be {expected}");
        }
        void Reject(string expr,CalcMode mode=CalcMode.Basic,string a="",string b="")
        {
            try { radians.Solve(expr,mode,a,b); }
            catch(CalcException){passed++;return;}
            Assert(false,expr+" was accepted");
        }
        const CalcMode D=CalcMode.Derivative,I=CalcMode.Integral;
        Compare("2+3×4",14);Compare("2(1+4)",10);Compare("1,5 + 2.75",4.25);
        Compare("2^3^2",512);Compare("-2^2",-4);Compare("(-2)²",4);Compare("2^-2",.25);
        Compare("1.23e-4",.000123);Compare("2π",2*Math.PI);Compare("√(81)+∛(-8)",7);
        // Euler's number followed by an operator is not scientific notation.
        Compare("2e+1",2*Math.E+1);Compare("2e−1",2*Math.E-1);Compare("2e-1",2*Math.E-1);Compare("2e+3x",3,D,"1");
        Compare("2E-1",.2);Compare("1E+3",1000);Compare("1.5e3",1500);Compare("1e3",1000);Compare("2,5e-2",.025);Compare("3e",3*Math.E);
        foreach(double value in new[]{1e-7,-2.5e-9,1e15,6.02e23})Compare(Calculation.Format(value),value);
        Compare("root(5;-32)",-2);Compare("5!",120);Compare("200×15%",30);
        Compare("Ans×2",25);Compare("2cos(π)+ln(e)+log(100)",1);
        Compare("sin(30)+cos(60)",1,degrees:true);Compare("atan(1)",45,degrees:true);
        Compare("x^2+3x+1",9,D,"3");Compare("sin(2x)",-2,D,"π/2");
        Compare("sin(x)",Math.PI/180,D,"0",degrees:true);Compare("ln(x)",.25,D,"4");
        Compare("sqrt(x)",.25,D,"4");Compare("x^x",4*(Math.Log(2)+1),D,"2");
        Compare("x·exp(x)",2*Math.E,D,"1");Compare("1/x",-.25,D,"2");
        Compare("x^2",1d/3,I,"0","1");Compare("x^2",-1d/3,I,"1","0");
        Compare("sin(x)",2,I,"0","π");Compare("sqrt(x)",2d/3,I,"0","1");
        Compare("cos(x)",180/Math.PI,I,"0","90",true);Compare("exp(-x^2)",.746824132812,I,"0","1");
        Compare("2x+1",0,I,"π","π");Compare("1/(1+x^2)",Math.PI/2,I,"-1","1");
        foreach(string expr in new[]{"x^2","3x+5","sin(2x)","cos(x)","1/x","sqrt(x)","ln(x)","e^x","1/(1+x^2)","x*sin(x)","x*cos(2x)","x*e^x"})
        {
            string primitive=radians.Solve(expr,I).Text;
            Assert(primitive.EndsWith(" + C"),"Constant of integration");
            Compare(primitive[..^4],radians.Solve(expr.Replace("x","(2)"),CalcMode.Basic).Value!.Value,D,"2");
        }
        Assert(radians.Solve("x^3+sin(x)",D).Text=="3·x^2+cos(x)","Symbolic derivative");
        Reject("1/0");Reject("0^0");Reject("sqrt(-1)");Reject("ln(0)");Reject("7+");
        Reject("tan(π/2)");Reject("exp(10000)");Assert(radians.Solve("5x^2",CalcMode.Basic).Text.StartsWith("f(x)"),"Graph input");Reject("x",I,"1");
        Reject("1/x",I,"-1","1");Reject("tan(x)",I,"0","π");Reject("abs(x)",D,"0");
        Reject("x*sin(x^2+cos(x))",I);Reject("root(0;5)");Reject(new string('(',60)+"1"+new string(')',60));

        List<PlotPoint> Analyze(params string[] expressions)=>new PlotAnalysis(
            expressions.Select(s=>radians.Plot(s,CalcMode.Basic)).ToList(),-5,5).Points;
        bool Near(double a,double b)=>Math.Abs(a-b)<1e-6;
        Assert(Analyze("1E10*(x-π)").Any(p=>p.Kind==Feature.Root && Near(p.X,Math.PI)),"Steep root");
        Assert(!Analyze("1/x").Any(p=>p.Kind==Feature.Root),"A pole is not a root");
        Assert(radians.Explain("sin(x)/x",I,"-1","1").Count>3,"Steps across a removable point");
        Assert(radians.Plot("ln(x)",D,"-1").Slope==null,"No tangent outside the domain");
        var two=Analyze("x^2-2","3-x^2");
        Assert(two.Count(p=>p.Kind==Feature.Root)==4,"Four distinct roots");
        Assert(two.Count(p=>p.Kind==Feature.Crossing && Near(Math.Abs(p.X),Math.Sqrt(2.5)) && Near(p.Y,.5))==2,"Two crossings");
        Assert(two.Any(p=>p.Kind==Feature.Minimum && Near(p.Y,-2)) && two.Any(p=>p.Kind==Feature.Maximum && Near(p.Y,3)),"Two local turns");
        Assert(Analyze("(x-0.321)^2").Count(p=>p.Kind==Feature.Root && Near(p.X,.321))==1,"Repeated root");
        Assert(Analyze("(x-0.321)^2+x","x").Count(p=>p.Kind==Feature.Crossing && Near(p.X,.321))==1,"Tangent intersection");
        Assert(!Analyze("x^2+1","x^2").Any(p=>p.Kind==Feature.Crossing),"Parallel curves");
        Assert(!Analyze("x","x").Any(p=>p.Kind==Feature.Crossing),"Coincident curves");
        Assert(Analyze("1/(x-0.123)").Count==0,"Pole is not a zero or extremum");
        Assert(Analyze("1/(x-0.123)^2").Count==0,"Double pole is not a maximum");
        Assert(Analyze("tan(x)").Count==3,"Tangent poles excluded");
        Assert(Analyze("x^3").Count==1,"Stationary inflection is not a turn");
        Assert(Analyze("abs(x-0.17)").Any(p=>p.Kind==Feature.Minimum && Near(p.X,.17)),"Cusp");
        Assert(Analyze("sqrt(x-0.1)").Any(p=>p.Kind==Feature.Root && Near(p.X,.1)),"Domain edge");
        Assert(Analyze("0","2").Count==0,"No isolated points");
        Assert(Analyze("x","-x","1","2").Count(p=>p.Kind==Feature.Crossing)==5,"All pairs");
        Assert(Analyze("sin(x)").Count(p=>p.Kind==Feature.Maximum)==2,"Sine peaks");
        var lesson=radians.Explain("sin(3x^2)",D,"2");
        Assert(lesson.All(s=>s.Why.Length>20) && lesson.Any(s=>s.Title.Contains("Zincir")) &&
            lesson.Last().Formula.Contains("(2)"),"Chain rule and substitution");
        Assert(radians.Explain("x*sin(x)",I).All(s=>s.Why.Length>20),"Integration by parts reasoning");
        Assert(radians.Explain("x/(x+1)",D).Any(s=>s.Why.Contains("çıkarma")),"Quotient rule reasoning");
        Assert(radians.Explain("sin(x)",I,"0","π").Any(s=>s.Formula=="F(π) = -cos(π) = 1"),"Trig substitution");
        Assert(radians.Explain("x^2",I,"1","2").Any(s=>s.Formula.Contains("(2)^3")),"Explicit upper substitution");
        Assert(radians.Explain("exp(-x^2)",I,"0","1").Any(s=>s.Title.Contains("İlk yaklaşım")),"Numerical comparison");
        var curve=radians.Plot("5x^2",CalcMode.Basic);
        Assert(curve.At(2)==20,"Graph value");
        Assert(double.IsNaN(radians.Plot("1/x",I).At(0)),"Graph domain gap");
        Assert(radians.Plot("x^3",D,"2").Slope==12,"Tangent line");
        Assert(radians.Explain("x^2+sin(x)",D,"0").Last().Formula.EndsWith("= 1"),"Derivative evaluation");
        Assert(radians.Explain("sin(x)",I,"0","π").Last().Formula.Contains("≈ 2"),"Definite steps");
        Assert(radians.Explain("exp(-x^2)",I,"0","1").Any(r=>r.Title.Contains("Simpson")),"Numerical steps");
        Assert(radians.Explain("x*sin(x)",I).Any(r=>r.Title.Contains("Kısmi")),"Parts");
        ShowPage(Page.Home,false);
        void Hit(string label)=>FindButton(label)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Hit("Hesap makinesi");
        Assert(page==Page.Calculator,"Open embedded calculator");
        Hit("√");Hit("9");Hit(")");Hit("+");Hit("2");
        Assert(formula=="sqrt(9)+2","Keypad functions · "+formula);
        Hit("AC");Hit("İntegral");Hit("sin");Hit("x");Hit(")");
        Assert(formula=="sin(x)" && loField!=null && hiField!=null,"Integral entry");
        loField!.Text="0";hiField!.Text="π";
        Hit("Çözüm adımları · Ctrl+J");Assert(study==Study.Steps,"Steps panel");
        Hit("Grafik");Assert(panel.Children.OfType<FunctionPlot>().Any(),"Graph panel");
        // The initial integral spans 165 of 312 pixels. Three zoom steps crop both roots.
        for(int z=0;z<3;z++)Hit("Yakınlaştır");
        Assert(!plot!.Points.Any(p=>p.Kind==Feature.Root),"Zoom crops endpoints");
        Hit("Fonksiyonlar");
        var extra=graphSheet!.Children.OfType<TextBox>().First();
        extra.Text="x+";
        void SheetButton(string text)=>graphSheet!.Children.OfType<Button>().Single(b=>Equals(b.ToolTip,text))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        SheetButton("Birlikte çiz");
        Assert(graphSheet!=null && comparisons.Count==0,"Invalid comparison retains input");
        extra.Text="cos(x)";SheetButton("Birlikte çiz");
        Assert(comparisons.Count==1 && plot!.Points.Any(p=>p.Kind==Feature.Crossing),"Add comparison");
        Assert(!plot!.Points.Any(p=>p.Kind==Feature.Root && p.First==0),"Preserve zoom on comparison");
        Hit("Sıfırla");
        Assert(plot.Points.Any(p=>p.Kind==Feature.Root && p.First==0),"Reset restores endpoints");
        Hit("Noktalar");SheetButton("Kesişim");
        var pointList=(StackPanel)graphSheet!.Children.OfType<ScrollViewer>().Single().Content;
        Assert(pointList.Children.OfType<Button>().All(b=>b.ToolTip.ToString()!.StartsWith("Kesişim")),"Filter");
        pointList.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(graphSheet==null,"Return to point");
        Hit("Fonksiyonlar");SheetButton("Temizle");SheetButton("Birlikte çiz");
        Assert(comparisons.Count==0,"Clear comparisons");
        Hit("Düzenle");Assert(editor?.Text=="sin(x)" && hiField?.Text=="π","Round trip");
        Hit("AC");Hit("x");Hit("xʸ");Hit("2");Hit("+");Hit("1");
        Assert(formula=="x^2+1","Power exit");
        Hit("AC");Hit("√");Hit("⌫");Assert(formula=="","Pair deletion");
        Hit("AC");Hit("Temel");
        Hit("3");Hit("+");Hit("4");editor!.SelectAll();Hit("x²");
        Assert(formula=="(3+4)^2","Selection as a power base");
        Hit("AC");Hit("Geri");
        Assert(page==Page.Home && editor==null,"Exit");
        log.Add($"Calculator · {passed} checks OK");

        var dwell=new Dwell();
        Assert(!dwell.Ready(true,true,0) && !dwell.Ready(true,true,130),"No expansion on pass");
        Assert(dwell.Ready(true,true,181) && !dwell.Ready(true,true,500),"One expansion per entry");
        dwell.Ready(false,true,600);
        Assert(!dwell.Ready(true,false,650) && !dwell.Ready(true,true,900) && dwell.Ready(true,true,1100),"Drag protection");
        foreach(bool edge in new[]{true,false})
        {
            right=edge;
            Point Far()=>new(edge?-100:W+100,H/2);
            Point Handle()=>new(edge?W-22:22,H/2);
            ShowPage(Page.Handle);
            ApproachSidebar(Far(),true,0);
            ApproachSidebar(Handle(),true,100);
            ApproachSidebar(Handle(),true,220);
            Assert(page==Page.Handle,"Quick pass");
            ApproachSidebar(Handle(),true,320);
            Assert(page==Page.Home,"Handle to Home");
            ApproachSidebar(Far(),true,400);
            ApproachSidebar(Far(),true,1100);
            Assert(page==Page.Handle,"Return to handle");
            ShowPage(Page.Rail);
            ApproachSidebar(Far(),true,1200);
            var arrow=new Point(edge?W-35:35,115);
            ApproachSidebar(arrow,true,1350);
            ApproachSidebar(arrow,true,1550);
            Assert(page==Page.Home,"Rail to Home");
            ShowPage(Page.Calculator);
            ApproachSidebar(Far(),true,1800);
            ApproachSidebar(Far(),true,2600);
            Assert(page==Page.Calculator,"Do not close an active tool");
        }
        var test=new IslandWindow(this);
        test.CheckIslandHover();
        test.Close();
        log.Add("Proximity · dwell, drag protection, both edges, rail, handle and island OK");
    }

    sealed partial class IslandWindow
    {
        internal void CheckIslandHover()
        {
            Draw();
            Point p=new(MaxW/2,12);
            ApproachIsland(p,true,0);
            ApproachIsland(p,true,120);
            if(expanded)throw new Exception("Early island expansion");
            ApproachIsland(p,true,200);
            if(!expanded)throw new Exception("Island did not expand");
            ApproachIsland(new Point(-20,20),true,300);
            if(!collapse.IsEnabled)throw new Exception("Island linger timer");
            Minimize();
            ApproachIsland(p,true,400);
            ApproachIsland(p,true,800);
            if(expanded)throw new Exception("Island reopened immediately");
        }
    }

    internal async Task CheckCalcInput(List<string> log)
    {
        ShowPage(Page.Calculator);
        using var source=new HwndSource(new HwndSourceParameters("Isoletta input check",1,1){WindowStyle=0});
        var field=editor!;
        const string original="sqrt(144)+2sin(pi/2)";
        field.Text=original;
        field.PreviewKeyDown+=(_,e)=>HandleCalcKey(e);
        var enter=new KeyEventArgs(Keyboard.PrimaryDevice,source,0,Key.Enter){RoutedEvent=PreviewKeyDownEvent};
        field.RaiseEvent(enter);
        for(int i=0;!afterEquals && i<100;i++)await Task.Delay(20);
        if(!enter.Handled || answer!=14 || calculations.Count!=1)throw new Exception("Enter");
        Insert("+");Insert("2");
        if(formula!="Ans+2" || entryAnswer!=14)throw new Exception("Chain from Ans");
        Restore(calculations[0]);
        if(formula!=original || editor?.Text!=original || lastResult?.Value!=14)throw new Exception("Restore");
        answer=20;
        SwitchMode(CalcMode.Derivative);
        if(entryAnswer!=20)throw new Exception("Ans after a mode change");
        editor!.Text="x^2";
        lastResult=new Calculation(false,null).Solve("x^2",CalcMode.Derivative);afterEquals=true;
        editor.CaretIndex=3;Insert("+");
        if(formula!="x^2+")throw new Exception("Continue a symbolic expression: "+formula);
        SwitchMode(CalcMode.Basic);
        ShowPage(Page.Home);
        log.Add("Calculator · keyboard Enter, Ans and history OK");
    }
}
