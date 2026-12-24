namespace Kenar;

internal sealed partial class Calculation
{
    string Reason(Node n,bool d)
    {
        if(!n.Variable)return d?"x değişirken bu değer sabit kalır. Değişim hızı bu yüzden sıfırdır.":
            "Bir sabitle x’in çarpımını türetirsen aynı sabiti elde edersin.";
        if(n.Op=="^" && !n.B.Variable)
        {
            double p=Eval(n.B);
            if(d && p==0)return "Sıfırıncı kuvvet, tanımlı olduğu yerde 1’dir. Bir sabitin türevi sıfır olur.";
            if(!d && p==-1)return "Kuvvet kuralı sıfıra bölmeye yol açar. Bunun yerine ln|u| fonksiyonunun türevinin 1/u olmasını kullan.";
            string explanation=d?$"Üs {Format(p)}. Bu sayıyı çarpan yap ve üssü bir azalt. Yeni üs {Format(p-1)} olur.":
                $"Türev üssü bir azaltır. Tersine gitmek için {Format(p)} yerine {Format(p+1)} yaz ve katsayıyı bu yeni üsse böl.";
            return n.A==X?explanation:explanation+(d?" İç türevi de çarp.":" İç türev sabit olduğu için ona da böl.");
        }
        if(n.Op=="^" && !n.A.Variable)
        {
            if(n.A==E)return d?"e tabanlı üstel fonksiyonun türevi yine kendisidir. Üssün türevi de çarpan olur.":
                "e tabanlı üstel fonksiyon değişmez. Üstteki doğrusal ifadenin eğimine bölerek zincir kuralını geri al.";
            return d?"Taban sabit. İfadeyi, tabanın doğal logaritmasıyla ve üssün türeviyle çarp.":
                "Üstel ifadeyi tabanın doğal logaritmasına ve doğrusal üssün eğimine böl.";
        }
        string angle=!degrees?"":d?" Derece modunda ayrıca π/180 ile çarp.":" Derece modunda ayrıca 180/π ile çarp.";
        return n.Op switch{
            "x"=>d?"x bir birim arttığında fonksiyon da bir birim artar. Bu doğrunun eğimi 1’dir.":
                "x’in üssü 1’dir. Üssü 2 yap ve ikiye böl. Sonucun türevini aldığında baştaki 2 sadeleşir.",
            "+" or "-"=>d?"Her terimin değişim hızını buldun. Aradaki işareti koruyarak bu hızları birleştir.":
                "Terimlerin ilkel fonksiyonlarını aynı işaretle birleştir. Türev alarak kontrol edebilirsin.",
            "*" when !n.A.Variable || !n.B.Variable=>"Sabit çarpan x’e bağlı olmadığı için onu koru. İşlemi yalnızca değişkenli kısma uygula.",
            "*" when d=>"Önce ilk çarpanı türet ve ikincisini koru. Ardından rollerini değiştir. İki terimi topla.",
            "*" when n.A==X && n.B==X=>"İki x çarpanı x² verir. Üssü 3 yapıp üçe bölünce türevi x² olan ifadeyi bulursun.",
            "*"=>"Çarpım kuralını tersine uyguluyoruz. u ile v’yi çarp, sonra v du integralini çıkar.",
            "/" when !n.B.Variable=>"Payda sabit kaldığı için yalnızca paya işlem yapıp sonucu aynı sayıya böl.",
            "/" when d=>"Payın türevini paydayla çarp. Pay ile paydanın türevinin çarpımını çıkar ve paydanın karesine böl.",
            "/" when n.B==new Node("+",N(1),Pow(X,N(2)))=>"Radyan cinsinden arktanjantın türevi 1/(1+x²) olur. Paydaki sabit katsayıyı koru."+
                (degrees?" DEG çıktısını π/180 ile radyana çevir.":""),
            "/"=>"Payda doğrusal. Doğal logaritmanın türevini kullan ve paydanın sabit eğimine böl. Mutlak değer negatif girdileri de kapsar.",
            "^"=>"Taban ve üs birlikte değişiyor. Pozitif tabanda logaritma alarak üssü çarpan yap, çarpım kuralını uygula ve fonksiyonla çarp.",
            "sqrt" or "cbrt" or "root"=>d?"Kökü kesirli kuvvet olarak düşün. Üssü öne al, bir azalt ve kökün içinin türeviyle çarp.":
                "Karekökün üssü 1/2, küp kökün üssü 1/3 olur. Üssü bir artır ve yeni üsse böl. İç eğimi de hesaba kat.",
            "sin"=>(d?"Sinüsün türevi kosinüstür. İç ifadenin türevini çarpan olarak koru.":
                "Kosinüsün türevi eksi sinüstür. Bu yüzden sinüsün ilkel fonksiyonunda kosinüsün önüne eksi koy.")+angle,
            "cos"=>(d?"Kosinüsün türevi eksi sinüstür. Eksi işaretini koru ve iç türevle çarp.":
                "Sinüsün türevi kosinüstür. İç fonksiyon doğrusal ise sabit eğimine böl.")+angle,
            "tan"=>(d?"Tanjantı sinüs bölü kosinüs olarak yaz. Bölüm kuralı ve sin² + cos² = 1, payı sadeleştirir.":
                "Tanjantı sinüs bölü kosinüs yaz. Paydanın türevi eksi sinüs olduğu için sonuç eksi logaritma içerir.")+angle,
            "cot"=>"Kotanjantı kosinüs bölü sinüs yaz. Bölüm kuralından payda sinüsün karesi, pay ise −1 gelir."+angle,
            "asin" or "acos" or "atan"=>"Ters fonksiyonun türevi, asıl fonksiyonun ilgili noktadaki türevinin tersidir. İç türevi de çarp."+(degrees?" Sonucu dereceye çevir.":""),
            "ln" or "log"=>d?"İç türevi iç ifadeye böl."+(n.Op=="log"?" Onluk taban için ayrıca ln(10) ile böl.":" Girdi pozitif olmalı."):
                "ln(u) ile 1’i iki çarpan olarak al. Kısmi integrasyonda logaritmayı türetmek u ile 1/u çarpımını sadeleştirir.",
            "exp"=>d?"Üstel fonksiyon kendisini korur. Zincir kuralı gereği üssün türevini çarp.":
                "Üstel fonksiyonu koru. Türevde ortaya çıkacak sabit iç eğimi bölerek dengele.",
            "abs"=>"İç ifade pozitifken işaret korunur, negatifken ters döner. Sıfır olduğu yerlerde sağ ve sol türevi ayrıca kontrol et.",
            "neg"=>"Eksi işareti −1 ile çarpmak demektir. Bu çarpanı işlemin dışında tut.",
            "%"=>"Yüzde işlemi 100’e bölmek demektir. İşlemden sonra bu sabit böleni koru.",
            _=>"Sonucu başlangıçtaki ifadeyle karşılaştır."};
    }
}
