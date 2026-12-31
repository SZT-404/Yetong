using System.Windows.Automation;
using System.Threading;
using System.Windows.Threading;
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Animation;

partial class Signal {
    const int DefaultStrength=20;
    bool avoidPreview=true,previewClear;
    readonly PreviewState previewState=new PreviewState();

    // Only look at client geometry. No screenshots, filenames or document text.
    delegate bool ChildVisitor(IntPtr child,IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,ChildVisitor visitor,IntPtr arg);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr child,out RectI rect);
    internal static bool RightPane(int w,int h,double dpi,int left,int top,int right,int bottom){
        return left>=w*.22&&left<=w*.78&&right-left>=240*dpi&&Math.Abs(right-w)<=56*dpi
            &&top>=-4*dpi&&top<=h*.27&&bottom>=h*.72&&bottom<=h+4*dpi;
    }
    static bool HasRightPane(IntPtr host,RectI size,PointI origin,double dpi){
        bool found=false;
        EnumChildWindows(host,delegate(IntPtr child,IntPtr data){
            RectI rect;
            if(IsWindowVisible(child)&&GetWindowRect(child,out rect)&&
               RightPane(size.r,size.b,dpi,rect.l-origin.x,rect.t-origin.y,rect.r-origin.x,rect.b-origin.y))
                found=true;
            return !found;
        },IntPtr.Zero);
        return found;
    }
    // The main renderer can host both columns. Use a point only if its
    // native accessibility tree is unavailable.
    internal static bool ChatColumn(int w,int h,double dpi,int l,int t,int r,int b){
        return l>=-4*dpi&&l<=w*.39&&t>=-4*dpi&&t<=h*.23&&b>=h*.77&&b<=h+4*dpi
            &&r-l>=260*dpi&&r>=Math.Min(w*.34,480*dpi)&&w-r>=240*dpi;
    }
    // Only the single layout worker touches the cached viewport. Recheck
    // its bounds every tick and promptly rediscover replaced renderers.
    AutomationElement viewport;
    IntPtr viewportHost;
    int reuseLayout;
    internal static double ChatSampleX(int width,double dpi){
        // Stay past the navigation rail, inside the narrowest chat column.
        return Math.Min(width*.385,350*dpi);
    }
    internal static bool? ViewportBounds(int w,int h,double dpi,int l,int t,int r,int b){
        if(t<42*dpi||Math.Abs(b-h)>12*dpi||l< -4*dpi||l>w*.39||t>h*.23)return null;
        if(ChatColumn(w,h,dpi,l,t,r,b))return true;
        // A wide preview may itself extend from 37% to the right edge.
        // It is not evidence of a full-width chat.
        if(l>ChatSampleX(w,dpi))return null;
        return Math.Abs(r-w)<=12*dpi?(bool?)false:null;
    }
    static bool? ColumnBounds(Rect box,RectI size,PointI origin,double dpi){
        if(box.IsEmpty)return null;
        int l=(int)box.Left-origin.x,t=(int)box.Top-origin.y;
        int r=(int)box.Right-origin.x,b=(int)box.Bottom-origin.y;
        return ViewportBounds(size.r,size.b,dpi,l,t,r,b);
    }
    // A wide transparent overlay can cover the old screen probe. Bind to
    // the renderer of this window and inspect only its large layout boxes.
    // Do not enumerate the contents of a message, file or preview.
    static bool? FindColumn(AutomationElement root,RectI size,PointI origin,double dpi,
                            CacheRequest request,int depth,ref int budget,ref AutomationElement candidate){
        if(depth>24||budget<=0)return null;
        var walker=TreeWalker.RawViewWalker;

        for(var child=walker.GetFirstChild(root,request);child!=null&&budget>0;
            child=walker.GetNextSibling(child,request)){
            budget--;
            Rect box=child.Cached.BoundingRectangle;
            if(box.IsEmpty||box.Height<size.b*.7||box.Width<260*dpi||
               box.Left-origin.x>size.r*.39||box.Right-origin.x<Math.Min(size.r*.31,480*dpi))continue;
            bool? match=ColumnBounds(box,size,origin,dpi);
            if(match==true){candidate=child;return true;}
            if(match==false){
                candidate=child;
                // Check just the layout immediately inside a full-width
                // wrapper. A pane can open without replacing that wrapper.
                if(depth>=17)return false;
            }
            if(box.Top-origin.y>size.b*.23||box.Bottom-origin.y<size.b*.76)continue;
            bool? inside=FindColumn(child,size,origin,dpi,request,depth+1,ref budget,ref candidate);
            if(inside.HasValue)return inside;
            if(match.HasValue)return match;
        }
        return null;
    }
    bool? HostColumn(IntPtr host,RectI size,PointI origin,double dpi){
        var root=AutomationElement.FromHandle(host);
        var request=new CacheRequest();
        request.TreeFilter=Automation.RawViewCondition;
        request.Add(AutomationElement.BoundingRectangleProperty);
        int budget=52;
        AutomationElement candidate=null;
        bool? result=FindColumn(root,size,origin,dpi,request,0,ref budget,ref candidate);
        if(result.HasValue&&candidate!=null){
            viewport=candidate;viewportHost=host;reuseLayout=3;
        }
        return result;
    }

    bool? RendererPane(IntPtr host,RectI size,PointI origin,double dpi){
        if(viewportHost==host&&viewport!=null&&reuseLayout-- > 0){
            try{
                var pane=ColumnBounds(viewport.Current.BoundingRectangle,size,origin,dpi);
                if(pane.HasValue)return pane;
            }catch(ElementNotAvailableException){}catch(COMException){}catch(InvalidOperationException){}
        }
        viewport=null;
        try{
            bool? fromHost=HostColumn(host,size,origin,dpi);
            if(fromHost.HasValue)return fromHost;
        }catch(ElementNotAvailableException){}catch(COMException){}catch(InvalidOperationException){}catch(ArgumentException){}
        try{
            var p=new Point(origin.x+ChatSampleX(size.r,dpi),origin.y+size.b*.36);
            var node=AutomationElement.FromPoint(p);
            var walker=TreeWalker.RawViewWalker;
            AutomationElement candidate=null;
            bool? detected=null;
            for(int depth=0;node!=null&&depth<40;depth++){
                var info=node.Current;
                var handle=new IntPtr(info.NativeWindowHandle);
                if(handle==host){
                    viewport=candidate;viewportHost=host;reuseLayout=3;
                    return detected;
                }
                if(handle!=IntPtr.Zero&&GetAncestor(handle,2)!=host)return null;
                var match=ColumnBounds(info.BoundingRectangle,size,origin,dpi);
                if(match==true||(match==false&&!detected.HasValue)){candidate=node;detected=match;}
                node=walker.GetParent(node);
            }
        }catch(Exception){ /* a renderer can disappear during a layout update */ }
        return null;
    }
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
    internal sealed class PreviewState {
        internal bool clear;
        long unknown=-1;
        internal void Reset(){clear=false;unknown=-1;}
        internal bool Step(long now,bool? pane){
            // A full-width viewport is positive evidence of closure. Missing
            // geometry during a redraw is not, so keep the current state.
            if(pane.HasValue){unknown=-1;return clear=pane.Value;}
            if(clear){
                if(unknown<0)unknown=now;
                if(now-unknown>=650)Reset();
            }
            return clear;
        }
    }
    IntPtr previewHost;
    int layoutEpoch;
    bool checkingLayout;
    readonly DispatcherTimer previewTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(75)};
    void StartPreview(){
        previewTimer.Tick+=delegate{
            if(!disposed&&target&&!nativeOff&&!paused&&Opacity>0&&!inOpening&&!tracking&&!dragging&&
                avoidPreview&&lastHandle==GetForegroundWindow()){
                RectI r;PointI origin=new PointI();
                if(!GetClientRect(lastHandle,out r)||!ClientToScreen(lastHandle,ref origin))return;
                double dpi=GetDpiForWindow(lastHandle)/96.0;
                if(dpi>0&&r.r>=440*dpi&&r.b>=330*dpi)UpdatePreview(lastHandle,r,origin,dpi);
            }
        };
    }
    AnimationClock FadePreview(bool clear,bool immediate){
        if(previewClear==clear&&!immediate)return null;
        if(previewClear==clear&&!plane.HasAnimatedProperties)return null;
        previewClear=clear;
        previewTimer.Interval=TimeSpan.FromMilliseconds(clear?32:75);
        nextLayout=0;
        double start=plane.Opacity,goal=clear?0:1;
        plane.BeginAnimation(OpacityProperty,null);
        plane.Opacity=goal;
        if(!clear&&!immediate&&SystemParameters.ClientAreaAnimation&&Math.Abs(start-goal)>.001){
            var fade=new DoubleAnimation(start,goal,TimeSpan.FromMilliseconds(200)){
                EasingFunction=new PowerEase{Power=1.45,EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
            var clock=(AnimationClock)fade.CreateClock(true);
            plane.ApplyAnimationClock(OpacityProperty,clock);
            return clock;
        }
        return null;
    }
    void ApplyLayout(bool? pane){
        bool clear=previewState.Step(elapsed.ElapsedMilliseconds,pane);
        if(previewClear!=clear){FadePreview(clear,clear);SyncLights();}
    }
    long nextLayout;
    void UpdatePreview(IntPtr host,RectI size,PointI origin,double dpi){
        if(previewHost!=host||inOpening||!avoidPreview){
            layoutEpoch++;previewState.Reset();nextLayout=0;previewHost=host;
            FadePreview(false,true);
            if(inOpening||!avoidPreview){previewTimer.Stop();return;}
        }
        if(!previewTimer.IsEnabled)previewTimer.Start();
        if(tracking||dragging||GetForegroundWindow()!=host||elapsed.ElapsedMilliseconds<nextLayout)return;
        nextLayout=elapsed.ElapsedMilliseconds+(previewClear?20:45);
        if(HasRightPane(host,size,origin,dpi)){
            layoutEpoch++;ApplyLayout(true);return;
        }
        if(checkingLayout)return;
        checkingLayout=true;
        int epoch=layoutEpoch;
        // Never block the animation dispatcher on another process. Only one
        // layout request can be in flight, even when the host stops responding.
        ThreadPool.QueueUserWorkItem(delegate{
            bool? pane=null;
            try{pane=RendererPane(host,size,origin,dpi);}catch(Exception){viewport=null;}
            if(Dispatcher.HasShutdownStarted)return;
            Dispatcher.BeginInvoke(new Action(delegate{
                checkingLayout=false;
                if(disposed||epoch!=layoutEpoch||lastHandle!=host||GetForegroundWindow()!=host||
                   tracking||dragging||paused||nativeOff||!avoidPreview||inOpening)return;
                ApplyLayout(pane);
            }));
        });
    }
}