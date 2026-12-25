using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Isoletta;
internal sealed partial class Sidebar
{
    void CheckMotion(List<string> log)
    {
        static void Verify(bool condition,string name)
        {
            if(!condition)throw new InvalidOperationException("Motion · "+name);
        }
        bool old=Fx.Reduce;
        try
        {
            foreach(bool edge in new[]{false,true})
            {
                right=edge;
                double sign=edge?-1:1;
                ShowPage(Page.Home,false);
                // Step the actual WPF timelines without depending on dispatcher speed.
                AnimationClock Drive(DependencyProperty property,double from,double to)
                {
                    var clock=Fx.Tween(from,to,250,true).CreateClock();
                    shellScale.ApplyAnimationClock(property,clock);
                    clock.Controller!.Begin();
                    clock.Controller.Pause();
                    return clock;
                }
                var horizontal=Drive(ScaleTransform.ScaleXProperty,sign*18/W,sign);
                var vertical=Drive(ScaleTransform.ScaleYProperty,146/H,1);
                double last=0;
                foreach(int ms in new[]{0,24,64,120,200,251})
                {
                    foreach(var clock in new[]{horizontal,vertical})
                        clock.Controller!.SeekAlignedToLastTick(TimeSpan.FromMilliseconds(ms),TimeSeekOrigin.BeginTime);
                    ClipPages();
                    double visible=sign*shellScale.ScaleX*W;
                    Verify(pages.Clip.IsFrozen,"clip is fixed for each frame");
                    Verify(visible>=last && visible<=W+.01,"edge direction");
                    Verify(Math.Abs(pages.Clip.Bounds.Width-visible)<.05,"clip follows edge");
                    stage.Measure(new Size(W,H));
                    stage.Arrange(new Rect(0,0,W,H));stage.UpdateLayout();
                    var image=new RenderTargetBitmap((int)W,(int)H,96,96,PixelFormats.Pbgra32);
                    image.Render(stage);
                    var pixels=new byte[(int)W*(int)H*4];
                    image.CopyPixels(pixels,(int)W*4,0);
                    int origin=edge?(int)W-1:0;
                    Verify(pixels[((int)(H/2*W)+origin)*4+3]==255,"edge at "+ms);
                    for(int x=(int)Math.Ceiling(visible)+1;x<W;x++)
                        for(int y=0;y<H;y++)
                            Verify(pixels[(y*(int)W+origin+(int)sign*x)*4+3]==0,"content escaped");
                    last=visible;
                }
                Verify(Math.Abs(last-W)<.01,"shell settled");
                BackOne(false);Verify(page==Page.Rail,"first back");
                BackOne(false);Verify(page==Page.Handle,"second back");
            }
            Fx.Reduce=false;
            var meter=new TranslateTransform(12,0);
            Fx.To(meter,TranslateTransform.XProperty,4,160);
            Verify(meter.ReadLocalValue(TranslateTransform.XProperty) is 4d,"an animation ends on its own value");
            Fx.Reduce=true;
            var move=new TranslateTransform(12,0);
            Fx.To(move,TranslateTransform.XProperty,0,160);
            Fx.Fade(panel,1,160,.18);
            Verify(!move.HasAnimatedProperties && move.X==0 && panel.Opacity==1,"reduced motion");
            log.Add("Motion · 12 rendered frames, clipping on both edges, back navigation and reduced motion OK");
        }
        finally { Fx.Reduce=old; }
    }
}
