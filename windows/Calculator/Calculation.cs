using System.Globalization;

namespace Isoletta;

internal enum CalcMode { Basic, Science, Derivative, Integral }
internal enum CalcError { Other, Incomplete, MissingBound }
internal readonly record struct MathResult(string Text,double? Value=null,bool Approximate=false);
internal sealed class CalcException(string reason,CalcError kind=CalcError.Other) : Exception(reason)
{
    internal CalcError Kind { get; } = kind;
}

// One bounded grammar for keyboard, pasted text and keypad input. Never runs user code.
internal sealed partial class Calculation(bool degrees,double? answer)
{
    const double Factor = Math.PI/180;
    double Angle => degrees ? Factor : 1;
    static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;
    internal static string Format(double x)
    {
        var s=Check(x).ToString("G12",Invariant).Replace("E+","E");
        return Locale.Turkish?s.Replace('.',','):s;
    }

    public MathResult Solve(string text,CalcMode mode,string lower="",string upper="")
    {
        var node=Parse(text);
        bool a=!string.IsNullOrWhiteSpace(lower), b=!string.IsNullOrWhiteSpace(upper);
        if (mode==CalcMode.Derivative)
        {
            var dx=Differentiate(node);
            if(!a) return new(Write(dx));
            double p=Eval(Parse(lower));
            Eval(node,p);
            return Numeric(Eval(dx,p));
        }
        if (mode==CalcMode.Integral)
        {
            if (!a && !b) return new(Write(Primitive(node))+" + C");
            if (!a || !b) throw new CalcException(Tr("İki sınırı da gir","Enter both limits"),CalcError.MissingBound);
            return Numeric(Integrate(node,Eval(Parse(lower)),Eval(Parse(upper))),true);
        }
        if(node.Variable)return new("f(x) = "+Write(node));
        return Numeric(Eval(node));
    }

    static MathResult Numeric(double value,bool approximate=false)=>new(Format(value),value,approximate);
    static double Check(double x)=>double.IsFinite(x)?x:throw new CalcException(Tr("Gerçel sonuç yok veya sayı çok büyük","No real result or number too large"));
    static double Divide(double a,double b)=>b==0 ? throw new CalcException(Tr("Sıfıra bölünemez","Cannot divide by zero")) : a/b;
    static double Power(double a,double b)
    {
        if(a==0 && b<=0) throw new CalcException(Tr("Tanımsız kuvvet","Undefined power"));
        return Math.Pow(a,b);
    }

    sealed record Node(string Op,Node? Left=null,Node? Right=null,double Value=0)
    {
        internal bool Variable { get; } = Op=="x" || Left?.Variable==true || Right?.Variable==true;
        internal Node A=>Left!;
        internal Node B=>Right!;
    }
    static Node N(double value)=>new("#",Value:Check(value));
    static readonly Node X=new("x"), Pi=new("π"), E=new("e");

    // The exponent after a number that starts at 'start', or 0. "2e+1" and "2e−1" are Euler's number
    // with an operator, while "1.5e-7" and "2E-1" are scientific notation. MathInk draws by the same rule.
    internal static int Exponent(string s,int start,int at)
    {
        if(at>=s.Length || s[at] is not ('e' or 'E'))return 0;
        int i=at+1;
        bool sign=i<s.Length && s[i] is '+' or '-';
        if(sign)i++;
        int digits=i;
        while(i<s.Length && char.IsAsciiDigit(s[i]))i++;
        if(i==digits || sign && s[at]=='e' && s.AsSpan(start,at-start).IndexOfAny('.',',')<0)return 0;
        return i-at;
    }

    const char Scientific='\u0001';
    static string MarkExponents(string s)
    {
        var marked=s.ToCharArray();
        for(int i=0;i<s.Length;)
        {
            if(!char.IsAsciiDigit(s[i]) && s[i] is not ('.' or ',')){i++;continue;}
            int start=i;
            while(i<s.Length && (char.IsAsciiDigit(s[i]) || s[i] is '.' or ','))i++;
            int length=Exponent(s,start,i);
            if(length>0)marked[i]=Scientific;
            i+=length;
        }
        return new(marked);
    }

    Node Parse(string input)
    {
        if(string.IsNullOrWhiteSpace(input))throw new CalcException(Tr("Bir ifade gir","Enter an expression"));
        if(input.Length>220)throw new CalcException(Tr("İfade çok uzun","Expression is too long"));
        var s=MarkExponents(input.Trim()).Replace('İ','i').ToLowerInvariant().Replace(',','.').Replace('×','*')
            .Replace('·','*').Replace('÷','/').Replace('−','-').Replace("²","^2").Replace("³","^3");
        int i=0,nodes=0;
        char Peek()=>i<s.Length?s[i]:'\0';
        void Space(){while(char.IsWhiteSpace(Peek()))i++;}
        bool Eat(char ch){ Space();if(Peek()!=ch)return false;i++;return true; }
        void Close(){if(!Eat(')'))throw new CalcException(Tr("Parantezi kapat","Close the parenthesis"),CalcError.Incomplete);}
        bool Digit()=>char.IsAsciiDigit(Peek());

        Node Expression(int precedence=0,int depth=0)
        {
            if(++nodes>112 || depth>42)throw new CalcException(Tr("İfade çok karmaşık","Expression is too complex"));
            Space();
            Node left;
            if(Eat('-'))left=new("neg",Expression(25,depth+1));
            else if(Eat('+'))left=Expression(25,depth+1);
            else if(Eat('(')){left=Expression(0,depth+1);Close();}
            else if(Digit() || Peek()=='.')
            {
                int start=i;
                while(Digit())i++;
                if(Peek()=='.'){i++;while(Digit())i++;}
                if(Peek()==Scientific)
                {
                    i++;
                    if(Peek() is '+' or '-')i++;
                    while(Digit())i++;
                }
                if(!double.TryParse(s[start..i].Replace(Scientific,'e'),NumberStyles.Float,Invariant,out double value))
                    throw new CalcException(Tr("Geçersiz sayı","Invalid number"));
                left=N(value);
            }
            else if(Eat('π'))left=Pi;
            else if(Eat('x'))left=X;
            else if(Peek()=='e' && !s.AsSpan(i).StartsWith("exp")){i++;left=E;}
            else if(Peek()=='√' || Peek()=='∛')
            {
                var fn=s[i++]=='√'?"sqrt":"cbrt";
                left=new(fn,Expression(31,depth+1));
            }
            else if(char.IsAsciiLetter(Peek()))
            {
                int start=i;
                while(char.IsAsciiLetter(Peek()))i++;
                string name=s[start..i];
                if(name=="pi")left=Pi;
                else if(name=="ans")left=N(answer??throw new CalcException(Tr("Henüz sayısal sonuç yok","No numeric result yet")));
                else
                {
                    if(name is not ("sin" or "cos" or "tan" or "cot" or "asin" or "acos" or "atan" or
                        "sqrt" or "cbrt" or "root" or "abs" or "log" or "ln" or "exp"))
                        throw new CalcException(Tr("Bilinmeyen fonksiyon","Unknown function"));
                    if(!Eat('('))throw new CalcException(Tr("Fonksiyon için parantez aç","Open parentheses for function"),CalcError.Incomplete);
                    var arg=Expression(0,depth+1);
                    if(name=="root")
                    {
                        if(!Eat(';'))throw new CalcException(Tr("root(derece;sayı) kullan","Use root(degree;number)"));
                        left=new(name,arg,Expression(0,depth+1));
                    }
                    else left=new(name,arg);
                    Close();
                }
            }
            else throw new CalcException(Tr("İfadeyi tamamla","Finish the expression"),CalcError.Incomplete);

            while(true)
            {
                Space();
                char op=Peek();
                if(op is '!' or '%'){ i++;left=new(op.ToString(),left); continue; }
                bool implicitProduct=op is '(' or 'π' or '√' or '∛' || char.IsAsciiLetter(op);
                if(!implicitProduct && Digit() && i>0 && s[i-1]==')')implicitProduct=true;
                if(implicitProduct)op='*';
                int power=op switch{'+' or '-'=>10,'*' or '/'=>20,'^'=>30,_=>-1};
                if(power<precedence) break;
                if(!implicitProduct)i++;
                left=new(op.ToString(),left,Expression(op=='^'?power:power+1,depth+1));
            }
            return left;
        }
        var result=Expression();
        Space();
        if(i!=s.Length)throw new CalcException(Tr("Yazımı kontrol et","Check the syntax"));
        return result;
    }

    static double Factorial(double v)
    {
        if(v<0 || v>170 || v!=Math.Truncate(v))throw new CalcException(Tr("Faktöriyel için 0–170 arası tam sayı gir","Enter an integer from 0 to 170 for factorial"));
        double p=1;
        for(int i=2;i<=v;i++)p*=i;
        return p;
    }

    static double Root(double n,double value)
    {
        if(n==0 || n!=Math.Truncate(n))throw new CalcException(Tr("Kök derecesi sıfırdan farklı tam sayı olmalı","Root degree must be a non-zero integer"));
        return value<0 && Math.Abs(n%2)==1 ? -Power(-value,1/n) : Power(value,1/n);
    }

    static double Trig(double y)=>Math.Abs(y)<1e-15 ? 0 : y;
    double Eval(Node node,double? x=null)
    {
        double a=node.Left==null?0:Eval(node.A,x);
        double b=node.Right==null?0:Eval(node.B,x);
        return Check(node.Op switch
        {
            "#"=>node.Value, "π"=>Math.PI, "e"=>Math.E,
            "x"=>x??throw new CalcException(Tr("x için Türev veya İntegral seç","Choose Derivative or Integral for x")),
            "+"=>a+b,"-"=>a-b,"*"=>a*b,"/"=>Divide(a,b),"^"=>Power(a,b),"neg"=>-a,"%"=>a/100,
            "!"=>Factorial(a),"sqrt"=>Math.Sqrt(a),"cbrt"=>Math.Cbrt(a),"root"=>Root(a,b),
            "ln"=>Math.Log(a),"log"=>Math.Log10(a),"exp"=>Math.Exp(a),"abs"=>Math.Abs(a),
            "sin"=>Trig(Math.Sin(a*Angle)),"cos"=>Trig(Math.Cos(a*Angle)),
            "tan"=>Divide(Trig(Math.Sin(a*Angle)),Trig(Math.Cos(a*Angle))),
            "cot"=>Divide(Trig(Math.Cos(a*Angle)),Trig(Math.Sin(a*Angle))),
            "asin"=>Math.Asin(a)/Angle,"acos"=>Math.Acos(a)/Angle,"atan"=>Math.Atan(a)/Angle,
            _=>throw new CalcException(Tr("Desteklenmeyen ifade","Unsupported expression"))
        });
    }

    // Adaptive Simpson quadrature with a shared sample cap and subdivision error checks.
    double Integrate(Node f,double a,double b)
    {
        if(a==b)return 0;
        if(b<a)return -Integrate(f,b,a);
        string failure=Tr("Aralığı böl veya sınırları kontrol et","Split the interval or check the limits");
        int evaluations=0;
        double At(double x)
        {
            if(++evaluations>40000) throw new CalcException(failure);
            return Eval(f,x);
        }
        double Refine(double l,double r,double fl,double fm,double fr,double whole,double eps,int remaining)
        {
            double mid=l+(r-l)/2;
            double leftMid=At((l+mid)/2),rightMid=At((mid+r)/2);
            double left=(mid-l)*(fl+4*leftMid+fm)/6, right=(r-mid)*(fm+4*rightMid+fr)/6;
            double correction=left+right-whole;
            if(Math.Abs(correction)<=15*Math.Max(1e-13,eps))return left+right+correction/15;
            if(remaining==0 || mid==l || mid==r)throw new CalcException(failure);
            return Refine(l,mid,fl,leftMid,fm,left,eps/2,remaining-1)
                +Refine(mid,r,fm,rightMid,fr,right,eps/2,remaining-1);
        }
        double sum=0;
        // Unequal sections avoid sampling the same phase of periodic inputs.
        double start=a,fl=At(start);
        for(int i=1;i<=16;i++)
        {
            double t=i/16d;
            double end=i==16?b:a+(b-a)*t*(0.93+0.07*t);
            double mid=At(start+(end-start)/2),fr=At(end);
            double whole=(end-start)*(fl+4*mid+fr)/6;
            sum+=Refine(start,end,fl,mid,fr,whole,1e-10*(1+Math.Abs(whole)),32);
            start=end;fl=fr;
        }
        return Check(sum);
    }
}
