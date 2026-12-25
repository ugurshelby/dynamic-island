namespace Isoletta;

internal sealed record StudyStep(string Title,string Formula,string Why);
internal sealed record PlotData(Func<double,double> At,double? Lower,double? Upper,double? Slope);

internal sealed partial class Calculation
{
    public PlotData Plot(string source,CalcMode mode,string lower="",string upper="")
    {
        var n=Parse(source);
        double? Bound(string s)=>string.IsNullOrWhiteSpace(s)?null:Eval(Parse(s));
        double? lo=null,hi=null,slope=null;
        if(mode==CalcMode.Integral){lo=Bound(lower);hi=Bound(upper);}
        if(mode==CalcMode.Derivative && Bound(lower) is double at)
        {
            lo=at;
            try{Eval(n,at);slope=Eval(Differentiate(n),at);}catch(CalcException){}
        }
        return new(x=>{
            try{return Eval(n,x);}
            catch(CalcException){return double.NaN;}
        },lo,hi,slope);
    }

    public List<StudyStep> Explain(string source,CalcMode mode,string lower="",string upper="")
    {
        var steps=new List<StudyStep>();
        void AddStep(string title,string text,string why)
        {
            var entry=new StudyStep(title,text,why);
            if(!steps.Contains(entry))steps.Add(entry);
        }
        var n=Parse(source);
        var solution=Solve(source,mode,lower,upper);
        string Fmt(Node node)=>Write(node);
        bool derivative=mode==CalcMode.Derivative;
        bool trig=false;
        void Walk(Node a)
        {
            if(steps.Count>=25)return;
            if(!a.Variable)
            {
                if(derivative)AddStep(Tr("Sabitin türevi sıfırdır","The derivative of a constant is zero"),Fmt(a)+" → 0",Reason(a,true));
                else AddStep(Tr("Sabiti x ile çarp","Multiply the constant by x"),Fmt(a)+" → "+Fmt(Primitive(a)),Reason(a,false));
                return;
            }
            if(a.Op is "sin" or "cos" or "tan" or "cot" or "asin" or "acos" or "atan")trig=true;
            bool binary=a.Right!=null;
            if(a.Op is "+" or "-")
            {
                string sign=a.Op=="+"?"+":"−";
                string left=Fmt(a.A),right=Fmt(a.B);
                AddStep(Tr("İfadeyi terimlerine ayır","Split the expression into terms"),derivative?
                    $"({left})′ {sign} ({right})′":$"∫ ({left}) dx {sign} ∫ ({right}) dx",
                    derivative?Tr("Toplamın veya farkın türevini terim terim alabilirsin. Önce her parçaya uygun kuralı bul.","You can differentiate a sum or difference term by term. First pick the rule for each part."):
                    Tr("İntegrali toplam veya fark boyunca dağıtabilirsin. Böylece her parçayı ayrı bir kuralla çözebilirsin.","You can distribute the integral across a sum or difference and solve each part with its own rule."));
            }
            if(a.Op is "+" or "-" || derivative && a.Op is "*" or "/")
            {
                if(a.A.Variable || a.Op is "+" or "-")Walk(a.A);
                if(a.B.Variable || a.Op is "+" or "-")Walk(a.B);
            }
            else if(!derivative && (a.Op=="*" && (!a.A.Variable || !a.B.Variable) || a.Op=="/" && !a.B.Variable))
                Walk(a.A.Variable?a.A:a.B);
            else if(derivative && a.Left!=null)
            {
                if(a.A.Variable && a.A!=X)Walk(a.A);
                if(binary && a.B.Variable && a.B!=X)Walk(a.B);
            }
            if(!derivative && a.Op=="*" && a.A.Variable && a.B.Variable && a.A!=a.B && (a.A==X || a.B==X))
            {
                var factor=a.A==X?a.B:a.A;
                var v=Primitive(factor);
                AddStep(Tr("Çarpanları seç","Choose the parts"),"u = x ,   dv = "+Fmt(factor)+" dx",Tr("Türevi 1 olacağı için x’i u seç. Kolayca integralini alabileceğin çarpanı dv olarak bırak.","Choose u = x because its derivative is 1. Leave the factor that is easy to integrate as dv."));
                AddStep(Tr("Türev ve integrali bul","Differentiate u and integrate dv"),"du = dx ,   v = "+Fmt(v),Tr("u’nun türevini, dv’nin integralini al. Bu iki sonuç kısmi integrasyon formülündeki du ve v yerlerine geçer.","Differentiate u and integrate dv. These two results fill in du and v in integration by parts."));
                AddStep(Tr("Kalan integrali hesapla","Evaluate the remaining integral"),"∫ ("+Fmt(v)+") dx = "+Fmt(Primitive(v)),Tr("du artık dx. İkinci integralde x çarpanı ortadan kalktığı için daha basit bir işlem kaldı.","du is now dx. With the factor of x gone, the second integral is simpler."));
            }
            if(derivative && a.Op is "*" or "/" && a.A.Variable && a.B.Variable)
            {
                string u=Fmt(a.A),v=Fmt(a.B),du=Fmt(Differentiate(a.A)),dv=Fmt(Differentiate(a.B));
                AddStep(Tr("İki parçanın türevlerini yerleştir","Substitute both derivatives"),
                    a.Op=="*"?$"({du})·({v}) + ({u})·({dv})":$"(({du})·({v})−({u})·({dv}))/({v})^2",
                    a.Op=="*"?Tr("İki çarpan da değişiyor. İkisinin türevini alıp çarpmak birinci türevi vermez.","Both factors vary. Differentiating both at once and multiplying does not give the first derivative."):
                    Tr("Payda sıfır olamaz. Paydaki çıkarma sırasına dikkat et, ilk terim payın türeviyle başlar.","The denominator cannot be zero. Watch the subtraction order in the numerator: the first term starts with the numerator's derivative."));
            }
            string label=a.Op switch{
                "x"=>derivative?Tr("x’in türevi 1’dir","The derivative of x is 1"):Tr("Kuvveti bir artır ve ikiye böl","Raise the power by one and divide by two"),
                "+" or "-"=>Tr("Terimleri ayrı ayrı işle ve birleştir","Handle each term and combine"),
                "*" when !a.A.Variable || !a.B.Variable=>Tr("Sabit çarpanı dışarı al","Pull out the constant factor"),
                "*" when !derivative && a.A==X && a.B==X=>Tr("x çarpı x için kuvvet kuralı","Power rule for x times x"),
                "*"=>derivative?Tr("Çarpım kuralı  u′v + uv′","Product rule  u′v + uv′"):Tr("Kısmi integrasyon  uv − ∫v du","Integration by parts  uv − ∫v du"),
                "/" when !a.B.Variable=>Tr("Sabit böleni koru","Keep the constant divisor"),
                "/"=>derivative?Tr("Bölüm kuralı  (u′v − uv′) / v²","Quotient rule  (u′v − uv′) / v²"):
                    a.B==new Node("+",N(1),Pow(X,N(2)))?Tr("Arktanjantın türevini kullan","Use the arctangent derivative"):Tr("Logaritma kuralını uygula","Apply the logarithm rule"),
                "^" when !a.A.Variable=>Tr("Üstel fonksiyon kuralı","Exponential rule"),
                "^" when a.B.Variable=>Tr("Logaritmik türev kuralı","Logarithmic differentiation"),
                "^" when !derivative && Eval(a.B)==-1=>Tr("−1 kuvveti için logaritma kullan","Use the logarithm for power −1"),
                "^" or "sqrt" or "cbrt" or "root"=>derivative?Tr("Kuvvet kuralını uygula","Apply the power rule"):Tr("Kuvveti bir artır, yeni kuvvete böl","Raise the power by one and divide"),
                "sin" or "cos" or "tan" or "cot"=>Tr("Trigonometrik kuralı uygula","Apply the trigonometric rule"),
                "ln" or "log"=>derivative?Tr("Logaritmanın türevini al","Differentiate the logarithm"):Tr("Kısmi integrasyon uygula","Use integration by parts"),
                "exp"=>Tr("Üstel fonksiyon kuralı","Exponential rule"),
                "neg"=>Tr("Eksi işaretini koru","Keep the minus sign"),_=>derivative?Tr("Türev kuralını uygula","Apply the derivative rule"):Tr("İntegral kuralını uygula","Apply the integral rule")};
            if(a.Op is "sin" or "cos" or "tan" or "exp" or "ln" or "sqrt" or "cbrt" or "^" && a.A.Variable && a.A!=X &&
               (a.Op!="^" || !a.B.Variable))
            {
                AddStep(derivative?Tr("Zincir kuralı için iç türevi bul","Find the inner derivative for the chain rule"):Tr("İç fonksiyon için değişken değiştir","Substitute for the inner function"),
                    "u = "+Fmt(a.A)+" ,   u′ = "+Fmt(Differentiate(a.A)),derivative?Tr("İçeride bir fonksiyon daha var. Dış fonksiyonun u’ya göre değişimini x’e çevirmek için u′ gerekir.","There is an inner function. Multiplying by u′ converts the outer rate of change with respect to u into x."):Tr("İç ifadeye u adını ver. Burada u′ sabittir. du = u′ dx olduğundan dx yerine du/u′ yazabilirsin.","Call the inner expression u. Here u′ is constant, so du = u′ dx lets you replace dx with du/u′."));
                label=derivative?Tr("Dış türevi iç türevle çarp","Multiply outer and inner derivatives"):Tr("İç fonksiyonun eğimine böl","Divide by the inner slope");
            }
            var output=derivative?Differentiate(a):Primitive(a);
            AddStep(label,Fmt(a)+"  →  "+Fmt(output),Reason(a,derivative));
        }
        if(derivative)
        {
            Walk(n);
            if(!string.IsNullOrWhiteSpace(lower))
                {
                var dx=Differentiate(n);
                AddStep(Tr("Noktayı türevde yerine koy","Substitute the point into the derivative"),"f′("+lower+") = "+Write(dx,lower)+" = "+solution.Text,
                    Tr("Önce türevi aldık. Şimdi x yerine seçtiğin değeri koy. Sonuç, o noktadaki teğetin eğimidir.","First we took the derivative. Now substitute your chosen x value to get the tangent slope at that point."));
            }
            else AddStep(Tr("Sonuç","Result"),"f′(x) = "+solution.Text,Tr("Bu ifade her uygun x için anlık değişim hızını verir. Bir x değeri girerek o noktadaki eğimi bulabilirsin.","This gives the instantaneous rate of change for any valid x. Enter an x value to find the slope there."));
        }
        else if(mode==CalcMode.Integral)
        {
            if(string.IsNullOrWhiteSpace(lower))
            {
                Walk(n);
                AddStep(Tr("İntegral sabitini ekle","Add the constant of integration"),"F(x) = "+solution.Text,Tr("Sabitin türevi sıfırdır. Bu yüzden tüm ilkel fonksiyonları göstermek için bir kez + C ekle. Kontrol için sonucun türevini al.","The derivative of a constant is zero, so add + C once to represent every antiderivative. Differentiate to check."));
            }
            else
            {
                double lo=Eval(Parse(lower)),hi=Eval(Parse(upper));
                try
                {
                    Node primitive=Primitive(n);
                    double a=Eval(primitive,lo),b=Eval(primitive,hi);
                    if(Math.Abs((b-a)-solution.Value!.Value)>1e-8*Math.Max(1,Math.Abs(b-a)))
                        throw new CalcException(Tr("Sayısal çözüm","Numerical solution"));
                    Walk(n);
                    AddStep(Tr("Üst sınırı yerine koy","Evaluate at the upper limit"),"F("+upper+") = "+Write(primitive,upper)+" = "+Format(b),Tr("Önce üst sınırı ilkel fonksiyonda yerine koy. Temel teoreme göre bu değerden alt sınırdaki değeri çıkaracağız.","First substitute the upper limit into the antiderivative. By the fundamental theorem, we will subtract the lower-limit value from this."));
                    AddStep(Tr("Alt sınırı yerine koy","Evaluate at the lower limit"),"F("+lower+") = "+Write(primitive,lower)+" = "+Format(a),Tr("Aynı ilkel fonksiyonu bu kez alt sınırda hesapla. Her iki değerde aynı sabit olduğu için + C farkta yok olur.","Evaluate the same antiderivative at the lower limit. Both values share the same constant, so + C cancels out."));
                    AddStep(Tr("Üst değerden alt değeri çıkar","Subtract the lower value from the upper"),Format(b)+" − ("+Format(a)+") ≈ "+solution.Text,Tr("F(b) − F(a) işaretli alanı verir. x ekseninin altındaki kısımlar negatif katkı yapar. Sınırları değiştirirsen sonuç işaret değiştirir.","F(b) − F(a) gives the signed area. Regions below the x-axis contribute negatively, and swapping the limits flips the sign."));
                }
                catch(CalcException)
                {
                    steps.Clear();
                    double mid=lo+(hi-lo)/2;
                    AddStep(Tr("Uyarlamalı Simpson yöntemi","Adaptive Simpson's rule"),"a = "+lower+" ,   b = "+upper,Tr("Bu ifade için hazır bir ilkel fonksiyon bulamadık. Eğriyi küçük aralıklarda parabollerle yaklaştırarak sayısal sonuç elde edebiliriz.","No closed-form antiderivative was found here. We can approximate the curve with parabolas over small intervals to compute a numerical value."));
                    AddStep(Tr("Orta noktayı bul","Find the midpoint"),"m = (a+b)/2 = "+Format(mid),Tr("Uç noktaların arasını iki eşit parçaya ayır. Önce yöntemi tek bir aralık üzerinde görelim.","Split the interval into two equal halves to see the rule on a single panel first."));
                    // The midpoint can be a single undefined point, such as x = 0 in sin(x)/x.
                    double? middle=null;
                    try{middle=Eval(n,mid);}catch(CalcException){}
                    if(middle is double fm)AddStep(Tr("Fonksiyonu örnekle","Sample the function"),"f(a) = "+Format(Eval(n,lo))+" ,   f(m) = "+Format(fm)+" ,   f(b) = "+Format(Eval(n,hi)),Tr("Üç farklı nokta bir parabolü belirler. Eğrinin iki uçtaki ve ortadaki yüksekliğini hesapla.","Three points define a parabola. Compute the curve's height at both endpoints and the midpoint."));
                    AddStep(Tr("Parabolün integralini al","Integrate the parabola"),"S = (b−a)/6 · (f(a)+4f(m)+f(b))",Tr("Parabolü bu aralıkta integre edince ağırlıklar 1, 4, 1 olur. Orta noktanın değeri dört kat katkı yapar.","Integrating the parabola over the interval gives weights 1, 4, 1, so the midpoint counts four times."));
                    double coarse=middle is double m?(hi-lo)/6*(Eval(n,lo)+4*m+Eval(n,hi)):double.NaN;
                    if(double.IsFinite(coarse))AddStep(Tr("İlk yaklaşımı denetle","Check the first estimate"),"S ≈ "+Format(coarse),Tr("Bu değer tek parabolle bulunan ilk tahmindir. Aralığı bölünce sonuç değişiyorsa daha ince parçalar gerekir.","This is the initial single-parabola estimate. If splitting the interval changes the value, finer panels are needed."));
                    AddStep(Tr("Hatayı azaltmak için aralıkları böl ve topla","Subdivide intervals and sum"),"I ≈ "+solution.Text,Tr("Her parçayı iki yarısının toplamıyla karşılaştır. Fark büyükse tekrar böl. Yeterince yakın sonuçları hata düzeltmesiyle topla.","Compare each panel with the sum of its two halves. Split again where they differ, then sum the converged pieces with error correction."));
                }
            }
        }
        if(degrees && trig)steps.Insert(0,new(Tr("Dereceyi radyana dönüştür","Convert degrees to radians"),"θ rad = θ · π/180",Tr("Standart trigonometrik türev ve integral kuralları radyan içindir. Derece modunda açı dönüşümünü de hesaba kat.","Standard trigonometric derivative and integral rules use radians. Include the angle conversion in degree mode.")));
        return steps;
    }
}
