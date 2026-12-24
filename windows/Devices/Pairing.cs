using Windows.Devices.Enumeration;
using Windows.Foundation;
using Entry = Isoletta.NearbyDevices.Entry;
using Kind = Windows.Devices.Enumeration.DevicePairingKinds;
using static Isoletta.Kit;

namespace Isoletta;

internal sealed partial class Sidebar
{
    void DeviceDetail(Entry item)
    {
        bool active = item.Connected || links.Owns(item);
        if (active)
        {
            Confirm(item.Name,Tr("Etkin bağlantı kesilecek. Kayıtlı eşleştirme korunur. Cihaz yeniden bağlanabilir.","The active connection will end. Pairing is kept so the device can reconnect."),
                Tr("Bağlantıyı kes","Disconnect"),()=>RunOperation(item.Name,Tr("Bağlantı kesiliyor…","Disconnecting…"),token=>links.Disconnect(item,token)));
        }
        else if (item.Paired)
        {
            Confirm(item.Name,item.LowEnergy ? Tr("Bu cihazla Bluetooth LE bağlantısı açılsın mı?","Open a Bluetooth LE connection to this device?") :
                Tr("Cihazı açık ve yakın tut. Ses cihazları desteklenen sürücüyle yeniden bağlanabilir.","Keep the device on and nearby. Audio devices can reconnect with a supported driver."),
                Tr("Bağlan","Connect"),()=>RunOperation(item.Name,Tr("Bağlanılıyor…","Connecting…"),token=>links.Connect(item,token)));
        }
        else
        {
            Confirm(item.Name,Tr("Cihaz eşleştirme modunda olmalı. Yalnızca tanıdığın cihazların isteklerini onayla.","The device must be in pairing mode. Only accept requests from devices you know."),
                Tr("Eşleştir","Pair"),()=>RunOperation(item.Name,Tr("Eşleştirme isteği gönderiliyor…","Sending pairing request…"),token=>Pair(item,token)));
        }
    }

    async Task<string> Pair(Entry item,CancellationToken token)
    {
        var info=item.Info;
        if (info==null || !info.Pairing.CanPair) return Tr("Bu cihaz şu anda eşleştirmeye hazır değil.","This device is not ready to pair right now.");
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
                DevicePairingResultStatus.Paired => Tr("Eşleştirme tamamlandı.","Pairing complete."),
                DevicePairingResultStatus.AlreadyPaired => Tr("Cihaz zaten eşleşmiş.","Device is already paired."),
                DevicePairingResultStatus.AuthenticationFailure => Tr("Kod kabul edilmedi. Yeniden dene.","Code was not accepted. Try again."),
                DevicePairingResultStatus.PairingCanceled => Tr("Eşleştirme iptal edildi.","Pairing cancelled."),
                DevicePairingResultStatus.AuthenticationTimeout => Tr("Kodun süresi doldu.","Code timed out."),
                DevicePairingResultStatus.AccessDenied => Tr("Windows eşleştirme izni vermedi.","Windows denied pairing permission."),
                DevicePairingResultStatus.ConnectionRejected => Tr("Cihaz isteği reddetti.","Device rejected the request."),
                _ => Tr("Cihazı eşleştirme moduna al ve yeniden dene.","Put the device in pairing mode and try again.")
            };
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return Tr("Eşleştirme süresi doldu.","Pairing timed out.");
        }
        finally
        {
            custom.PairingRequested-=Handle;
            timer.Cancel();
        }
    }

    void DisplayCode(string name,string pin)
    {
        Detail(name,Tr("Bu kodu diğer cihaza gir. Klavyede yazdıktan sonra Enter’a bas.","Enter this code on the other device. Press Enter after typing it on a keyboard."));
        content.At(Label(pin,32,White,true),5,153);
        Secondary(Tr("Vazgeç","Cancel"),LeaveDiscovery);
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
            Detail(name,Tr("Cihazın yanıtı bekleniyor…","Waiting for the device to respond…"));
        }
        if (kind==Kind.ProvidePin)
            Secret(name,Tr("Cihazın PIN kodunu gir.","Enter the device PIN."),Tr("Eşleştir","Pair"),Submit);
        else if (kind==Kind.ConfirmPinMatch && !string.IsNullOrWhiteSpace(pin))
        {
            Confirm(name,Tr("Diğer cihazda aynı kodu görüyor musun?","Do you see the same code on the other device?"),Tr("Kodlar aynı","Codes match"),()=>Submit(""));
            content.At(Label(pin,32,White,true),5,153);
        }
        else if (kind==Kind.ConfirmOnly)
            Confirm(name,Tr("Bu cihazla eşleştirmeyi onaylıyor musun?","Confirm pairing with this device?"),Tr("Onayla","Confirm"),()=>Submit(""));
        else answer.TrySetResult(null);
        try { return await answer.Task; }
        finally { if (pendingAnswer==answer) pendingAnswer=null; }
    }
}
