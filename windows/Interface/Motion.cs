using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static Isoletta.Kit;

namespace Isoletta;

// A single set of timings for both windows. Every retarget starts from the
// presented value, with the destination stored as the non-animated base.
internal static class Fx
{
    internal static bool Reduce;
    internal static bool Enabled=>!Reduce && SystemParameters.ClientAreaAnimation;
    internal static bool Pointer=>Enabled && InputManager.Current.MostRecentInputDevice is not KeyboardDevice;
    internal static KeySpline Drawer=>new(.32,.72,0,1);
    internal static KeySpline Out=>new(.23,1,.32,1);

    internal static DoubleAnimationUsingKeyFrames Tween(double from,double to,int ms,bool drawer=false)
    {
        var a=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
        a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,TimeSpan.Zero));
        a.KeyFrames.Add(new SplineDoubleKeyFrame(to,TimeSpan.FromMilliseconds(ms),drawer?Drawer:Out));
        return a;
    }

    internal static void To(Animatable target,DependencyProperty property,double end,int ms,bool drawer=false,double? start=null)
    {
        double from=start??(double)target.GetValue(property);
        // A clip or transform shows its local value when the clock stops. SetCurrentValue does not
        // change that value, so the last frame would jump to the property's default.
        target.SetValue(property,end);
        target.BeginAnimation(property,ms>0 && Enabled && Math.Abs(end-from)>.0001?Tween(from,end,ms,drawer):null);
    }

    internal static void Fade(UIElement el,double end,int ms,double? start=null)
    {
        double from=start??el.Opacity;
        el.Opacity=end;
        el.BeginAnimation(UIElement.OpacityProperty,ms>0 && Enabled && Math.Abs(end-from)>.001?Tween(from,end,ms):null);
    }

    internal static void Enter(FrameworkElement el,double dx,double dy,int ms=160)
    {
        if(!Enabled)return;
        var move=new TranslateTransform();
        el.RenderTransform=move;
        To(move,TranslateTransform.XProperty,0,ms,start:dx);
        To(move,TranslateTransform.YProperty,0,ms,start:dy);
        Fade(el,1,Math.Min(150,ms),.18);
    }

    internal static void Popup(FrameworkElement popup,UIElement? anchor,int ms)
    {
        if(!Pointer || !popup.IsVisible)return;
        Point at=Mouse.GetPosition(popup);
        if(anchor!=null && PresentationSource.FromVisual(anchor)!=null && PresentationSource.FromVisual(popup)!=null)
            at=popup.PointFromScreen(anchor.PointToScreen(new Point(anchor.RenderSize.Width/2,anchor.RenderSize.Height/2)));
        var scale=new ScaleTransform(1,1,Math.Clamp(at.X,0,popup.ActualWidth),Math.Clamp(at.Y,0,popup.ActualHeight));
        popup.RenderTransform=scale;
        To(scale,ScaleTransform.ScaleXProperty,1,ms,start:.97);
        To(scale,ScaleTransform.ScaleYProperty,1,ms,start:.97);
        Fade(popup,1,ms,.2);
    }
}

// Animate the template inside the button. Its hit area and mouse capture stay fixed.
internal sealed class FeedbackButton : Button
{
    ScaleTransform? scale;
    Border? hover;
    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if(VisualTreeHelper.GetChildrenCount(this)==0 || VisualTreeHelper.GetChild(this,0) is not FrameworkElement face)return;
        face.RenderTransformOrigin=new Point(.5,.5);
        face.RenderTransform=scale=new ScaleTransform();
        hover=GetTemplateChild("hover") as Border;
        Refresh(false);
    }
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if(e.Property==IsPressedProperty || e.Property==IsMouseOverProperty || e.Property==IsEnabledProperty)
            Refresh(IsLoaded && Fx.Pointer);
    }
    void Refresh(bool animate)
    {
        if(scale==null || hover==null)return;
        bool down=IsEnabled && IsPressed;
        bool over=IsEnabled && IsMouseOver && !IsStylusOver && !AreAnyTouchesOver;
        int ms=animate?down?100:150:0;
        double size=down && animate?(Width>100 ? .985 : .97):1;
        Fx.To(scale,ScaleTransform.ScaleXProperty,size,ms);
        Fx.To(scale,ScaleTransform.ScaleYProperty,size,ms);
        Fx.Fade(hover,down || over?1:0,ms);
    }
}

internal sealed partial class Sidebar
{
    readonly Canvas pages=Surface(W,H);

    void ClipPages(bool settled=false)
    {
        // The content is cut to the shell, so invisible pixels never intercept a click.
        // WPF does not redraw a clip whose own transform is animated: the panel then opens
        // black, cut to the size it started from. Every frame gets a fixed clip instead.
        var place=settled?new ScaleTransform(right?-1:1,1).Value:shellScale.Value;
        place.Translate(Canvas.GetLeft(shape),Canvas.GetTop(shape));
        var mask=shape.Data.Clone();
        mask.Transform=new MatrixTransform(place);
        mask.Freeze();
        pages.Clip=mask;
    }

    long clipUntil;
    void FollowShell(int duration)
    {
        clipUntil=Environment.TickCount64+duration+100;
        CompositionTarget.Rendering-=ClipFrame;
        CompositionTarget.Rendering+=ClipFrame;
    }
    void ClipFrame(object? sender,EventArgs e)
    {
        // The last clip is the full shell, even when a busy computer starts the animation late.
        bool settled=Environment.TickCount64>=clipUntil;
        if(settled)CompositionTarget.Rendering-=ClipFrame;
        ClipPages(settled);
    }

    void BackOne(bool animated)
    {
        if(page==Page.Calculator)
        {
            if(graphSheet!=null){CloseGraphSheet();return;}
            if(study!=Study.Keys){StudyView(Study.Keys);return;}
        }
        if(IsDiscovering){LeaveDiscovery();return;}
        if(usageTool!=null){usageTool=null;ShowPage(Page.Usage,animated);return;}
        ShowPage(page switch{
            Page.Home=>Page.Rail,Page.Rail=>Page.Handle,
            Page.Handle or Page.Volume or Page.Light=>Page.Rail,
            Page.IslandSettings=>Page.Settings,_=>Page.Home
        },animated);
    }

    void AnimatePage(Page prev,double oldWidth,double oldHeight,double width,double height)
    {
        double side=right?-1:1;
        bool resize=Math.Abs(oldWidth-width)>.5 || Math.Abs(oldHeight-height)>.5;
        bool opening=width>oldWidth;
        int duration=opening?250:200;
        if(resize)
        {
            Fx.To(shellScale,ScaleTransform.ScaleXProperty,side,duration,true,side*oldWidth/width);
            Fx.To(shellScale,ScaleTransform.ScaleYProperty,1,duration,true,oldHeight/height);
            FollowShell(duration);
        }
        bool returning=page==Page.Home || page==Page.Settings && prev==Page.IslandSettings;
        double offset=resize?(opening?-12:6):returning?-10:12;
        Fx.Enter(panel,side*offset,0,resize?180:160);
    }
}
