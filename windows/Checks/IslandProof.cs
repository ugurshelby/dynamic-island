using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Isoletta;
internal sealed partial class Sidebar
{
    sealed partial class IslandWindow
    {
        public void Verify(List<string> log)
        {
            void Expect(string expected)
            {
                if (layout!=expected)throw new InvalidOperationException($"Island expected {expected}, found {layout}");
                var picture=Snapshot();
                byte[] sample=new byte[4];
                picture.CopyPixels(new Int32Rect(MaxW,12,1,1),sample,4,0);
                if (sample[3]==0)throw new InvalidOperationException("Empty capsule");
                picture.CopyPixels(new Int32Rect(1,1,1,1),sample,4,0);
                if (sample[3]!=0)throw new InvalidOperationException("Opaque corner");
                foreach(FrameworkElement item in body!.Children)
                    if(Canvas.GetLeft(item)<0 || Canvas.GetLeft(item)+item.ActualWidth>body.Width+1 ||
                       Canvas.GetTop(item)<0 || Canvas.GetTop(item)+item.ActualHeight>body.Height+1)
                        throw new InvalidOperationException("Island overflow "+expected);
            }
            D.Sound=30;D.Brightness=75;
            Observe();Expect("rest");
            D.Sound=40;Observe();Expect("level");
            var liveLevel=body;
            D.Sound=52;Observe();
            if(liveLevel!=body || !body!.Children.OfType<TextBlock>().Any(v=>v.Text=="%52"))throw new Exception("Level persistence");
            Notify(new("wifi","Wi-Fi","Ağ",Wifi,Azure,Page.WifiList));
            Expect("level");
            D.Brightness=48;Observe();
            if(notice?.Kind!="light")throw new InvalidOperationException("Level coalescing");
            due=0;Expire();Expect("rest");
            D.HasMedia=D.Playing=true;D.Title="Deneme";
            Observe();Expect("message");due=0;Expire();Expect("song");
            host.ToggleFocus();Observe();Expect("countdown+song");
            Expand("focus");Expect("focus");
            var focusLive=body;
            var navigation=tabBar??throw new Exception("Missing navigation");
            host.deadline=host.deadline?.AddSeconds(-3);Draw();
            if(focusLive!=body)throw new Exception("Timer rebuilt");
            host.PauseFocus();
            if (host.paused==null || !host.Focusing) throw new InvalidOperationException("Focus pause");
            host.PauseFocus();
            if (host.paused!=null || !host.Focusing) throw new InvalidOperationException("Focus resume");
            Expand("media");Expect("media");
            D.Duration=48;D.Seekable=true;Draw();
            var mediaLive=body;D.Position+=1;Draw();
            if(mediaLive!=body)throw new Exception("Player rebuilt");
            var priorHeader=header;
            D.Title="Sonraki";D.Duration=60;D.Position=0;Draw();Expect("media");
            if(header==priorHeader || tabBar!=navigation ||
               !header!.Children.OfType<TextBlock>().Any(x=>x.Text==D.Title))throw new Exception("Track header");
            var stamp=DateTimeOffset.Now;
            if(!DeviceState.KeepSeek(true,true,4,false,stamp,stamp) ||
               !DeviceState.KeepSeek(true,true,3,true,stamp,stamp) ||
               DeviceState.KeepSeek(false,true,.2,false,stamp,stamp) ||
               DeviceState.KeepSeek(true,true,1,true,stamp.AddSeconds(1),stamp))
                throw new Exception("Deferred player position");
            int requested=0;
            var gap=new DeviceState{HasMedia=true,Title="Deneme",MediaChanged=()=>requested++};
            if(!gap.WaitingForPlayer() || requested!=1 || !gap.HasMedia || gap.Title!="Deneme")
                throw new Exception("Transient player disconnect");
            log.Add("Media · track swap, session gap, navigation, stale timestamp and seek acknowledgement OK");
            D.Duration=0;D.Seekable=false;D.Title="Deneme";Draw();
            Expand("quick");Expect("quick");
            if(tabBar!=navigation || tabMarker.X!=16 || lightHit?.IsHitTestVisible!=true)
                throw new Exception("Quick navigation or level input");
            var quick=body;D.Sound=62;Observe();
            if(body!=quick || pending!=null)throw new Exception("Quick controls rebuilt or stale level queued");
            log.Add("Motion · retained timer, player, quick controls and level widgets OK");
            Notify(new("battery","Pil","%10","low",Coral,Page.Power,Priority:4));
            Minimize();Expect("message");due=0;Expire();Expect("countdown+song");
            host.ToggleFocus();Observe();Expect("song");
            D.Playing=D.HasMedia=false;Observe();Expect("message");
            due=0;Expire();Expect("rest");
            host.ToggleFocus();Observe();
            for(int i=0;i<10;i++)ReceiveAlert(new("notice","Test",i.ToString(),"bell",Kit.White,Page.Home));
            if (silentCount!=10 || history.Count!=8 || history[0].Text!="9")throw new Exception("Focus notice buffer");
            Expect("countdown");host.ToggleFocus();Observe();Expect("message");
            Expand("alerts");Expect("alerts");ResetNotices();
            if (history.Count!=0)throw new Exception("History clear");
            // Private text that was cleared must not return from the queue.
            Expand("alerts");ReceiveAlert(new("notice","Test","gizli","bell",Kit.White,Page.Home,Priority:2));
            if (pending==null)throw new Exception("Alert not queued");
            Forget(history[0]);
            if (pending!=null || history.Count!=0)throw new Exception("Dismissed alert queued");
            ReceiveAlert(new("notice","Test","gizli","bell",Kit.White,Page.Home,Priority:2));Forget(null);
            if (pending!=null || history.Count!=0)throw new Exception("Cleared alert queued");
            pending=new("timer","Test","","done",Kit.White,Page.Focus,Priority:4);Forget(null);
            if (pending!=null)throw new Exception("Cleared timer queued");
            ReceiveAlert(new("notice","Test","gizli","bell",Kit.White,Page.Home,Priority:2));pending=new("summary","Test","","bell",Kit.White,Page.Home);Forget(history[0]);
            if (pending!=null)throw new Exception("Summary of a dismissed alert queued");
            Minimize();due=0;Expire();Expect("rest");
            // Read after focus and fullscreen, but it arrived during focus.
            var before=DateTimeOffset.Now;
            host.ToggleFocus();Observe();var inside=DateTimeOffset.Now;host.ToggleFocus();hidden=true;Observe();
            ReceiveAlert(new("notice","Test","1","bell",Kit.White,Page.Home),inside);
            if (silentCount!=1)throw new Exception("Late focus alert shown");
            if (!Keep(new("notice","Test","2","bell",Kit.White,Page.Home),before.AddMinutes(-1)))throw new Exception("Earlier alert hidden");
            Notify(new("usage","Claude","%10","gauge",Coral,Page.Usage,Priority:2),5000);
            if (pending?.Kind!="usage" || history[0].Kind!="usage" || silentCount!=1)throw new Exception("Limit warning lost in fullscreen");
            hidden=false;Expire();Expect("message");due=0;Expire();Observe();Expect("message");due=0;Expire();
            if (silentCount!=0)throw new Exception("Quiet summary");
            // The muted microphone stays visible while alerts wait.
            D.MicrophoneMuted=true;Observe();due=0;Expire();Expect("rest");
            if (history.Count==0 || !body!.Children.OfType<System.Windows.Controls.Button>().Any(b=>Equals(b.ToolTip,Tr("Mikrofonu aç","Unmute microphone"))))throw new Exception("Muted microphone hidden by alerts");
            D.MicrophoneMuted=lastMicrophone=null;ResetNotices();Observe();Expect("rest");
            log.Add("Island · cleared alerts, late focus alerts, limit warnings and muted microphone OK");
            log.Add("Island · quiet focus, bounded notification history and clearing OK");
            Expand("shelf");Expect("shelf");
            string folder=System.IO.Directory.CreateTempSubdirectory("Isoletta-check").FullName;
            try
            {
                var files=Enumerable.Range(0,Shelf.Limit+2).Select(i=>System.IO.Path.Combine(folder,$"{i} uzun bir dosya adı.txt")).ToArray();
                foreach(var file in files)File.WriteAllText(file,"");
                var kept=host.shelf;
                if(kept.Add([..files,"relative.txt",System.IO.Path.Combine(folder,"missing.txt")])!=2 || kept.Count!=Shelf.Limit)throw new Exception("Shelf limit");
                if(kept.Add([files[0].ToUpperInvariant()])!=0 || kept.Count!=Shelf.Limit || !kept.Items[0].Equals(files[0],StringComparison.OrdinalIgnoreCase))throw new Exception("Shelf duplicate");
                Draw();Expect("shelf");
                Minimize();due=0;Expire();Expect("rest");
                File.Delete(files[3]);kept.Prune();
                if(kept.Count!=Shelf.Limit-1 || !File.Exists(files[4]))throw new Exception("Shelf prune");
                kept.Clear();
                // The same events that Explorer raises, without moving the real pointer.
                DragDropEffects Drag(RoutedEvent kind,IDataObject data)
                {
                    var e=(DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs),System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance,null,
                        [data,DragDropKeyStates.LeftMouseButton,DragDropEffects.Copy|DragDropEffects.Move,root,new Point(40,10)],null)!;
                    e.RoutedEvent=kind;root.RaiseEvent(e);return e.Effects;
                }
                var dragged=new DataObject(DataFormats.FileDrop,new[]{files[4],files[5]});
                if(Drag(DragDrop.DragEnterEvent,new DataObject("text"))!=DragDropEffects.None || expanded)throw new Exception("Shelf takes only files");
                if(Drag(DragDrop.DragEnterEvent,dragged)!=DragDropEffects.Copy)throw new Exception("Shelf drag");
                Expect("shelf");
                if(Drag(DragDrop.DropEvent,dragged)!=DragDropEffects.Copy || kept.Count!=2 || !File.Exists(files[4]))throw new Exception("Shelf drop");
                Minimize();due=0;Expire();kept.Clear();Draw();Expect("rest");
            }
            finally { System.IO.Directory.Delete(folder,true); }
            D.MicrophoneMuted=false;Observe();Expect("rest");
            D.MicrophoneMuted=true;Observe();Expect("message");due=0;Expire();Expect("rest");
            D.MicrophoneMuted=null;Observe();Expect("rest");
            host.island=this;host.KeepAwake(true);Expect("message");due=0;Expire();Expect("rest");
            var battery=D.Battery;D.Battery=(20,false,false);host.CheckAwake();
            host.island=null;
            if(host.awake)throw new Exception("Keep awake on low battery");
            D.Battery=battery;due=0;Expire();ResetNotices();
            log.Add("Island · shelf limit, duplicates and missing files, microphone and keep awake OK");
            log.Add("Island · compact, media, focus, pause, controls, event priority, deferred alerts and return OK");
        }

        RenderTargetBitmap Snapshot()
        {
            root.Measure(new Size(MaxW,MaxH));
            root.Arrange(new Rect(0,0,MaxW,MaxH));
            root.UpdateLayout();
            var picture=new RenderTargetBitmap(MaxW*2,MaxH*2,192,192,PixelFormats.Pbgra32);
            picture.Render(root);
            return picture;
        }

        public void ExportShots(string folder)
        {
            void Shot(string name)=>Save(System.IO.Path.Combine(folder,name+".png"),Snapshot());
            D.Duration=245;D.Position=93;D.WifiOn=true;
            Expand("media");Shot("ada-media");
            host.deadline=DateTimeOffset.Now.AddSeconds(792);
            Expand("focus");Shot("ada-focus");
            Minimize();
            Notify(new("sound",Tr("Ses","Volume"),"","\uE767",Mint,Page.Volume,62));Shot("ada-level");
            Notify(new("notice",Tr("Takvim","Calendar"),Tr("Tasarım toplantısı · 14.45","Design review · 14:45"),"calendar",Kit.White,Page.Home));Shot("ada-alert");
            host.deadline=null;
            Expand("quick");Shot("ada-quick");
            Expand("shelf");Shot("ada-shelf-empty");
            string at=@"C:\Isoletta\";
            host.shelf.Sample(at+Tr("Sunum.pptx","Slides.pptx"),at+Tr("Bütçe.xlsx","Budget.xlsx"),at+Tr("Kapak.png","Cover.png"),at+Tr("Sözleşme.pdf","Contract.pdf"),at+Tr("Kayıt.mp3","Recording.mp3"),at+Tr("Notlar.txt","Notes.txt"),at+Tr("Arşiv.zip","Archive.zip"));
            Draw();Shot("ada-shelf");
            host.shelf.Clear();
        }

        public void Export()
        {
            D.Duration=245;D.Position=93;D.WifiOn=true;
            var visual=new DrawingVisual();
            using (var g=visual.RenderOpen())
            {
                g.DrawImage(Wallpaper(1736,1180,0),new Rect(0,0,868,590));
                void Place(int x,int y)
                {
                    g.DrawImage(Snapshot(),new Rect(x,y,MaxW,MaxH));
                }
                Minimize();Place(22,48);
                host.deadline=DateTimeOffset.Now.AddSeconds(792);
                Draw();Place(446,48);
                Expand("media");Place(22,128);
                Expand("focus");Place(446,146);
                Minimize();
                Notify(new("sound",Tr("Ses","Volume"),"","\uE767",Mint,Page.Volume,62));Place(22,384);
                Notify(new("light",Tr("Parlaklık","Brightness"),"",Sun,Amber,Page.Light,78));Place(446,384);
                Notify(new("bt",Tr("Kulaklık","Headphones"),Tr("Cihaz bağlandı","Device connected"),"headphones",Azure,Page.BluetoothList));Place(22,480);
                Notify(new("notice",Tr("Takvim","Calendar"),Tr("Tasarım toplantısı · 14.45","Design review · 14:45"),"calendar",Kit.White,Page.Home));Place(446,480);
                host.deadline=null;
            }
            var photo=new RenderTargetBitmap(1736,1180,192,192,PixelFormats.Pbgra32);
            photo.Render(visual);
            using var output=File.Create("Isoletta-Ada.png");
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(photo));
            png.Save(output);
        }
    }
}
