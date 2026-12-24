namespace Isoletta;

internal sealed partial class Calculation
{
    static bool Number(Node a,double value)=>a.Op=="#" && a.Value==value;
    static Node Neg(Node a)=>a.Op switch{"#"=>N(-a.Value),"neg"=>a.A,_=>new("neg",a)};
    static Node Add(Node a,Node b)
    {
        if(Number(a,0))return b;
        if(Number(b,0))return a;
        if(a.Op=="#" && b.Op=="#")return N(a.Value+b.Value);
        if(b.Op=="neg")return new("-",a,b.A);
        if(b.Op=="#" && b.Value<0)return new("-",a,Neg(b));
        if(a==b)return Mul(N(2),a);
        return new("+",a,b);
    }
    static Node Mul(Node a,Node b)
    {
        if(Number(a,0) || Number(b,0))return N(0);
        if(Number(a,1))return b;
        if(Number(b,1))return a;
        if(Number(a,-1))return Neg(b);
        if(Number(b,-1))return Neg(a);
        if(a.Op=="#" && b.Op=="#")return N(a.Value*b.Value);
        if(b.Op=="#") return Mul(b,a);
        if(a.Op=="#" && b.Op=="*" && b.A.Op=="#")return Mul(Mul(a,b.A),b.B);
        if(a.Op=="#" && b.Op=="/" && b.B.Op=="#" && b.B.Value!=0 && a.Value%b.B.Value==0)
            return Mul(N(a.Value/b.B.Value),b.A);
        return new("*",a,b);
    }
    static Node Div(Node a,Node b)
    {
        if(Number(b,0))throw new CalcException(Tr("Sıfıra bölünemez","Cannot divide by zero"));
        if(Number(b,1))return a;
        if(Number(a,0))return N(0);
        if(a.Op=="#" && b.Op=="#" && a.Value%b.Value==0)return N(a.Value/b.Value);
        return new("/",a,b);
    }
    static Node Pow(Node a,Node b)=>Number(b,1)?a:Number(b,0)?N(1):new("^",a,b);
    static Node F(string name,Node a)=>new(name,a);
    Node AngleNode=>degrees?Div(Pi,N(180)):N(1);

    Node Differentiate(Node n)
    {
        if(!n.Variable){Eval(n);return N(0);}
        if(n.Op=="x")return N(1);
        Node a=n.A,b=n.B,da=Differentiate(a);
        switch(n.Op)
        {
            case "neg":return Neg(da);
            case "%":return Div(da,N(100));
            case "+":return Add(da,Differentiate(b));
            case "-":return Add(da,Neg(Differentiate(b)));
            case "*":return Add(Mul(da,b),Mul(a,Differentiate(b)));
            case "/":return !b.Variable?Div(da,b):Div(Add(Mul(da,b),Neg(Mul(a,Differentiate(b)))),Pow(b,N(2)));
            case "^":
                if(!b.Variable)
                {
                    double power=Eval(b);
                    return Mul(Mul(N(power),Pow(a,N(power-1))),da);
                }
                if(!a.Variable)return Mul(Mul(n,a==E?N(1):F("ln",a)),Differentiate(b));
                return Mul(n,Add(Mul(Differentiate(b),F("ln",a)),Div(Mul(b,da),a)));
            case "sqrt":return Div(da,Mul(N(2),n));
            case "cbrt":return Div(da,Mul(N(3),Pow(n,N(2))));
            case "root" when !a.Variable:
                if(Eval(a)==1)return Differentiate(b);
                return Div(Differentiate(b),Mul(a,Pow(n,N(Eval(a)-1))));
            case "ln":return Div(da,a);
            case "log":return Div(da,Mul(a,F("ln",N(10))));
            case "exp":return Mul(da,n);
            case "abs":return Mul(da,Div(a,n));
            case "sin":return Mul(Mul(AngleNode,da),F("cos",a));
            case "cos":return Neg(Mul(Mul(AngleNode,da),F("sin",a)));
            case "tan":return Div(Mul(AngleNode,da),Pow(F("cos",a),N(2)));
            case "cot":return Neg(Div(Mul(AngleNode,da),Pow(F("sin",a),N(2))));
            case "asin":case "acos":
                var inverse=Div(da,Mul(AngleNode,F("sqrt",Add(N(1),Neg(Pow(a,N(2)))))));
                return n.Op=="acos"?Neg(inverse):inverse;
            case "atan":return Div(da,Mul(AngleNode,Add(N(1),Pow(a,N(2)))));
            default:throw new CalcException(Tr("Bu ifadenin türevi desteklenmiyor","Derivative of this expression is not supported"));
        }
    }

    Node Primitive(Node n)
    {
        string limits=Tr("Bu ifade için alt ve üst sınır gir","Enter lower and upper limits for this expression");
        if(!n.Variable){Eval(n);return Mul(n,X);}
        if(n.Op=="x")return Div(Pow(X,N(2)),N(2));
        Node a=n.A,b=n.B;
        switch(n.Op)
        {
            case "neg":return Neg(Primitive(a));
            case "%":return Div(Primitive(a),N(100));
            case "+":return Add(Primitive(a),Primitive(b));
            case "-":return Add(Primitive(a),Neg(Primitive(b)));
            case "*" when !a.Variable:return Mul(a,Primitive(b));
            case "*" when !b.Variable:return Mul(b,Primitive(a));
            case "*" when a==X && b==X:return Div(Pow(X,N(3)),N(3));
            case "*" when a==X || b==X:
                var fn=a==X?b:a;
                if(fn.Op is not ("sin" or "cos" or "exp") && !(fn.Op=="^" && !fn.A.Variable))throw new CalcException(limits);
                var v=Primitive(fn);
                return Add(Mul(X,v),Neg(Primitive(v)));
            case "/" when !b.Variable:return Div(Primitive(a),b);
            case "/" when !a.Variable && b==new Node("+",N(1),Pow(X,N(2))):
                return Mul(Mul(a,AngleNode),F("atan",X));
            case "/" when !a.Variable:
                return Div(Mul(a,F("ln",F("abs",b))),Slope(b));
            case "^" when !b.Variable:
                var p=Eval(b);
                var slope=Slope(a);
                if(p==-1)return Div(F("ln",F("abs",a)),slope);
                return Div(Pow(a,N(p+1)),Mul(slope,N(p+1)));
            case "^" when !a.Variable && Eval(a)>0:
                if(Eval(a)==1)return X;
                return Div(n,Mul(Slope(b),a==E?N(1):F("ln",a)));
            case "sqrt":return Div(Mul(N(2),Mul(a,n)),Mul(N(3),Slope(a)));
            case "cbrt":return Div(Mul(N(3),Mul(a,n)),Mul(N(4),Slope(a)));
            case "exp":return Div(n,Slope(a));
            case "ln":return Div(Add(Mul(a,n),Neg(a)),Slope(a));
            case "sin":return Div(Neg(F("cos",a)),Mul(AngleNode,Slope(a)));
            case "cos":return Div(F("sin",a),Mul(AngleNode,Slope(a)));
            case "tan":return Div(Neg(F("ln",F("abs",F("cos",a)))),Mul(AngleNode,Slope(a)));
            default:throw new CalcException(limits);
        }
        Node Slope(Node inner)
        {
            var slope=Differentiate(inner);
            if(slope.Variable || Eval(slope)==0)throw new CalcException(limits);
            return slope;
        }
    }

    static string Write(Node value,string variable="x")
    {
        int budget=450;
        string Print(Node n,int context=0)
        {
            if(--budget<0)throw new CalcException(Tr("Sonuç uzun, bir x değeri gir","Result is long; enter an x value"));
            int level=n.Op switch{
                "+" or "-"=>10,"*" or "/"=>20,"neg"=>25,"^"=>30,"!" or "%"=>40,
                "#" when n.Value<0=>25,_=>50};
            string s=n.Op switch{
                "#"=>Format(n.Value),"e" or "π"=>n.Op,
                "x"=>variable=="x" || context==0?variable:"("+variable+")",
                "neg"=>"-"+Print(n.A,25),
                "!" or "%"=>Print(n.A,40)+n.Op,
                "root"=>"root("+Print(n.A)+";"+Print(n.B)+")",
                "+" or "-" or "*" or "/" or "^"=>Print(n.A,level+(n.Op=="^"?1:0))+
                    (n.Op=="*"?"·":n.Op)+Print(n.B,level+1),
                _=>n.Op+"("+Print(n.A)+")"
            };
            return context>level ? "("+s+")" : s;
        }
        return Print(value);
    }
}
