using Windows.Devices.Enumeration;
using Windows.Foundation;
using Entry = Kenar.NearbyDevices.Entry;
using Kind = Windows.Devices.Enumeration.DevicePairingKinds;
using static Kenar.Kit;

namespace Kenar;

internal sealed partial class Sidebar
{
    void DeviceDetail(Entry item)
    {
        bool active = item.Connected || links.Owns(item);
        if (active)
        {
            Confirm(item.Name,"Etkin bağlantı kesilecek. Kayıtlı eşleştirme korunur. Cihaz yeniden bağlanabilir.",
                "Bağlantıyı kes",()=>RunOperation(item.Name,"Bağlantı kesiliyor…",token=>links.Disconnect(item,token)));
        }
        else if (item.Paired)
        {
            Confirm(item.Name,item.LowEnergy ? "Bu cihazla Bluetooth LE bağlantısı açılsın mı?" :
                "Cihazı açık ve yakın tut. Ses cihazları desteklenen sürücüyle yeniden bağlanabilir.",
                "Bağlan",()=>RunOperation(item.Name,"Bağlanılıyor…",token=>links.Connect(item,token)));
        }
        else
        {
            Confirm(item.Name,"Cihaz eşleştirme modunda olmalı. Yalnızca tanıdığın cihazların isteklerini onayla.",
                "Eşleştir",()=>RunOperation(item.Name,"Eşleştirme isteği gönderiliyor…",token=>Pair(item,token)));
        }
    }

    async Task<string> Pair(Entry item,CancellationToken token)
    {
        var info=item.Info;
        if (info==null || !info.Pairing.CanPair) return "Bu cihaz şu anda eşleştirmeye hazır değil.";
        var custom=info.Pairing.Custom;
        using var timer=CancellationTokenSource.CreateLinkedTokenSource(token);
        timer.CancelAfter(TimeSpan.FromSeconds(75));
        var stop=timer.Token;
        async void Handle(DeviceInformationCustomPairing sender,DevicePairingRequestedEventArgs request)
        {
            var deferred=request.GetDeferral();
            var kind=request.PairingKind;
            var pin=request.Pin;
            try
            {
                if (stop.IsCancellationRequested) return;
                if (kind==Kind.DisplayPin)
                {
                    await Dispatcher.InvokeAsync(()=>{
                        if (!stop.IsCancellationRequested) DisplayCode(item.Name,pin);
                    });
                    if (!stop.IsCancellationRequested) request.Accept();
                    return;
                }
                var reply=await Dispatcher.InvokeAsync(()=>AskToPair(item.Name,kind,pin,stop)).Task.Unwrap();
                if (stop.IsCancellationRequested || reply==null) return;
                if (kind==Kind.ProvidePin) request.Accept(reply);
                else request.Accept();
            }
            catch (Exception) { /* No acceptance on cancellation or timeout. */ }
            finally { deferred.Complete(); }
        }

        custom.PairingRequested+=Handle;
        try
        {
            const Kind accepted=Kind.ConfirmOnly|Kind.ProvidePin|Kind.DisplayPin|Kind.ConfirmPinMatch;
            var result=await custom.PairAsync(accepted).AsTask(stop);
            return result.Status switch
            {
                DevicePairingResultStatus.Paired => "Eşleştirme tamamlandı.",
                DevicePairingResultStatus.AlreadyPaired => "Cihaz zaten eşleşmiş.",
                DevicePairingResultStatus.AuthenticationFailure => "Kod kabul edilmedi. Yeniden dene.",
                DevicePairingResultStatus.PairingCanceled => "Eşleştirme iptal edildi.",
                DevicePairingResultStatus.AuthenticationTimeout => "Kodun süresi doldu.",
                DevicePairingResultStatus.AccessDenied => "Windows eşleştirme izni vermedi.",
                DevicePairingResultStatus.ConnectionRejected => "Cihaz isteği reddetti.",
                _ => "Cihazı eşleştirme moduna al ve yeniden dene."
            };
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return "Eşleştirme süresi doldu.";
        }
        finally
        {
            custom.PairingRequested-=Handle;
            timer.Cancel();
        }
    }

    void DisplayCode(string name,string pin)
    {
        Detail(name,"Bu kodu diğer cihaza gir. Klavyede yazdıktan sonra Enter’a bas.");
        content.At(Label(pin,32,White,true),5,153);
        Secondary("Vazgeç",LeaveDiscovery);
    }

    async Task<string?> AskToPair(string name,Kind kind,string pin,CancellationToken token)
    {
        if (token.IsCancellationRequested) return null;
        var answer=new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        pendingAnswer=answer;
        using var register=token.Register(()=>answer.TrySetResult(null));
        void Submit(string value)
        {
            if (!answer.TrySetResult(value)) return;
            Detail(name,"Cihazın yanıtı bekleniyor…");
        }
        if (kind==Kind.ProvidePin)
            Secret(name,"Cihazın PIN kodunu gir.","Eşleştir",Submit);
        else if (kind==Kind.ConfirmPinMatch && !string.IsNullOrWhiteSpace(pin))
        {
            Confirm(name,"Diğer cihazda aynı kodu görüyor musun?","Kodlar aynı",()=>Submit(""));
            content.At(Label(pin,32,White,true),5,153);
        }
        else if (kind==Kind.ConfirmOnly)
            Confirm(name,"Bu cihazla eşleştirmeyi onaylıyor musun?","Onayla",()=>Submit(""));
        else answer.TrySetResult(null);
        try { return await answer.Task; }
        finally { if (pendingAnswer==answer) pendingAnswer=null; }
    }
}
