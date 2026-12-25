namespace Isoletta;

internal sealed partial class Calculation
{
    string Reason(Node n,bool d)
    {
        if(!n.Variable)return d
            ? Tr("x değişirken bu değer sabit kalır. Değişim hızı bu yüzden sıfırdır.","This value stays constant as x changes, so its rate of change is zero.")
            : Tr("Bir sabitle x’in çarpımının türevini alırsan aynı sabiti elde edersin.","Differentiating a constant times x gives back that same constant.");
        if(n.Op=="^" && !n.B.Variable)
        {
            double p=Eval(n.B);
            if(d && p==0)return Tr("Sıfırıncı kuvvet, tanımlı olduğu yerde 1’dir. Bir sabitin türevi sıfır olur.","The zeroth power is 1 where defined, and the derivative of a constant is zero.");
            if(!d && p==-1)return Tr("Kuvvet kuralı sıfıra bölmeye yol açar. Bunun yerine ln|u| fonksiyonunun türevinin 1/u olmasını kullan.","The power rule would divide by zero. Instead use that the derivative of ln|u| is 1/u.");
            string explanation=d
                ? Tr($"Üs {Format(p)}. Bu sayıyı çarpan yap ve üssü bir azalt. Yeni üs {Format(p-1)} olur.",$"The exponent is {Format(p)}. Bring it down as a factor and subtract one, giving {Format(p-1)}.")
                : Tr($"Türev üssü bir azaltır. Tersine gitmek için {Format(p)} yerine {Format(p+1)} yaz ve katsayıyı bu yeni üsse böl.",$"Differentiation lowers the exponent by one. To reverse it, raise {Format(p)} to {Format(p+1)} and divide by the new exponent.");
            return n.A==X?explanation:explanation+(d?Tr(" İç türevi de çarp."," Also multiply by the inner derivative."):Tr(" İç türev sabit olduğu için ona da böl."," Since the inner derivative is constant, divide by it too."));
        }
        if(n.Op=="^" && !n.A.Variable)
        {
            if(n.A==E)return d
                ? Tr("e tabanlı üstel fonksiyonun türevi yine kendisidir. Üssün türevi de çarpan olur.","The derivative of a base-e exponential is itself, multiplied by the derivative of the exponent.")
                : Tr("e tabanlı üstel fonksiyon değişmez. Üstteki doğrusal ifadenin eğimine bölerek zincir kuralını geri al.","The base-e exponential stays the same. Divide by the slope of the linear exponent to undo the chain rule.");
            return d
                ? Tr("Taban sabit. İfadeyi, tabanın doğal logaritmasıyla ve üssün türeviyle çarp.","The base is constant. Multiply the expression by the natural log of the base and the derivative of the exponent.")
                : Tr("Üstel ifadeyi tabanın doğal logaritmasına ve doğrusal üssün eğimine böl.","Divide the exponential expression by the natural log of the base and the slope of the linear exponent.");
        }
        string angle=!degrees?"":d?Tr(" Derece modunda ayrıca π/180 ile çarp."," In degree mode, also multiply by π/180."):Tr(" Derece modunda ayrıca 180/π ile çarp."," In degree mode, also multiply by 180/π.");
        return n.Op switch{
            "x"=>d?Tr("x bir birim arttığında fonksiyon da bir birim artar. Bu doğrunun eğimi 1’dir.","When x increases by one, the function increases by one. The slope of this line is 1."):
                Tr("x’in üssü 1’dir. Üssü 2 yap ve ikiye böl. Sonucun türevini aldığında baştaki 2 sadeleşir.","x has exponent 1. Raise it to 2 and divide by two; differentiating cancels the factor of 2."),
            "+" or "-"=>d?Tr("Her terimin değişim hızını buldun. Aradaki işareti koruyarak bu hızları birleştir.","You found each term's rate of change. Combine them with the same sign."):
                Tr("Terimlerin ilkel fonksiyonlarını aynı işaretle birleştir. Türev alarak kontrol edebilirsin.","Combine each term's antiderivative with the same sign. Differentiate to check."),
            "*" when !n.A.Variable || !n.B.Variable=>Tr("Sabit çarpan x’e bağlı olmadığı için onu koru. İşlemi yalnızca değişkenli kısma uygula.","Keep the constant factor because it does not depend on x. Apply the rule only to the variable part."),
            "*" when d=>Tr("Önce ilk çarpanın türevini al ve ikincisini koru. Ardından rollerini değiştir. İki terimi topla.","Differentiate the first factor and keep the second, then swap roles and add both terms."),
            "*" when n.A==X && n.B==X=>Tr("İki x çarpanı x² verir. Üssü 3 yapıp üçe bölünce türevi x² olan ifadeyi bulursun.","Two x factors give x². Raising the exponent to 3 and dividing by three yields an antiderivative of x²."),
            "*"=>Tr("Çarpım kuralını tersine uyguluyoruz. u ile v’yi çarp, sonra v du integralini çıkar.","We reverse the product rule: multiply u and v, then subtract the integral of v du."),
            "/" when !n.B.Variable=>Tr("Payda sabit kaldığı için yalnızca paya işlem yapıp sonucu aynı sayıya böl.","Since the denominator is constant, operate only on the numerator and keep dividing by that constant."),
            "/" when d=>Tr("Payın türevini paydayla çarp. Pay ile paydanın türevinin çarpımını çıkar ve paydanın karesine böl.","Multiply the numerator's derivative by the denominator, subtract the numerator times the denominator's derivative, and divide by the denominator squared."),
            "/" when n.B==new Node("+",N(1),Pow(X,N(2)))=>Tr("Radyan cinsinden arktanjantın türevi 1/(1+x²) olur. Paydaki sabit katsayıyı koru.","In radians, the derivative of arctangent is 1/(1+x²). Keep the constant factor in the numerator.")+
                (degrees?Tr(" DEG çıktısını π/180 ile radyana çevir."," Convert DEG output to radians with π/180."):""),
            "/"=>Tr("Payda doğrusal. Doğal logaritmanın türevini kullan ve paydanın sabit eğimine böl. Mutlak değer negatif girdileri de kapsar.","The denominator is linear. Use the natural log rule and divide by its constant slope. Absolute value covers negative inputs too."),
            "^"=>Tr("Taban ve üs birlikte değişiyor. Pozitif tabanda logaritma alarak üssü çarpan yap, çarpım kuralını uygula ve fonksiyonla çarp.","Both base and exponent vary. Take the logarithm on a positive base to turn the exponent into a factor, apply the product rule, and multiply by the function."),
            "sqrt" or "cbrt" or "root"=>d?Tr("Kökü kesirli kuvvet olarak düşün. Üssü öne al, bir azalt ve kökün içinin türeviyle çarp.","Treat the root as a fractional power. Bring the exponent down, subtract one, and multiply by the inner derivative."):
                Tr("Karekökün üssü 1/2, küp kökün üssü 1/3 olur. Üssü bir artır ve yeni üsse böl. İç eğimi de hesaba kat.","Square root has exponent 1/2 and cube root 1/3. Add one to the exponent, divide by the new exponent, and account for the inner slope."),
            "sin"=>(d?Tr("Sinüsün türevi kosinüstür. İç ifadenin türevini çarpan olarak koru.","The derivative of sine is cosine. Keep the inner derivative as a factor."):
                Tr("Kosinüsün türevi eksi sinüstür. Bu yüzden sinüsün ilkel fonksiyonunda kosinüsün önüne eksi koy.","The derivative of cosine is negative sine, so put a minus sign before cosine in sine's antiderivative."))+angle,
            "cos"=>(d?Tr("Kosinüsün türevi eksi sinüstür. Eksi işaretini koru ve iç türevle çarp.","The derivative of cosine is negative sine. Keep the minus sign and multiply by the inner derivative."):
                Tr("Sinüsün türevi kosinüstür. İç fonksiyon doğrusal ise sabit eğimine böl.","The derivative of sine is cosine. If the inner function is linear, divide by its constant slope."))+angle,
            "tan"=>(d?Tr("Tanjantı sinüs bölü kosinüs olarak yaz. Bölüm kuralı ve sin² + cos² = 1, payı sadeleştirir.","Write tangent as sine over cosine. The quotient rule and sin² + cos² = 1 simplify the numerator."):
                Tr("Tanjantı sinüs bölü kosinüs yaz. Paydanın türevi eksi sinüs olduğu için sonuç eksi logaritma içerir.","Write tangent as sine over cosine. Because the denominator's derivative is negative sine, the result has a negative logarithm."))+angle,
            "cot"=>Tr("Kotanjantı kosinüs bölü sinüs yaz. Bölüm kuralından payda sinüsün karesi, pay ise −1 gelir.","Write cotangent as cosine over sine. The quotient rule gives sine squared in the denominator and −1 in the numerator.")+angle,
            "asin" or "acos" or "atan"=>Tr("Ters fonksiyonun türevi, asıl fonksiyonun ilgili noktadaki türevinin tersidir. İç türevi de çarp.","The derivative of an inverse function is the reciprocal of the original derivative at the matching point. Multiply by the inner derivative.")+(degrees?Tr(" Sonucu dereceye çevir."," Convert the result to degrees."):""),
            "ln" or "log"=>d?Tr("İç türevi iç ifadeye böl.","Divide the inner derivative by the inner expression.")+(n.Op=="log"?Tr(" Onluk taban için ayrıca ln(10) ile böl."," For base 10, also divide by ln(10)."):Tr(" Girdi pozitif olmalı."," Input must be positive.")):
                Tr("ln(u) ile 1’i iki çarpan olarak al. Kısmi integrasyonda logaritmanın türevini almak u ile 1/u çarpımını sadeleştirir.","Treat ln(u) and 1 as two factors. In integration by parts, differentiating the log simplifies u times 1/u."),
            "exp"=>d?Tr("Üstel fonksiyon kendisini korur. Zincir kuralı gereği üssün türevini çarp.","The exponential function stays the same. By the chain rule, multiply by the derivative of the exponent."):
                Tr("Üstel fonksiyonu koru. Türevde ortaya çıkacak sabit iç eğimi bölerek dengele.","Keep the exponential function and divide by the constant inner slope that differentiation would introduce."),
            "abs"=>Tr("İç ifade pozitifken işaret korunur, negatifken ters döner. Sıfır olduğu yerlerde sağ ve sol türevi ayrıca kontrol et.","Where the inner expression is positive the sign stays; where negative it flips. Check left and right derivatives where it is zero."),
            "neg"=>Tr("Eksi işareti −1 ile çarpmak demektir. Bu çarpanı işlemin dışında tut.","A minus sign means multiplying by −1. Keep that factor outside the operation."),
            "%"=>Tr("Yüzde işlemi 100’e bölmek demektir. İşlemden sonra bu sabit böleni koru.","Percent means dividing by 100. Keep this constant divisor after the operation."),
            _=>Tr("Sonucu başlangıçtaki ifadeyle karşılaştır.","Compare the result with the starting expression.")};
    }
}
