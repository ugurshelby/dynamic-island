using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Isoletta;

// A continuous dwell is required. An explicit close blocks a new opening until the cursor leaves.
internal sealed class Dwell
{
    long? entered;
    bool blocked;
    public bool Pending => entered != null;
    public void Block(){entered=null;blocked=true;}
    public bool Ready(bool near,bool eligible,long now)
    {
        if (!near){entered=null;blocked=false;return false;}
        if (blocked || !eligible){entered=null;return false;}
        entered??=now;
        if (now-entered<180)return false;
        Block();
        return true;
    }
}

internal sealed partial class Sidebar
{
    [StructLayout(LayoutKind.Sequential)]
    struct ScreenPoint { public int X,Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out ScreenPoint position);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    readonly DispatcherTimer pointerTimer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(55)};
    // A resting pointer needs no close watch. The first movement brings the short interval back long before the edge is reached.
    static readonly TimeSpan Watching=TimeSpan.FromMilliseconds(55),Resting=TimeSpan.FromMilliseconds(165);
    long movedAt;
    readonly Dwell handleDwell=new();
    bool hoverEnabled=true;
    Page? temporaryPage;
    long? leftPanel;
    int lastCursorX, lastCursorY;
    bool lastCursorFree, hasCursor;

    void EnableProximity()
    {
        pointerTimer.Tick+=(_,_)=>CheckProximity();
        PreviewMouseDown+=(_,_)=>temporaryPage=null;
        PreviewKeyDown+=(_,_)=>temporaryPage=null;
        if(hoverEnabled)pointerTimer.Start();
    }

    void CheckProximity()
    {
        if (!hoverEnabled || !GetCursorPos(out var cursor)) return;
        long now=Environment.TickCount64;
        bool moved=!hasCursor || cursor.X!=lastCursorX || cursor.Y!=lastCursorY;
        if(moved)movedAt=now;
        var pace=now-movedAt<2000 || handleDwell.Pending || leftPanel!=null || temporaryPage!=null || island is {HoverPending:true}?Watching:Resting;
        if(pointerTimer.Interval!=pace)pointerTimer.Interval=pace;
        bool free = (GetAsyncKeyState(0x01) & 0x8000) == 0 && (GetAsyncKeyState(0x02) & 0x8000) == 0 &&
            (GetAsyncKeyState(0x04) & 0x8000) == 0 && Mouse.Captured == null;
        if (!moved && free == lastCursorFree &&
            !handleDwell.Pending && leftPanel == null && (island == null || !island.HoverPending))
            return;
        lastCursorX = cursor.X;
        lastCursorY = cursor.Y;
        lastCursorFree = free;
        hasCursor = true;
        var point=new Point(cursor.X,cursor.Y);
        island?.Approach(point,free,now);
        if (!IsVisible || temporaryPage==null && page is not (Page.Rail or Page.Handle))return;
        if (PresentationSource.FromVisual(stage) == null) return;
        ApproachSidebar(stage.PointFromScreen(point),free,now);
    }

    void ApproachSidebar(Point p,bool free,long now)
    {
        double fromEdge=right ? W-p.X : p.X;
        if(temporaryPage is Page start)
        {
            if (!free || (fromEdge>=-8 && fromEdge<=W+12 && p.Y>=33 && p.Y<=H-33))
                leftPanel=null;
            else if (now-(leftPanel??=now)>=600)
                ShowPage(start,fromHover:true);
            return;
        }
        bool near=fromEdge>=-1 && (page==Page.Handle ?
            fromEdge<=27 && Math.Abs(p.Y-H/2)<=55 :
            fromEdge<=73 && p.Y>=86 && p.Y<=140);
        if (!handleDwell.Ready(near,free,now))return;
        temporaryPage=page;
        leftPanel=null;
        ShowPage(Page.Home,fromHover:true);
    }

    sealed partial class IslandWindow
    {
        readonly Dwell compactDwell=new();
        internal bool HoverPending => compactDwell.Pending;
        public void Approach(Point point,bool free,long now)
        {
            if(!IsVisible || hidden || disposed || PresentationSource.FromVisual(root) == null)return;
            ApproachIsland(root.PointFromScreen(point),free,now);
        }

        static bool IsCommand(System.Windows.DependencyObject node)
        {
            for(DependencyObject? item=node;item is System.Windows.Media.Visual;item=System.Windows.Media.VisualTreeHelper.GetParent(item))
                if(item is System.Windows.Controls.Button)return true;
            return false;
        }

        void ApproachIsland(Point p,bool free,long now)
        {
            Rect hot=capsule.Rect;
            hot.Inflate(7,8);
            bool near=hot.Contains(p);
            if(expanded)
            {
                if(near || !free || IsKeyboardFocusWithin || root.ContextMenu?.IsOpen==true) collapse.Stop();
                else if(!collapse.IsEnabled) collapse.Start();
                return;
            }
            bool control=near && !host.preview && root.InputHitTest(p) is System.Windows.DependencyObject element && IsCommand(element);
            if(compactDwell.Ready(near,free && !control && notice==null && root.ContextMenu?.IsOpen!=true,now))
                Expand("");
        }
    }
}
