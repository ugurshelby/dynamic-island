namespace Kenar;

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
            try{slope=Eval(Differentiate(n),at);}catch(CalcException){}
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
                if(derivative)AddStep("Sabitin türevi sıfırdır",Fmt(a)+" → 0",Reason(a,true));
                else AddStep("Sabiti x ile çarp",Fmt(a)+" → "+Fmt(Primitive(a)),Reason(a,false));
                return;
            }
            if(a.Op is "sin" or "cos" or "tan" or "cot" or "asin" or "acos" or "atan")trig=true;
            bool binary=a.Right!=null;
            if(a.Op is "+" or "-")
            {
                string sign=a.Op=="+"?"+":"−";
                string left=Fmt(a.A),right=Fmt(a.B);
                AddStep("İfadeyi terimlerine ayır",derivative?
                    $"({left})′ {sign} ({right})′":$"∫ ({left}) dx {sign} ∫ ({right}) dx",
                    derivative?"Toplamın veya farkın türevini terim terim alabilirsin. Önce her parçaya uygun kuralı bul.":
                    "İntegrali toplam veya fark boyunca dağıtabilirsin. Böylece her parçayı ayrı bir kuralla çözebilirsin.");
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
                AddStep("Çarpanları seç","u = x ,   dv = "+Fmt(factor)+" dx","x’i türev alınca 1 olacağı için u seç. Kolayca integralini alabileceğin çarpanı dv olarak bırak.");
                AddStep("Türev ve integrali bul","du = dx ,   v = "+Fmt(v),"u’yu türet, dv’nin integralini al. Bu iki sonuç kısmi integrasyon formülündeki du ve v yerlerine geçer.");
                AddStep("Kalan integrali hesapla","∫ ("+Fmt(v)+") dx = "+Fmt(Primitive(v)),"du artık dx. İkinci integralde x çarpanı ortadan kalktığı için daha basit bir işlem kaldı.");
            }
            if(derivative && a.Op is "*" or "/" && a.A.Variable && a.B.Variable)
            {
                string u=Fmt(a.A),v=Fmt(a.B),du=Fmt(Differentiate(a.A)),dv=Fmt(Differentiate(a.B));
                AddStep("İki parçanın türevlerini yerleştir",
                    a.Op=="*"?$"({du})·({v}) + ({u})·({dv})":$"(({du})·({v})−({u})·({dv}))/({v})^2",
                    a.Op=="*"?"İki çarpan da değişiyor. İkisini aynı anda türetip çarpmak birinci türevi vermez.":
                    "Payda sıfır olamaz. Paydaki çıkarma sırasına dikkat et, ilk terim payın türeviyle başlar.");
            }
            string label=a.Op switch{
                "x"=>derivative?"x’in türevi 1’dir":"Kuvveti bir artır ve ikiye böl",
                "+" or "-"=>"Terimleri ayrı ayrı işle ve birleştir",
                "*" when !a.A.Variable || !a.B.Variable=>"Sabit çarpanı dışarı al",
                "*" when !derivative && a.A==X && a.B==X=>"x çarpı x için kuvvet kuralı",
                "*"=>derivative?"Çarpım kuralı  u′v + uv′":"Kısmi integrasyon  uv − ∫v du",
                "/" when !a.B.Variable=>"Sabit böleni koru",
                "/"=>derivative?"Bölüm kuralı  (u′v − uv′) / v²":
                    a.B==new Node("+",N(1),Pow(X,N(2)))?"Arktanjantın türevini kullan":"Logaritma kuralını uygula",
                "^" when !a.A.Variable=>"Üstel fonksiyon kuralı",
                "^" when a.B.Variable=>"Logaritmik türev kuralı",
                "^" when !derivative && Eval(a.B)==-1=>"−1 kuvveti için logaritma kullan",
                "^" or "sqrt" or "cbrt" or "root"=>derivative?"Kuvvet kuralını uygula":"Kuvveti bir artır, yeni kuvvete böl",
                "sin" or "cos" or "tan" or "cot"=>"Trigonometrik kuralı uygula",
                "ln" or "log"=>derivative?"Logaritmanın türevini al":"Kısmi integrasyon uygula",
                "exp"=>"Üstel fonksiyon kuralı",
                "neg"=>"Eksi işaretini koru",_=>derivative?"Türev kuralını uygula":"İntegral kuralını uygula"};
            if(a.Op is "sin" or "cos" or "tan" or "exp" or "ln" or "sqrt" or "cbrt" or "^" && a.A.Variable && a.A!=X &&
               (a.Op!="^" || !a.B.Variable))
            {
                AddStep(derivative?"Zincir kuralı için iç türevi bul":"İç fonksiyon için değişken değiştir",
                    "u = "+Fmt(a.A)+" ,   u′ = "+Fmt(Differentiate(a.A)),derivative?"İçeride bir fonksiyon daha var. Dış fonksiyonun u’ya göre değişimini x’e çevirmek için u′ gerekir.":"İç ifadeye u adını ver. Burada u′ sabittir. du = u′ dx olduğundan dx yerine du/u′ yazabilirsin.");
                label=derivative?"Dış türevi iç türevle çarp":"İç fonksiyonun eğimine böl";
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
                AddStep("Noktayı türevde yerine koy","f′("+lower+") = "+Write(dx,lower)+" = "+solution.Text,
                    "Önce türevi aldık. Şimdi x yerine seçtiğin değeri koy. Sonuç, o noktadaki teğetin eğimidir.");
            }
            else AddStep("Sonuç","f′(x) = "+solution.Text,"Bu ifade her uygun x için anlık değişim hızını verir. Bir x değeri girerek o noktadaki eğimi bulabilirsin.");
        }
        else if(mode==CalcMode.Integral)
        {
            if(string.IsNullOrWhiteSpace(lower))
            {
                Walk(n);
                AddStep("İntegral sabitini ekle","F(x) = "+solution.Text,"Sabitin türevi sıfırdır. Bu yüzden tüm ilkel fonksiyonları göstermek için bir kez + C ekle. Kontrol için sonucu türet.");
            }
            else
            {
                double lo=Eval(Parse(lower)),hi=Eval(Parse(upper));
                try
                {
                    Node primitive=Primitive(n);
                    double a=Eval(primitive,lo),b=Eval(primitive,hi);
                    if(Math.Abs((b-a)-solution.Value!.Value)>1e-8*Math.Max(1,Math.Abs(b-a)))
                        throw new CalcException("Sayısal çözüm");
                    Walk(n);
                    AddStep("Üst sınırı yerine koy","F("+upper+") = "+Write(primitive,upper)+" = "+Format(b),"Önce üst sınırı ilkel fonksiyonda yerine koy. Temel teoreme göre bu değerden alt sınırdaki değeri çıkaracağız.");
                    AddStep("Alt sınırı yerine koy","F("+lower+") = "+Write(primitive,lower)+" = "+Format(a),"Aynı ilkel fonksiyonu bu kez alt sınırda hesapla. Her iki değerde aynı sabit olduğu için + C farkta yok olur.");
                    AddStep("Üst değerden alt değeri çıkar",Format(b)+" − ("+Format(a)+") ≈ "+solution.Text,"F(b) − F(a) işaretli alanı verir. x ekseninin altındaki kısımlar negatif katkı yapar. Sınırları değiştirirsen sonuç işaret değiştirir.");
                }
                catch(CalcException)
                {
                    steps.Clear();
                    double mid=lo+(hi-lo)/2;
                    AddStep("Uyarlamalı Simpson yöntemi","a = "+lower+" ,   b = "+upper,"Bu ifade için hazır bir ilkel fonksiyon bulamadık. Eğriyi küçük aralıklarda parabollerle yaklaştırarak sayısal sonuç elde edebiliriz.");
                    AddStep("Orta noktayı bul","m = (a+b)/2 = "+Format(mid),"Uç noktaların arasını iki eşit parçaya ayır. Önce yöntemi tek bir aralık üzerinde görelim.");
                    AddStep("Fonksiyonu örnekle","f(a) = "+Format(Eval(n,lo))+" ,   f(m) = "+Format(Eval(n,mid))+" ,   f(b) = "+Format(Eval(n,hi)),"Üç farklı nokta bir parabolü belirler. Eğrinin iki uçtaki ve ortadaki yüksekliğini hesapla.");
                    AddStep("Parabolün integralini al","S = (b−a)/6 · (f(a)+4f(m)+f(b))","Parabolü bu aralıkta integre edince ağırlıklar 1, 4, 1 olur. Orta noktanın değeri dört kat katkı yapar.");
                    double coarse=(hi-lo)/6*(Eval(n,lo)+4*Eval(n,mid)+Eval(n,hi));
                    if(double.IsFinite(coarse))AddStep("İlk yaklaşımı denetle","S ≈ "+Format(coarse),"Bu değer tek parabolle bulunan ilk tahmindir. Aralığı bölünce sonuç değişiyorsa daha ince parçalar gerekir.");
                    AddStep("Hatayı azaltmak için aralıkları böl ve topla","I ≈ "+solution.Text,"Her parçayı iki yarısının toplamıyla karşılaştır. Fark büyükse tekrar böl. Yeterince yakın sonuçları hata düzeltmesiyle topla.");
                }
            }
        }
        if(degrees && trig)steps.Insert(0,new("Dereceyi radyana dönüştür","θ rad = θ · π/180","Standart trigonometrik türev ve integral kuralları radyan içindir. Derece modunda açı dönüşümünü de hesaba kat."));
        return steps;
    }
}
