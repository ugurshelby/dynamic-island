using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Isoletta.Kit;

namespace Isoletta;

// Typeset directly from the source, even while the last token is incomplete.
// Cursor stops retain source offsets so keyboard selection, undo and paste stay native.
internal sealed class MathInk : FrameworkElement
{
    readonly TextBox? input;
    string text;
    public void SetValue(string next){text=next;InvalidateVisual();}
    // A formula that stands alone is read aloud. Inside a button or over a field the owner already has the name.
    public bool Spoken {get;init;}
    protected override AutomationPeer? OnCreateAutomationPeer()
    {
        if(!Spoken)return null;
        AutomationProperties.SetName(this,text);
        return new FrameworkElementAutomationPeer(this);
    }
    public bool Differential {get;init;}
    readonly Brush ink;
    readonly double em;
    readonly bool right;
    readonly Dictionary<int,Point> stops=new();
    int anchor;
    double shift;
    public MathInk(string value,double size,string color,double w,double h,bool alignRight=false,TextBox? field=null)
    {
        text=value;em=size;ink=Ink(color);Width=w;Height=h;right=alignRight;
        input=field;
        ClipToBounds=true;IsHitTestVisible=false;
        if(field==null)return;
        field.Opacity=0;
        field.TextChanged+=(_,_)=>InvalidateVisual();
        field.SelectionChanged+=(_,_)=>InvalidateVisual();
        field.GotKeyboardFocus+=(_,_)=>InvalidateVisual();
        field.LostKeyboardFocus+=(_,_)=>InvalidateVisual();
        int Index(Point p)=>stops.Count==0?0:Math.Min(field.Text.Length,stops.MinBy(t=>
            Math.Abs(t.Value.X-p.X)+.48*Math.Abs(t.Value.Y-p.Y)).Key);
        field.PreviewMouseLeftButtonDown+=(_,e)=>{
            if(Visibility!=Visibility.Visible)return;
            e.Handled=true;field.Focus();
            if(e.ClickCount>1){field.SelectAll();return;}
            anchor=Index(e.GetPosition(field));
            field.Select(anchor,0);field.CaptureMouse();
        };
        field.PreviewMouseMove+=(_,e)=>{
            if(Visibility!=Visibility.Visible || !field.IsMouseCaptured || e.LeftButton!=MouseButtonState.Pressed)return;
            int to=Index(e.GetPosition(field));
            field.Select(Math.Min(anchor,to),Math.Abs(anchor-to));
        };
        field.PreviewMouseLeftButtonUp+=(_,_)=>{if(Visibility==Visibility.Visible && field.IsMouseCaptured)field.ReleaseMouseCapture();};
    }
    record Box(double W,double Up,double Down,Action<DrawingContext,double,double> Paint);

    protected override void OnRender(DrawingContext dc)
    {
        stops.Clear();
        string s=input?.Text??text;
        var brush=input?.Foreground??ink;
        var face=new Typeface("Cambria Math");
        string[] funcs=["asin","acos","atan","cos","sin","tan","cot","log","ln","exp","abs"];
        int i=0;
        var rule=new Pen(brush,1.1);
        void Mark(int n,double x,double y){if(n>=0)stops[n]=new Point(x,y);}
        Box Glyph(string t,double f,int a,int b)
        {
            var ft=new FormattedText(t,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face,f,brush,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            double space=t is "+" or "−" or "=" or "×" or "·" ? f*.1:0;
            double w=ft.WidthIncludingTrailingWhitespace+2*space;
            return new(w,f*.53,f*.47,(g,x,y)=>{
                Mark(a,x,y);Mark(b,x+w,y);
                g.DrawText(ft,new Point(x+space,y-ft.Baseline+f*.31));
            });
        }
        Box Row(List<Box> parts,double f)
        {
            if(parts.Count==0)return Glyph(" ",f,i,i);
            return new(parts.Sum(k=>k.W),parts.Max(k=>k.Up),parts.Max(k=>k.Down),(g,x,y)=>{
                foreach(var k in parts){k.Paint(g,x,y);x+=k.W;}
            });
        }
        Box Fraction(Box a,Box b,int n,double f)
        {
            double w=Math.Max(a.W,b.W)+6;
            return new(w,a.Up+a.Down+2,b.Up+b.Down+2,(g,x,y)=>{
                a.Paint(g,x+(w-a.W)/2,y-a.Down-2);
                b.Paint(g,x+(w-b.W)/2,y+b.Up+2);
                g.DrawLine(rule,new(x+1,y),new(x+w-1,y));
                Mark(n,x+(w+a.W)/2,y-a.Down-2);
            });
        }
        Box Atom(double f,int depth,bool signed=false)
        {
            int start=i;
            if(i>=s.Length || s[i]==')')return Glyph("□",f,start,start);
            char c=s[i++];
            if(depth>28)return Glyph(c.ToString(),f,start,i);
            if(signed && c is '-' or '−' or '+')return Row([Glyph(c=='+'?"+":"−",f,start,i),Atom(f,depth+1)],f);
            if(c=='(')
            {
                var inner=Line(f,depth+1);
                var l=Glyph("(",f,start,start+1);
                if(i>=s.Length)return Row([l,inner],f);
                int end=i++;
                return Row([l,inner,Glyph(")",f,end,i)],f);
            }
            bool Match(string name)=>s.AsSpan(start).StartsWith(name,StringComparison.OrdinalIgnoreCase);
            bool indexed=Match("root(");
            bool cube=c=='∛' || Match("cbrt(");
            if(indexed || cube || c=='√' || Match("sqrt("))
            {
                if(c is not ('√' or '∛'))i=start+4;
                bool parens=i<s.Length && s[i]=='(';
                if(parens)i++;
                Box? index=null;
                if(indexed)
                {
                    index=Line(Math.Max(8,f*.5),depth+1,true);
                    if(i<s.Length && s[i]==';')i++;
                }
                int from=i;
                var inner=parens?Line(f,depth+1):Atom(f,depth+1);
                int to=i;
                if(parens && i<s.Length && s[i]==')')i++;
                int end=i;
                double pad=Math.Max(f*.78,(index?.W??0)+f*.45),up=inner.Up+2.3,w=inner.W+pad+2;
                var degree=cube?Glyph("3",f*.49,start,start):index;
                return new(w,up,inner.Down,(g,x,y)=>{
                    var path=new StreamGeometry();
                    using(var ctx=path.Open())
                    {
                        ctx.BeginFigure(new(x+1,y),false,false);
                        ctx.PolyLineTo([new(x+pad*.25,y-2),new(x+pad*.5,y+inner.Down*.78),
                            new(x+pad*.87,y-up+1),new(x+w,y-up+1)],true,false);
                    }
                    g.DrawGeometry(null,rule,path);
                    degree?.Paint(g,x,y-.39*f);
                    inner.Paint(g,x+pad,y);
                    Mark(start,x,y);Mark(from,x+pad,y);Mark(to,x+w-2,y);Mark(end,x+w+1,y);
                });
            }
            foreach(string name in funcs)
            {
                if(!Match(name+"("))continue;
                var items=new List<Box>();
                i=start;
                foreach(char letter in name){items.Add(Glyph(letter.ToString(),f,i,i+1));i++;}
                items.Add(Atom(f,depth+1));
                return Row(items,f);
            }
            if(Match("pi")){i++;return Glyph("π",f,start,i);}
            if(Match("ans"))
            {
                i=start+3;
                return Row(Enumerable.Range(start,3).Select(n=>Glyph(s[n].ToString(),f,n,n+1)).ToList(),f);
            }
            if(char.IsAsciiDigit(c) || c=='.' || c==',')
            {
                var digits=new List<Box>{Glyph(c.ToString(),f,start,i)};
                while(i<s.Length && (char.IsAsciiDigit(s[i]) || s[i] is ',' or '.'))
                {digits.Add(Glyph(s[i].ToString(),f,i,i+1));i++;}
                for(int end=i+Calculation.Exponent(s,start,i);i<end;i++)
                    digits.Add(Glyph(s[i]=='-'?"−":s[i].ToString(),f,i,i+1));
                return Row(digits,f);
            }
            return Glyph(c switch{'*'=>"×",'-'=>"−",'x' when !(start>0 && s[start-1]=='e')=>"𝑥",_=>c.ToString()},f,start,i);
        }
        // 2^3! is 2^(3!) and 100/50% is 100/(50%), so these signs stay with the operand.
        Box Operand(double f,int depth)
        {
            var box=Atom(f,depth+1,true);
            while(i<s.Length && depth<25)
            {
                if(s[i]=='^')box=Power(box,f,depth+1);
                else if(s[i] is '!' or '%'){box=Row([box,Glyph(s[i].ToString(),f,i,i+1)],f);i++;}
                else break;
            }
            return box;
        }
        Box Power(Box left,double f,int depth)
        {
            int n=i++;
            double small=Math.Max(8,f*.7);
            var top=Operand(small,depth);
            double lift=Math.Max(f*.41,left.Up*.77);
            return new(left.W+top.W+1,Math.Max(left.Up,top.Up+lift),left.Down,(g,x,y)=>{
                left.Paint(g,x,y);top.Paint(g,x+left.W+1,y-lift);
                Mark(n,x+left.W,y);Mark(n+1,x+left.W+1,y-lift);
            });
        }
        Box Line(double f,int depth,bool index=false)
        {
            var list=new List<Box>();
            if(i<s.Length && (s[i]==')' || index && s[i]==';') && depth>0)return Glyph("□",f,i,i);
            while(i<s.Length && (!index || s[i]!=';') && (s[i]!=')' || depth==0))
            {
                if(s[i]==')'){list.Add(Glyph(")",f,i,i+1));i++;continue;}
                if(s[i]=='^' && list.Count>0){list[^1]=Power(list[^1],f,depth);continue;}
                if(s[i] is '/' or '÷' && list.Count>0)
                {
                    int n=i++;
                    var bottom=Operand(f,depth);
                    list[^1]=Fraction(list[^1],bottom,n,f);
                    continue;
                }
                list.Add(Atom(f,depth));
            }
            return Row(list,f);
        }
        var line=Line(em,0);
        if(Differential && s.Length>0)line=Row([line,Glyph("  d𝑥",em*.9,-1,-1)],em);
        double scale=Math.Min(1,(Height-2)/(line.Up+line.Down));
        scale=Math.Min(scale,Math.Max(input==null ? .56 : .72,(Width-5)/Math.Max(1,line.W)));
        double width=line.W*scale;
        double left=right?Math.Max(2,Width-width-3):2;
        double axis=(Height+(line.Up-line.Down)*scale)/2;
        var drawing=new DrawingGroup();
        using(var g=drawing.Open())line.Paint(g,0,0);
        if(input!=null && input.IsKeyboardFocused && stops.TryGetValue(input.CaretIndex,out var at))
        {
            double x=left+at.X*scale;
            shift=Math.Clamp(shift,x-Width+4,x-2);
        }
        shift=Math.Clamp(shift,0,Math.Max(0,width-Width+6));
        foreach(var k in stops.Keys)
        {
            var mark=stops[k];
            stops[k]=new(left-shift+mark.X*scale,axis+mark.Y*scale);
        }
        dc.PushTransform(new MatrixTransform(scale,0,0,scale,left-shift,axis));
        dc.DrawDrawing(drawing);dc.Pop();
        if(input==null || !input.IsKeyboardFocused)return;
        var caret=stops.GetValueOrDefault(input.CaretIndex,new Point(Width-3,Height/2));
        if(input.SelectionLength>0)
        {
            var chosen=stops.Where(t=>t.Key>=input.SelectionStart && t.Key<=input.SelectionStart+input.SelectionLength)
                .Select(t=>t.Value.X).ToArray();
            if(chosen.Length>0)dc.DrawRoundedRectangle(Ink("#55348AC7"),null,
                new Rect(chosen.Min(),2,Math.Max(2,chosen.Max()-chosen.Min()),Height-4),3,3);
        }
        else dc.DrawLine(new Pen(Ink("#8ED9FF"),1.4),new(caret.X,caret.Y-9),new(caret.X,caret.Y+9));
    }
}
