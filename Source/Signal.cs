using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;


partial class Signal : Window {
    [StructLayout(LayoutKind.Sequential)] struct RectI { public int l,t,r,b; }
    [StructLayout(LayoutKind.Sequential)] struct PointI { public int x,y; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out RectI r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref PointI p);

    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int val);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    static readonly string root=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string prefs=Path.Combine(root,"preferences.txt");
    static BitmapImage Load(string name) {
        var b=new BitmapImage(); b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;
        b.UriSource=new Uri(Path.Combine(root,"Art",name+".png")); b.EndInit();b.Freeze();return b;
    }
    static bool Client(IntPtr win){
        uint id;GetWindowThreadProcessId(win,out id);
        try{using(Process p=Process.GetProcessById((int)id)){
          return String.Equals(p.ProcessName,"ChatGPT",StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(p.ProcessName,"Codex",StringComparison.OrdinalIgnoreCase);
        }}catch{return false;}
    }
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr handle,uint relation);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder buffer,int length);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,uint key,out int value,int size);
    IntPtr previousFocus,chat;
    bool focusClient,focusShell;
    string focusClass="";
    [StructLayout(LayoutKind.Sequential)]
    struct GuiState {
        public int size,flags;
        public IntPtr active,focus,capture,menuOwner,moveSize,caret;
        public RectI caretRect;
    }
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint tid,ref GuiState state);
    static bool MenuTracking(){
        var info=new GuiState{size=Marshal.SizeOf(typeof(GuiState))};
        // GUI_INMENUMODE | GUI_SYSTEMMENUMODE | GUI_POPUPMENUMODE
        return GetGUIThreadInfo(0,ref info)&&(info.flags&0x1c)!=0;
    }
    static string ClassOf(IntPtr h){
        var cls=new System.Text.StringBuilder(128);
        GetClassName(h,cls,cls.Capacity);
        return cls.ToString();
    }
    static bool TaskbarSurface(string cls){
        switch(cls){
            case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd": case "NotifyIconOverflowWindow":
            case "TopLevelWindowForOverflowXamlIsland": case "TaskListThumbnailWnd":
            case "XamlExplorerHostIslandWindow": case "Windows.UI.Core.CoreWindow.Taskbar":
                return true;
        }
        return false;
    }
    static bool ShellHost(IntPtr h){
        uint pid;GetWindowThreadProcessId(h,out pid);
        try{using(var proc=Process.GetProcessById((int)pid)){
            switch(proc.ProcessName){
                case "StartMenuExperienceHost":case "SearchHost":case "SearchApp":
                case "ShellExperienceHost":case "ShellHost":case "TextInputHost":
                case "Yetong":return true;
            }
        }}catch{}
        return false;
    }
    // Treat a focus change as an app switch only for a visible, independent
    // main window. A tray handler can focus an invisible proxy, its owner,
    // a native menu, or a custom popup without ever focusing the taskbar.
    internal static bool MainSurface(int style,int ex,bool owned,bool menu,int width,int height){
        const int Visible=0x10000000,Child=0x40000000,Caption=0xc00000,Resizable=0x40000;
        const int Tool=0x80,App=0x40000,NoActivate=0x08000000,Topmost=8;
        if(menu||owned||(style&(Visible|Child))!=Visible||(ex&(Tool|NoActivate))!=0)return false;
        if(width<80||height<60)return false;
        if((style&Caption)==Caption)return true;
        if(width<330||height<215)return false;
        if((ex&Topmost)!=0&&(ex&App)==0)return false;
        return (ex&App)!=0||(style&Resizable)!=0||(width>=600&&height>=400);
    }
    static bool Displayed(IntPtr h){
        if(h==IntPtr.Zero||!IsWindowVisible(h)||IsIconic(h))return false;
        int cloaked;
        return DwmGetWindowAttribute(h,14,out cloaked,4)!=0||cloaked==0;
    }
    bool ForegroundIsMain(IntPtr h){
        if(h==IntPtr.Zero||focusShell||focusClass=="#32768"||focusClass=="#32770")return false;
        if(focusClient&&focusClass!="Chrome_WidgetWin_1")return false;
        RectI r;
        if(!Displayed(h)||!GetClientRect(h,out r))return false;
        double dpi=Math.Max(1,GetDpiForWindow(h)/96.0);
        return MainSurface(GetWindowLong(h,-16),GetWindowLong(h,-20),GetWindow(h,4)!=IntPtr.Zero,
                           MenuTracking(),(int)(r.r/dpi),(int)(r.b/dpi));
    }
    IntPtr ResolveTarget(IntPtr focus){
        if(focus!=previousFocus){
            previousFocus=focus;
            focusClass=focus==IntPtr.Zero?"":ClassOf(focus);
            focusClient=focus!=IntPtr.Zero&&Client(focus);
            focusShell=focus!=IntPtr.Zero&&(TaskbarSurface(focusClass)||ShellHost(focus));
        }
        if(focusClass=="Progman"||focusClass=="WorkerW"){
            chat=IntPtr.Zero;return IntPtr.Zero;
        }
        if(focus!=chat){
            // Reevaluate even if HWND is unchanged: a menu can close and its
            // initially hidden proxy can become a normal application window.
            if(ForegroundIsMain(focus)){
                chat=focusClient?focus:IntPtr.Zero;
            }
        }
        if(!Displayed(chat))return IntPtr.Zero;
        if(chat!=focus&&!Client(chat)){chat=IntPtr.Zero;return IntPtr.Zero;}
        return chat;
    }
    void StackAbove(IntPtr host){
        IntPtr above=GetWindow(host,3);
        if(above==win)return;
        if(above!=IntPtr.Zero&&(GetWindowLong(above,-20)&8)!=0)above=IntPtr.Zero;
        SetWindowPos(win,above,0,0,0,0,0x13);
    }
    readonly DispatcherTimer timer=new DispatcherTimer();
    readonly Canvas plane=new Canvas{ClipToBounds=true};
    readonly Grid picture=new Grid();
    readonly Image dress=new Image{Stretch=Stretch.Fill,IsHitTestVisible=false};
    readonly BitmapImage source=Load("Signal"),shifted=Load("Shift");
    bool shift=true,quiet=true;
    readonly Image[] eyes=new Image[2];
    readonly Image jewel=new Image{Stretch=Stretch.Fill};
    readonly Image scene=new Image();
    IntPtr win,lastHandle;
    bool target,paused,highlight=true;
    int strength=DefaultStrength,placement=1;
    int size=1;
    int prevX=int.MinValue,prevY,prevW,prevH;

    // Observe window position notifications out of process on the WPF UI thread.
    const uint ForegroundChanged=3, MoveStart=10, MoveEnd=11, Location=0x800B;
    delegate void EventCallback(IntPtr hook,uint evt,IntPtr hwnd,int obj,int child,uint tid,uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint a,uint b,IntPtr mod,EventCallback callback,uint pid,uint tid,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    readonly EventCallback dispatch;
    IntPtr foregroundHook,locationHook,motionHook;
    IntPtr probe;
    int probeMoves;
    bool disposed,tracking,rendering;
    static void Release(ref IntPtr hook){
        if(hook!=IntPtr.Zero){UnhookWinEvent(hook);hook=IntPtr.Zero;}
    }
    void UseFrames(bool enabled){
        if(enabled==rendering)return;
        rendering=enabled;
        if(enabled)CompositionTarget.Rendering+=Frame;
        else CompositionTarget.Rendering-=Frame;
    }
    void Frame(object sender,EventArgs e){Update();}
    void Observe(IntPtr hwnd){
        Release(ref locationHook);Release(ref motionHook);
        tracking=false;
        lastHandle=hwnd;
        target=hwnd!=IntPtr.Zero&&(hwnd==probe||Client(hwnd));
        if(target){
            uint pid;uint tid=GetWindowThreadProcessId(hwnd,out pid);
            if(tid!=0&&pid!=0){
                locationHook=SetWinEventHook(Location,Location,IntPtr.Zero,dispatch,pid,tid,0);
                motionHook=SetWinEventHook(MoveStart,MoveEnd,IntPtr.Zero,dispatch,pid,tid,0);
            }
        }
        UseFrames(target&&!paused&&locationHook==IntPtr.Zero);
    }
    void OnNativeEvent(IntPtr hook,uint evt,IntPtr hwnd,int obj,int child,uint tid,uint time){
        if(disposed||win==IntPtr.Zero)return;
        if(evt==ForegroundChanged){Update();return;}
        if(hwnd!=lastHandle||hwnd==IntPtr.Zero)return;
        if(evt==Location){
            if(obj!=0||child!=0)return;
            Update();return;
        }
        if(evt==MoveStart||evt==MoveEnd){
            tracking=evt==MoveStart;
            UseFrames(target&&!paused&&(tracking||locationHook==IntPtr.Zero));
            Update();
        }
    }
    // Track the last real desktop window, not the tray helper or renderer processes.
    // WS_VISIBLE stays set for minimized windows and windows behind other apps.
    internal sealed class WindowLifetime {
        delegate bool VisitWindow(IntPtr hwnd,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(VisitWindow callback,IntPtr data);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,uint command);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int length);
        const int ToolWindow=0x80;
        const uint Owner=4;
        readonly Func<IntPtr,bool> matches;
        readonly System.Text.StringBuilder name=new System.Text.StringBuilder(64);
        IntPtr known;
        uint pid;
        long nextCheck,deadline=60000;
        internal bool Seen { get; private set; }
        internal IntPtr Current { get {return known;} }
        internal WindowLifetime(){matches=IsChatWindow;}
        internal WindowLifetime(Func<IntPtr,bool> match){matches=match;}
        bool IsChatWindow(IntPtr hwnd){
            if(GetClassName(hwnd,name,name.Capacity)==0 || name.ToString()!="Chrome_WidgetWin_1")return false;
            return Client(hwnd);
        }
        static bool Present(IntPtr hwnd){
            return IsWindowVisible(hwnd) && (GetWindowLong(hwnd,-20)&ToolWindow)==0 &&
                   GetWindow(hwnd,Owner)==IntPtr.Zero;
        }
        bool Find(IntPtr hwnd,IntPtr data){
            if(!Present(hwnd)||!matches(hwnd))return true;
            if(GetWindowThreadProcessId(hwnd,out pid)==0)return true;
            known=hwnd;
            return false;
        }
        internal bool HasWindow(){
            uint live;
            if(known!=IntPtr.Zero && Present(known) &&
               GetWindowThreadProcessId(known,out live)!=0 && live==pid)return true;
            known=IntPtr.Zero;
            EnumWindows(Find,IntPtr.Zero);
            return known!=IntPtr.Zero;
        }
        internal bool ShouldExit(long now){
            if(now<nextCheck)return false;
            nextCheck=now+600;
            // Allow startup before the first window, then debounce brief window replacement.
            if(HasWindow()){Seen=true;deadline=now+2600;return false;}
            return now>=deadline;
        }
    }
    readonly WindowLifetime lifetime=new WindowLifetime();
    readonly Stopwatch elapsed=new Stopwatch();
    // The desktop client can replace its first window or return focus to
    // the shell while it finishes starting. Do not consume a launch there.
    internal sealed class OpeningGate {
        IntPtr candidate;
        long since,retryUntil;
        int attempts;
        internal bool Stable(IntPtr host,long now){
            if(host==IntPtr.Zero||candidate!=host){
                candidate=host;since=now;return false;
            }
            return now-since>=200;
        }
        internal void Started(){attempts++;retryUntil=0;}
        internal bool Retry(long now,long played){
            candidate=IntPtr.Zero;
            if(attempts!=1||played>=PullEnd)return false;
            retryUntil=now+15000;return true;
        }
        internal bool Expired(long now){return retryUntil!=0&&now>=retryUntil;}
    }
    readonly OpeningGate launchGate=new OpeningGate();
    bool automaticShot;
    // One local status line per desktop launch. No window titles, paths or
    // chat content. Manual replays leave the last startup outcome intact.
    void OpeningStatus(string state){
        if(ipc==null||probe!=IntPtr.Zero)return;
        try{
            File.WriteAllText(Path.Combine(root,"opening-status.txt"),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" "+state+Environment.NewLine);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void InterruptOpening(string reason){
        if(!inOpening)return;
        if(automaticShot){
            bool retry=openingOn&&CanMove()&&launchGate.Retry(elapsed.ElapsedMilliseconds,film.ElapsedMilliseconds);
            openingPending=retry;
            OpeningStatus((retry?"retry ":"interrupted ")+reason);
        }
        FinishOpening();
    }
    void CheckOpening(IntPtr current){
        if(!openingPending||probe!=IntPtr.Zero)return;
        if(!replaying&&(!openingOn||launchGate.Expired(elapsed.ElapsedMilliseconds))){
            openingPending=false;OpeningStatus("cancelled");return;
        }
        bool eligible=target&&current==GetForegroundWindow()&&panel==null&&!tracking&&
            Displayed(current)&&CanMove();
        if(!eligible){launchGate.Stable(IntPtr.Zero,elapsed.ElapsedMilliseconds);return;}
        if(!replaying&&!launchGate.Stable(current,elapsed.ElapsedMilliseconds))return;
        StartOpening(current);
    }

    void BeginFollow(){
        StartPlugin();
        foregroundHook=SetWinEventHook(ForegroundChanged,ForegroundChanged,IntPtr.Zero,dispatch,0,0,0);
        // Slow recovery for an app restart or a missed change of focus.
        timer.Interval=TimeSpan.FromMilliseconds(foregroundHook==IntPtr.Zero?45:350);
        elapsed.Start();
        OpeningStatus(openingPending?"waiting":"disabled or settings");
        ConnectSwitch();StartPreview();
        timer.Tick+=delegate{
            if(disposed)return;
            PollSwitch();ReadPlugin();
            if(stopRequest!=null&&stopRequest.WaitOne(0)){Close();return;}
            if(request!=null&&request.WaitOne(0))OpenPanel();
            if(lifetime.ShouldExit(elapsed.ElapsedMilliseconds)&&(panel==null||docked||lifetime.Seen)){Close();return;}
            Update();
        };
        lifetime.ShouldExit(0);
        timer.Start();Update();
    }
    void EndFollow(){
        // The host can exit before the panel receives Closing.
        if(panelDelay!=null&&panelDelay.IsEnabled){panelDelay.Stop();Save();}
        disposed=true;FinishOpening();cue.Stop();ToggleLights(false);UseFrames(false);timer.Stop();previewTimer.Stop();EndPlugin();
        Release(ref foregroundHook);Release(ref locationHook);Release(ref motionHook);
    }
    string ThemeCode(){
        return File.ReadAllText(Path.Combine(root,"Themes",theme+".txt")).Trim();
    }
    void Copy(){
        var info=Find<TextBlock>("Info");
        try{
            Forms.Clipboard.SetText(ThemeCode());
            info.Text=themes[theme]+"主题码已复制";
        }catch(IOException){info.Text="未读取到主题码，请检查 Themes 目录。";}
        catch(UnauthorizedAccessException){info.Text="无法读取主题码。";}
        catch(System.Runtime.InteropServices.ExternalException){info.Text="剪贴板正忙，请重试。";}
    }
    int ReadingLimit{get{return Math.Min(20,(int)Math.Floor(strength*.65));}}
    int ReadingPower{get{return Math.Min(readLevel,ReadingLimit);}}
    string Snapshot(){
        return String.Join(",",strength,placement,highlight,size,shift,quiet,paused,theme,split,lines,fadeWidth,focus,
            manual?1:0,reading?1:0,anchorX,anchorY,0,dynamicLight?1:0,readLevel,blinkOn?1:0,tearOn?1:0,openingOn?1:0,avoidPreview?1:0);
    }
    bool Save(){
        try{
            File.WriteAllText(prefs+".new",Snapshot());
            Commit(prefs+".new",prefs);return true;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return false;
    }
    void LoadSnapshot(string record){
        var a=record.Split(',');int s,p;
        if(a.Length>=4 && int.TryParse(a[0],out s)&&int.TryParse(a[1],out p)&&s>=6&&s<=52&&p>=0&&p<=2){
            placement=p;strength=s;size=a[3]=="2"?2:a[3]=="0"?0:1;highlight=a[2]!="False";
            shift=a.Length<5||a[4]!="False";quiet=a.Length<6||a[5]!="False";paused=a.Length>=7&&a[6]=="True";RestoreExtra(a);
        }
    }
    void Restore(){
        try{LoadSnapshot(File.ReadAllText(prefs));}
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    bool? quietMask,extendedMask;
    int appliedFade=-1;
    static GradientStop Alpha(double pos,double opacity){
        return new GradientStop(Color.FromArgb((byte)Math.Round(255*opacity),255,255,255),pos);
    }
    void ApplyReadingMask(){
        bool soft=quiet||reading;
        int edgeWidth=reading?(manual?Math.Max(50,fadeWidth):MaxFade):fadeWidth;
        bool extended=!manual;
        if(quietMask==soft&&appliedFade==edgeWidth&&extendedMask==extended)return;
        extendedMask=extended;
        appliedFade=edgeWidth;
        var fade=new LinearGradientBrush{StartPoint=new Point(.5,0),EndPoint=new Point(.5,1)};
        fade.GradientStops.Add(Alpha(0,0));
        var edge=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
        // Slide a soft boundary across the whole plane, including the
        // outer tip. At maximum it ends before either pupil, even in ink.
        double amount=edgeWidth/(double)MaxFade;
        double start=extended?.003+.630*amount:1-HeadSpan+.003;
        double span=extended?.116+.023*amount:.105+.004*edgeWidth;
        for(int i=0;i<=48;i++){
            double t=i/48.0,x=start+span*t;
            double attenuation=soft?.78+.22*Ease((x-start)/(extended?.27:.55)):1;
            edge.GradientStops.Add(Alpha(x,Ease(t)*attenuation));
        }
        if(soft)edge.GradientStops.Add(Alpha(start+(extended?.27:.55),1));
        if(soft){
            // Ease from the header into the hair without a hard horizontal step.
            if(extended){
                for(int k=1;k<=24;k++){
                    double u=k/24.0;
                    fade.GradientStops.Add(Alpha(.30*u,.70*Ease(u*3)+.30*Ease((u-.30)/.70)));
                }
            }else{
                fade.GradientStops.Add(Alpha(.09,.72));
                fade.GradientStops.Add(Alpha(.23,.72));
                fade.GradientStops.Add(Alpha(.37,1));
            }
            fade.GradientStops.Add(Alpha(.60,1));
            fade.GradientStops.Add(Alpha(extended?.80:.76,extended?.84:.50));
            if(extended){
                for(int k=1;k<=16;k++){
                    double u=k/16.0;
                    fade.GradientStops.Add(Alpha(.80+.20*u,(.84-.13*u)*(1-Ease((u-.54)/.46))));
                }
            }else{
                fade.GradientStops.Add(Alpha(.88,.11));
                fade.GradientStops.Add(Alpha(.97,0));
            }
        }else{
            fade.GradientStops.Add(Alpha(.09,1));
            fade.GradientStops.Add(Alpha(extended?.915:.65,1));
            fade.GradientStops.Add(Alpha(1,0));
        }
        if(extended){
            // The two images share one continuous fade in client coordinates.
            var outer=edge.Clone();
            outer.EndPoint=new Point(1+PortraitSide/(double)tipWidth,.5);
            outer.Freeze();tipImage.OpacityMask=outer;
            edge.StartPoint=new Point(1-WingSpan,.5);
        }
        fade.Freeze();edge.Freeze();plane.OpacityMask=fade;glintHost.OpacityMask=dress.OpacityMask=picture.OpacityMask=edge;
        quietMask=soft;
    }
    // Sparkles use artwork coordinates, independent of monitor DPI and window size.
    readonly Canvas glints=new Canvas{Width=1586,Height=1586,IsHitTestVisible=false};
    readonly Viewbox glintHost=new Viewbox{Stretch=Stretch.Fill,IsHitTestVisible=false};
    readonly Canvas sleeveLight=new Canvas(),stitchLight=new Canvas();
    readonly Canvas irisLight=new Canvas(), silverLight=new Canvas(),rubyLight=new Canvas();
    bool playing;
    int lightPalette=-1;
    void Flare(Canvas layer,double x,double y,double radius,Color color,double star){
        if(theme==4){
            // Keep the light rhythm, with short engraved strokes instead of halos.
            var trace=new System.Windows.Shapes.Path{Stroke=silverInk,StrokeThickness=1.5,StrokeLineJoin=PenLineJoin.Round,
                Data=star>0?PathOf("M0,-6 L1,-1 5,0 1,1 0,6 -1,1 -5,0 -1,-1Z"):
                            PathOf("M-7,1 Q-1,6 6,-3 M-3,5 Q2,6 7,0")};
            Canvas.SetLeft(trace,x);Canvas.SetTop(trace,y);layer.Children.Add(trace);return;
        }
        var blend=new RadialGradientBrush();
        blend.GradientStops.Add(new GradientStop(color,0));
        blend.GradientStops.Add(new GradientStop(Color.FromArgb(110,color.R,color.G,color.B),.48));
        blend.GradientStops.Add(new GradientStop(Color.FromArgb(0,color.R,color.G,color.B),1));
        blend.Freeze();
        var halo=new System.Windows.Shapes.Ellipse{Width=radius*2,Height=radius*1.55,Fill=blend};
        Canvas.SetLeft(halo,x-radius);Canvas.SetTop(halo,y-radius*.775);
        layer.Children.Add(halo);
        if(star<=0)return;
        var starShape=new System.Windows.Shapes.Path{
            Data=Geometry.Parse("M0,-1 Q.075,-.1 .86,0 Q.075,.1 0,1 Q-.075,.1 -.86,0 Q-.075,-.1 0,-1 Z"),
            Fill=Brushes.White,RenderTransform=new ScaleTransform(star,star)};
        Canvas.SetLeft(starShape,x);Canvas.SetTop(starShape,y);layer.Children.Add(starShape);
    }
    void CreateLights(){
        foreach(Canvas layer in new[]{irisLight,silverLight,rubyLight,sleeveLight,stitchLight}){
            layer.Opacity=0;glints.Children.Add(layer);
        }
        glintHost.Child=glints;
    }
    void TintLights(){
        if(lightPalette==theme)return;
        lightPalette=theme;
        Color color=theme==0?Color.FromRgb(255,56,91):Look.accent.Color;
        irisLight.Children.Clear();silverLight.Children.Clear();rubyLight.Children.Clear();
        var irisColor=theme==3?Color.FromRgb(255,115,182):color;
        Flare(irisLight,1158,449,14,irisColor,0);
        Flare(irisLight,1322,406,14,irisColor,0);
        Flare(irisLight,1140,438,5,theme==0?Colors.Lavender:Look.silver.Color,5.2);Flare(irisLight,1302,397,5,theme==0?Colors.Lavender:Look.silver.Color,5.2);
        Flare(silverLight,1425,202,20,theme==0?Colors.Lavender:Look.silver.Color,13);
        Flare(rubyLight,1254,739,21,color,0);
        Flare(rubyLight,1252,736,8,theme==0?Colors.MistyRose:Look.silver.Color,10);
        sleeveLight.Children.Clear();stitchLight.Children.Clear();
        Flare(sleeveLight,1475,891,16,theme==0?Colors.Lavender:Look.silver.Color,6);
        Flare(sleeveLight,1210,1115,14,color,0);
        Flare(stitchLight,1180,1236,14,theme==0?Colors.Lavender:Look.silver.Color,5);
        Flare(stitchLight,1220,1439,11,color,0);
    }
    static void Breathe(Canvas layer,double start,double crest,double end,double level){
        var pulse=new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames{
            Duration=new Duration(TimeSpan.FromSeconds(8.6)),RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever};
        var ease=new System.Windows.Media.Animation.SineEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseInOut};
        double[] times={0,start,crest,end,8.6};
        for(int j=0;j<times.Length;j++)
            pulse.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(j==2?level:0,
                System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(times[j])),ease));
        System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(pulse,18);
        pulse.Freeze();layer.BeginAnimation(UIElement.OpacityProperty,pulse);
    }
    void ToggleLights(bool go){
        if(go==playing)return;
        playing=go;
        if(!go){
            foreach(var layer in new[]{irisLight,silverLight,rubyLight,sleeveLight,stitchLight})layer.BeginAnimation(UIElement.OpacityProperty,null);
            return;
        }
        TintLights();
        Breathe(irisLight,.22,1.9,4.3,.41);
        Breathe(silverLight,3.55,4.24,5.46,.67);
        Breathe(rubyLight,4.9,5.96,7.86,.84);
        Breathe(sleeveLight,5.60,6.63,7.95,.46);
        Breathe(stitchLight,6.38,7.48,8.52,.31);
    }
    void UpdateGlintPower(){glints.Opacity=Math.Min(.7,strength/55.0)*(theme==4?.48:1);}
    void SyncLights(){
        if(stillFrame==null)irisLight.Visibility=highlight?Visibility.Visible:Visibility.Hidden;
        Ambient();
        bool go=!previewClear&&(!inOpening||lightsPrimed)&&dynamicLight&&!reading&&!manual&&!paused&&!disposed&&Opacity>0&&!tracking&&SystemParameters.ClientAreaAnimation;
        if(go){
            TintLights();
            UpdateGlintPower();
        }
        ToggleLights(go);
    }

    void SetUpLayers(){
        UpdateScan(VisualTreeHelper.GetDpi(plane).DpiScaleY);
        ApplyReadingMask();
        scene.Source=jewel.Source=ActiveArt();scene.Stretch=Stretch.Fill;
        picture.Children.Add(scene);
        for(int i=0;i<2;i++){

            var center=i==0?new Point(1155.0/1586,441.0/992):new Point(1321.0/1586,396.0/992);
            var focusBrush=new RadialGradientBrush{Center=center,GradientOrigin=center,RadiusX=28.0/1586,RadiusY=20.0/992};
            focusBrush.GradientStops.Add(Alpha(0,1));
            focusBrush.GradientStops.Add(Alpha(.64,.95));
            focusBrush.GradientStops.Add(Alpha(.92,.12));
            focusBrush.GradientStops.Add(Alpha(1,0));
            focusBrush.Freeze();
            eyes[i]=new Image{Source=scene.Source,Stretch=Stretch.Fill,OpacityMask=focusBrush};
            picture.Children.Add(eyes[i]);
        }
        var pin=new Point(1254.0/1586,739.0/992);
        var accent=new RadialGradientBrush{Center=pin,GradientOrigin=pin,RadiusX=.04,RadiusY=.078};
        accent.GradientStops.Add(new GradientStop(Colors.White,.30));
        accent.GradientStops.Add(new GradientStop(Colors.Transparent,1));
        accent.Freeze();jewel.OpacityMask=accent;picture.Children.Add(jewel);CreateLights();
        RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
        RenderOptions.SetBitmapScalingMode(dress,BitmapScalingMode.HighQuality);
        RenderOptions.SetBitmapScalingMode(tipImage,BitmapScalingMode.HighQuality);
        plane.Children.Add(tipImage);plane.Children.Add(dress);plane.Children.Add(picture);plane.Children.Add(glintHost);SetStage();
        plane.SizeChanged+=delegate{LayoutScene();};
    }
    // The face and torso still use the original 52% crop for scale. The wing expands only the left bound.
    static int[] Bounds(int width,int height,int size,int placement) {
        double span=size==0?.29:size==2?.40:.37;
        double limit=size==0?.69:size==2?.90:.825;
        int w=(int)Math.Min(width*span,height*limit*1586*.52/992);
        int h=(int)Math.Round(w*992/(1586*.52));
        int top=(int)Math.Round((height-h)*(placement==0?.02:placement==1?.20:.82));
        return new[]{width-w,top,w,h};
    }
    // Keep the camera registration of the original 1586 x 992 crop.
    // Only extend the bottom edge, clipped to the chat client area.
    internal static int[] ChatBounds(int width,int height,int size,int placement,bool extend){
        var b=Bounds(width,height,size,placement);
        if(extend)b[3]=Math.Min(height-b[1],(int)Math.Ceiling(b[3]*PortraitSide/992.0));
        return b;
    }
    // Constrain the extra iris exposure to the open part of the eye. The
    // animation artwork uses four units per pixel about (1060,345).
    void ClipIrisLight(double shut){
        for(int i=0;i<2;i++){
            if(manual||reading||!highlight||
               !(picture.Width>0&&picture.Height>0)){eyes[i].Clip=null;continue;}
            double sx=picture.Width/1586,sy=picture.Height/992;
            var aperture=Aperture(i,shut).Clone();
            aperture.Transform=new MatrixTransform(.25*sx,0,0,.25*sy,1060*sx,345*sy);
            aperture.Freeze();
            eyes[i].Clip=aperture;
        }
    }
    // Allow the near wing to emerge behind the hair. The face and the
    // opening camera keep their original right anchor and physical scale.
    const double HeadSpan=.52,WingSpan=1.0+tipWidth/(double)PortraitSide;
    internal static int[] OverlayBounds(int width,int height,int size,int placement,bool builtIn){
        var b=ChatBounds(width,height,size,placement,builtIn);
        if(builtIn){
            b[2]=(int)Math.Round(b[2]*WingSpan/HeadSpan);
            b[0]=width-b[2];
        }
        return b;
    }
    void LayoutScene(){
        UpdateScan(VisualTreeHelper.GetDpi(plane).DpiScaleY);
        ApplyReadingMask();
        double w=plane.ActualWidth,h=plane.ActualHeight;if(w<1||h<1)return;
        bool extend=!manual;
        double dpi=VisualTreeHelper.GetDpi(plane).DpiScaleY;
        double span=extend?WingSpan:HeadSpan;
        if(extend)h=Math.Min(h,Math.Round(w*dpi*992/(PortraitSide*span))/dpi);
        picture.Width=extend?w-Math.Round((w-w/span)*dpi)/dpi:w/span;picture.Height=h;Canvas.SetLeft(picture,w-picture.Width);Canvas.SetTop(picture,0);
        var active=ActiveArt();
        if(extend){
            // Share the same pixel boundary. Keep animated eyes and jewel in
            // the original coordinate space, above the continuous gown.
            double join=Math.Round(h*dpi*754/992)/dpi;
            dress.Width=picture.Width;dress.Height=h*PortraitSide/992;
            Canvas.SetLeft(dress,w-picture.Width);
            dress.Source=dressBase=FullPortrait(active,true);
            tipImage.Source=WingTip(Separation);
            tipImage.Width=w-picture.Width;
            tipImage.Height=h*tipImage.Source.Height/992;
            glintHost.Width=dress.Width;glintHost.Height=dress.Height;
            Canvas.SetLeft(glintHost,w-picture.Width);
            dress.Clip=new RectangleGeometry(new Rect(0,join,dress.Width,dress.Height-join));
            scene.Clip=new RectangleGeometry(new Rect(0,0,picture.Width,join));
        }else{
            tipImage.Source=null;dress.Source=dressBase=null;scene.Clip=null;
        }
        if(scene.Source!=active)scene.Source=active;
        for(int index=0;index<eyes.Length;index++){
            var eye=eyes[index];

            if(eye.Source!=active)eye.Source=active;
        }
        ClipIrisLight(0);
        if(jewel.Source!=active)jewel.Source=active;
        UpdatePower();
        SyncLights();
    }
    // Opacity edits must not reconstruct the portrait, geometry or the current blink.
    void UpdatePower(){
        double power=reading?ReadingPower:strength;
        scene.Opacity=power*.01;
        if(!manual)tipImage.Opacity=dress.Opacity=scene.Opacity;
        foreach(var eye in eyes)
            eye.Opacity=highlight&&!manual&&!reading?Math.Min(.42,power*.016):0;
        jewel.Opacity=manual||reading?0:power*.0035;
        if(playing)UpdateGlintPower();
    }
    public Signal(bool test){
        dispatch=OnNativeEvent;Restore();
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;
        Width=Height=2;ShowActivated=false;ShowInTaskbar=false;Focusable=false;IsHitTestVisible=false;Topmost=false;Opacity=0;
        SetUpLayers();
        SourceInitialized+=delegate{
            win=new WindowInteropHelper(this).Handle;
            SetWindowLong(win,-20,GetWindowLong(win,-20)|0x20|0x80|0x08000000);
        };
        if(!test)Loaded+=delegate{BeginFollow();};
        Closed+=delegate{EndFollow();if(panel!=null)panel.Close();};
    }
    void Update(){
        if(disposed||win==IntPtr.Zero)return;
        IntPtr current=probe!=IntPtr.Zero?probe:ResolveTarget(GetForegroundWindow());
        if(lastHandle!=current)Observe(current);
        UseFrames(target&&!paused&&(tracking||locationHook==IntPtr.Zero));
        RectI r;PointI point=new PointI();
        try{
        if(nativeOff||paused||!target||IsIconic(current)||!GetClientRect(current,out r)||!ClientToScreen(current,ref point)){Opacity=0;return;}
        double d=GetDpiForWindow(current)/96.0;if(d<=0)d=1;
        if(r.r<440*d||r.b<330*d){Opacity=0;return;}
        var bounds=OverlayBounds(r.r,r.b,size,placement,!manual);
        if(inOpening&&(current!=openingHost||!CanMove()||tracking))InterruptOpening("window changed");
        CheckOpening(current);
        if(inOpening&&!PositionCover(point,r,d))InterruptOpening("cover unavailable");
        int w=bounds[2],h=bounds[3],x=point.x+bounds[0],y=point.y+bounds[1];
        if(x!=prevX||y!=prevY||w!=prevW||h!=prevH){
            bool onlyMove=w==prevW&&h==prevH;
            // Preserve size, z-order and activation during a pure move.
            uint flags=onlyMove?0x0015U:0x0014U;
            if(!SetWindowPos(win,IntPtr.Zero,x,y,w,h,flags)){Opacity=0;return;}
            if(probe!=IntPtr.Zero)probeMoves++;
            prevX=x;prevY=y;prevW=w;prevH=h;
        }
        if(ipc!=null&&probe==IntPtr.Zero)UpdatePreview(current,r,point,d);
        if(inOpening&&!film.IsRunning)PresentShot(0);
        if(probe==IntPtr.Zero){StackAbove(current);if(Opacity==0)Opacity=1;}
        }finally{
            if(Opacity==0||current!=GetForegroundWindow())previewTimer.Stop();
            if(Opacity==0){
                launchGate.Stable(IntPtr.Zero,elapsed.ElapsedMilliseconds);
                if(inOpening)InterruptOpening("window unavailable");
            }
            SyncLights();
            if(probe==IntPtr.Zero&&ipc!=null){
                if(docked)PlaceDock(nativeOff?IntPtr.Zero:current);
                PlaceLauncher(nativeOff?IntPtr.Zero:current);
            }
        }
    }
    static bool Validate(){
        var shifted=Load("Shift");if(shifted.PixelWidth!=1586||shifted.PixelHeight!=992)return false;
        var src=Load("Signal");if(src.PixelWidth!=1586||src.PixelHeight!=992)return false;
        foreach(int w in new[]{440,720,1200,1920,2560,3440})foreach(int h in new[]{330,600,850,1080,1600}){
            for(int s=0;s<3;s++)for(int p=0;p<3;p++){
                var b=Bounds(w,h,s,p);
                if(b[0]<w*.60||b[1]<0||b[0]+b[2]!=w||b[1]+b[3]>h||b[2]<=0||b[3]<=0)return false;
                if(p==1&&(b[1]+b[3]*.442>h*.5))return false;
            }
        }
        return true;
    }

    // Exercise real movement notifications with two transparent, non-activating test windows.
    static int MotionTest(){
        var app=new Application();
        var view=new Signal(true);
        var sample=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
           ShowInTaskbar=false,ShowActivated=false,Focusable=false,AllowsTransparency=true,
           Background=Brushes.Transparent,Opacity=0,Width=760,Height=520,Left=20,Top=20};
        int result=0,step=0;
        var clock=Stopwatch.StartNew();
        var motion=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(12)};
        view.Loaded+=delegate{
            sample.Show();view.probe=new WindowInteropHelper(sample).Handle;view.Update();
            if(view.locationHook==IntPtr.Zero)result=11;
            clock.Restart();motion.Start();
        };
        motion.Tick+=delegate{
            step++;
            if(step<=55){
                SetWindowPos(view.probe,IntPtr.Zero,30+step*3,50+step,0,0,0x15);
                return;
            }
            if(step<60)return;
            motion.Stop();clock.Stop();
            var point=new PointI();var actual=new PointI();RectI r;
            GetClientRect(view.probe,out r);ClientToScreen(view.probe,ref point);ClientToScreen(view.win,ref actual);
            var b=OverlayBounds(r.r,r.b,view.size,view.placement,!view.manual);
            RectI overlay;GetClientRect(view.win,out overlay);
            if(Math.Abs(actual.x+overlay.r-point.x-r.r)>1||Math.Abs(overlay.r-b[2])>1)result=12;
            int dx=Math.Abs(actual.x-point.x-b[0]),dy=Math.Abs(actual.y-point.y-b[1]);
            if(result==0&&(dx>1||dy>1||view.probeMoves<50))result=12;
            File.WriteAllText(Path.Combine(Environment.CurrentDirectory,"motion-test.txt"),"events applied="+view.probeMoves+", positions=56, elapsed="+clock.ElapsedMilliseconds+"ms, error="+dx+","+dy+"px");
            sample.Close();view.Close();
        };
        app.Run(view);return result;
    }
    EventWaitHandle stopRequest;
    [STAThread] static int Main(string[] args){
        if(args.Length==1&&args[0]=="--test")return Validate()?0:1;
        bool test=args.Length==1&&args[0]=="--smoke";
        try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
        if(args.Length==1&&args[0]=="--motion")return MotionTest();
        bool first;
        bool show=args.Length==0||args[0]=="--settings";
        if(args.Length>0&&args[0]=="--launch"){
            try{Process.Start("explorer.exe",@"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App");}
            catch{Forms.MessageBox.Show("请先打开 ChatGPT 桌面版。","夜瞳");}
        }
        string key=@"Local\YetongChat_v3"+(test?"_test":"");
        using(var stop=new EventWaitHandle(false,EventResetMode.AutoReset,key+"_stop"))
        using(var command=new EventWaitHandle(false,EventResetMode.AutoReset,key+"_settings"))
        using(var m=new Mutex(true,key,out first)){
            if(!first){if(show)command.Set();return 0;}
            try{
                var app=new Application();var view=new Signal(test);
                view.openingPending=!test&&(!show||args.Length==0)&&view.openingOn&&view.CanMove();
                if(args.Length==0&&view.openingPending&&view.lifetime.HasWindow())show=false;
                else if(show)view.openingPending=false;
                view.stopRequest=stop;view.request=command;
                if(show)view.Loaded+=delegate{view.OpenPanel();};
                int result=0;
                if(test){
                    view.Loaded+=delegate{
                        if(!SetWindowPos(view.win,new IntPtr(-1),30,40,1100,600,0x0010))result=2;
                        var t=new DispatcherTimer();t.Interval=TimeSpan.FromMilliseconds(800);
                        t.Tick+=delegate{
                            t.Stop();view.LayoutScene();
                            if((GetWindowLong(view.win,-20)&0x08000020)!=0x08000020)result=3;
                            if(view.plane.ActualWidth<200||view.picture.ActualWidth<200)result=4;
                            if(Math.Abs(view.scene.Opacity-DefaultStrength*.01)>.001 && !File.Exists(prefs))result=5;
                            view.DefaultExtra();view.shift=false;view.LayoutScene();if(view.scene.Source!=view.CleanArt()||view.eyes[0].Source!=view.CleanArt()||view.jewel.Source!=view.CleanArt())result=7;
                            view.shift=true;view.LayoutScene();if(view.scene.Source!=view.RenderArt(100)||view.eyes[0].Source!=view.RenderArt(100)||view.eyes[1].Source!=view.RenderArt(100)||view.jewel.Source!=view.RenderArt(100))result=8;
                            view.quiet=false;view.LayoutScene();if(view.quietMask!=false)result=9;
                            view.quiet=true;view.LayoutScene();if(view.quietMask!=true)result=10;
                            if(!view.TestPanel())result=6;
                            view.Close();
                        };t.Start();
                    };
                }
                app.Run(view);return result;
            }catch(Exception e){if(!test)Forms.MessageBox.Show(e.Message,"夜瞳启动失败。请检查文件是否完整。");return 1;}
        }
    }
}
