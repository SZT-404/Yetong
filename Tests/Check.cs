using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Runtime.InteropServices;
using System.IO;
class Verify {
[DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string c,string t);
[DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
static void Check(bool ok,string s){Console.WriteLine((ok?"PASS ":"FAIL ")+s);if(!ok)throw new Exception(s);}
// A dark screen behind the drawing is allowed, but no painted ornaments or eyes.
static bool VectorEye(System.Windows.Media.Drawing drawing){
    var group=drawing as System.Windows.Media.DrawingGroup;
    if(group!=null){
        foreach(var child in group.Children)if(!VectorEye(child))return false;
        return group.Children.Count>0;
    }
    var g=drawing as System.Windows.Media.GeometryDrawing;
    return g!=null&&!(g.Brush is System.Windows.Media.ImageBrush);
}
static byte[] EyePixels(System.Windows.Media.Drawing drawing){
    var visual=new System.Windows.Media.DrawingVisual();
    using(var dc=visual.RenderOpen())dc.DrawDrawing(drawing);
    var b=new System.Windows.Media.Imaging.RenderTargetBitmap(1280,500,96,96,System.Windows.Media.PixelFormats.Pbgra32);
    b.Render(visual);
    var pixels=new byte[1280*500*4];
    b.CopyPixels(pixels,1280*4,0);return pixels;
}
static int TraceCount(System.Windows.Media.Drawing drawing){
    var group=drawing as System.Windows.Media.DrawingGroup;
    int strokes=0;
    if(group!=null){
        foreach(var child in group.Children){
            int n=TraceCount(child);
            if(n<0)return -1;
            strokes+=n;
        }
    }
    var shape=drawing as System.Windows.Media.GeometryDrawing;
    if(shape!=null){
        if(shape.Brush!=null&&!(shape.Geometry is System.Windows.Media.RectangleGeometry))return -1;
        if(shape.Pen!=null){
            var pencil=shape.Pen.Brush as System.Windows.Media.ImageBrush;
            if(pencil==null||!pencil.IsFrozen||!pencil.ImageSource.IsFrozen)return -1;
            strokes++;
        }
    }
    return strokes;
}
static bool GownColors(byte[] pixels,int theme){
    int visible=0;
    for(int y=855;y<1550;y+=2)for(int x=820;x<1586;x+=2){
        int p=4*(y*1586+x);
        if(pixels[p+3]<80)continue;
        int b=pixels[p],g=pixels[p+1],r=pixels[p+2];visible++;
        if(theme==1&&(g>r+1||r>b+1))return false;
        if(theme==2&&(r>g+1||g>b+1))return false;
        if(theme==3&&(r>b+8||g>b+20))return false;
        if(theme==4&&(r>g+1||g>b+1))return false;
    }
    return visible>500;
}
static void CheckPanelTools(){
    var p=new Signal(true);
    var t=typeof(Signal);var flags=BindingFlags.Instance|BindingFlags.NonPublic;
    Func<string,object> get=id=>t.GetField(id,flags).GetValue(p);
    Action<string> call=id=>t.GetMethod(id,flags).Invoke(p,null);
    call("BuildPanel");
    var card=(Window)get("panel");
    Func<string,Slider> slide=id=>(Slider)card.FindName(id);
    Action<string> click=id=>{
        var button=(ButtonBase)card.FindName(id);
        if(!button.IsEnabled)throw new Exception("Unexpectedly disabled "+id);
        var toggle=button as ToggleButton;
        if(toggle!=null)toggle.IsChecked=toggle is RadioButton||toggle.IsChecked!=true;
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    };
    click("Reset");
    for(int i=0;i<4;i++){
        click("Tab"+i);
        for(int j=0;j<4;j++)Check(((StackPanel)card.FindName("Page"+j)).Visibility==
            (j==i?Visibility.Visible:Visibility.Collapsed),"tab "+i+" page "+j);
    }
    Check(File.Exists("使用说明.txt")&&((Button)card.FindName("Uninstall")).Visibility==Visibility.Collapsed,"portable guide and options");
    Check(((DockPanel)card.FindName("FocusRow")).Visibility==Visibility.Collapsed,"built-in hides custom framing");
    Check(((TextBlock)card.FindName("Credits")).Text.Contains("这b名9块"),"Bilibili credit in Options");
    var originalSettings=File.ReadAllText("preferences.txt");
    for(int step=6;step<=52;step++){
        slide("Amount").Value=step;
        if(File.ReadAllText("preferences.txt")!=originalSettings)throw new Exception("write during drag");
    }
    Check(Math.Abs(((Image)get("scene")).Opacity-.52)<.0001,"live power without writing intermediate slider values");
    var wait=new System.Windows.Threading.DispatcherFrame();
    var pulse=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(320)};
    pulse.Tick+=delegate{pulse.Stop();wait.Continue=false;};
    pulse.Start();System.Windows.Threading.Dispatcher.PushFrame(wait);
    Check(File.ReadAllText("preferences.txt").StartsWith("52,")&&!((System.Windows.Threading.DispatcherTimer)get("panelDelay")).IsEnabled,"idle flush saves last position once");
    click("Reset");Check(((Button)card.FindName("UndoReset")).Visibility==Visibility.Visible,"reset offers undo");
    slide("Amount").Value=35;
    Check(((Button)card.FindName("UndoReset")).Visibility==Visibility.Collapsed,"new edit supersedes undo");
    click("Reset");
    var stage=(Grid)p.Content;
    Func<byte[]> capture=()=>{
        stage.Measure(new Size(1000,810));stage.Arrange(new Rect(0,0,1000,810));stage.UpdateLayout();
        call("LayoutScene");stage.UpdateLayout();
        var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(1000,810,96,96,System.Windows.Media.PixelFormats.Pbgra32);
        bmp.Render(stage);
        var bytes=new byte[1000*810*4];bmp.CopyPixels(bytes,4000,0);return bytes;
    };
    Action<string,Action> changes=(label,edit)=>{
        var a=capture();edit();var b=capture();int n=0;
        for(int i=0;i<a.Length;i+=4)if(a[i]!=b[i]||a[i+1]!=b[i+1]||a[i+2]!=b[i+2]||a[i+3]!=b[i+3])n++;
        Check(n>10,label+" changed pixels "+n);
    };
    foreach(string id in new[]{"Quiet","Eyes","Shift"}){
        changes(id,()=>click(id));
        if(id=="Shift")Check(!slide("Split").IsEnabled,"split disabled when color separation off");
        click(id);
    }
    foreach(string id in new[]{"Split","Lines","Fade","Amount"})
        changes(id,()=>{slide(id).Value=id=="Amount"?40:id=="Lines"?100:0;call("ApplyPanel");});
    var accents=new System.Collections.Generic.HashSet<System.Windows.Media.Color>();
    var done=(Button)card.FindName("Done");
    var highlightLayer=(Canvas)get("irisLight");
    click("Eyes");call("ClearBeat");
    Check(highlightLayer.Visibility==Visibility.Hidden,"no iris shimmer with eyes disabled");
    click("Eyes");Check(highlightLayer.Visibility==Visibility.Visible,"iris shimmer restored");
    var mask=(System.Windows.Media.LinearGradientBrush)((Canvas)get("plane")).OpacityMask;
    Check(mask.GradientStops.Count>40,"smooth top and bottom falloff");
    double offset=-1;int previousAlpha=0;
    foreach(var point in mask.GradientStops){
        if(point.Offset<offset||Math.Abs(point.Color.A-previousAlpha)>42)throw new Exception("abrupt vertical fade");
        offset=point.Offset;previousAlpha=point.Color.A;
    }
    Check(offset==1&&previousAlpha==0,"transparent lower edge");
    for(int i=0;i<5;i++){
        click("Theme"+i);
        var color=(System.Windows.Media.SolidColorBrush)done.Background;
        Check(color!=null&&color==card.Resources["Accent"]&&accents.Add(color.Color),"distinct panel accent "+i);
        var code=(string)t.GetMethod("ThemeCode",flags).Invoke(p,null);
        Check(code.StartsWith("codex-theme-v1:")&&code==File.ReadAllText("Themes/"+i+".txt").Trim(),"theme code "+i);
    }
    click("Reset");
    for(int i=0;i<3;i++){
        click("Size"+i);click("Place"+(2-i));
        Check((int)get("size")==i&&(int)get("placement")==2-i,"size and placement "+i);
    }
    slide("Split").Value=37;
    changes("reading",()=>click("Reading"));
    var level=slide("ReadLevel");
    Check(!slide("Amount").IsEnabled&&level.Maximum==13&&!((ToggleButton)card.FindName("Blink")).IsEnabled,"reading range and disabled controls");
    changes("reading power",()=>level.Value=13);
    click("Reading");slide("Amount").Value=10;
    Check(level.Maximum==6&&level.Value==6,"effective cap tracks background");
    slide("Amount").Value=20;
    Check(level.Value==13,"higher saved cap restored");
    slide("Split").Value=41;call("ToggleReading");call("ToggleReading");
    Check(slide("Split").Value==41,"shortcut keeps pending split");
    click("Enabled");Check((bool)get("paused")&&!((Button)card.FindName("Replay")).IsEnabled,"paused background blocks playback");click("Enabled");
    click("Reset");
    t.GetMethod("ImportPicture",flags).Invoke(p,new object[]{Path.GetFullPath("Art/Signal.png")});
    call("RefreshPanel");call("ApplyPanel");
    Check(slide("FocusPoint").IsEnabled&&!((ToggleButton)card.FindName("Eyes")).IsEnabled,"custom crop controls");
    slide("FocusPoint").Value=0;call("ApplyPanel");
    changes("custom framing",()=>{slide("FocusPoint").Value=100;call("ApplyPanel");});
    slide("FocusPoint").Value=33;call("ToggleReading");call("ToggleReading");
    Check(slide("FocusPoint").Value==33,"shortcut keeps pending focus");
    click("Theme1");click("Reading");
    t.GetField("anchorX",flags).SetValue(p,7712);
    t.GetField("anchorY",flags).SetValue(p,1234);
    level.Value=7;
    string previous=(string)t.GetMethod("Snapshot",flags).Invoke(p,null);
    click("Reset");
    Check(!(bool)get("manual")&&!(bool)get("reading")&&File.Exists("wallpaper.png"),"reset keeps wallpaper file");
    click("UndoReset");
    Check((bool)get("manual")&&(bool)get("reading")&&level.Value==7&&slide("FocusPoint").Value==33&&
        File.ReadAllText("preferences.txt")==previous,"undo restores custom art, theme, position, and unsaved reading level");
    Check(((Button)card.FindName("Reset")).Visibility==Visibility.Visible,"undo is single use");
    click("Reading");
    click("Original");Check(!(bool)get("manual"),"switch to built-in");
    click("Original");Check((bool)get("manual"),"reuse last picture");
    var exact=new System.Windows.Media.Imaging.CroppedBitmap((System.Windows.Media.Imaging.BitmapSource)get("imported"),new Int32Rect(0,0,825,992));
    t.GetField("imported",flags).SetValue(p,exact);
    call("PreviewPanel");Check(!slide("FocusPoint").IsEnabled,"uncropped image disables framing");
    click("Reset");
    t.GetField("anchorX",flags).SetValue(p,42);t.GetField("anchorY",flags).SetValue(p,82);
    click("Recenter");Check((int)get("anchorX")==-1&&(int)get("anchorY")==-1,"recenter button");
    slide("Lines").Value=62;click("Done");Check(get("panel")==null,"done closes");
    var reload=new Signal(true);Check((int)t.GetField("lines",flags).GetValue(reload)==62,"done saves pending slider");reload.Close();
    call("BuildPanel");card=(Window)get("panel");
    Check(((RadioButton)card.FindName("Tab3")).IsChecked==true&&((StackPanel)card.FindName("Page3")).Visibility==Visibility.Visible,"last page remembered across card reopen");
    click("Reset");click("Stop");
    Check((bool)get("disposed")&&get("panel")==null,"exit closes isolated process window");
    var quit=new Signal(true);t.GetMethod("BuildPanel",flags).Invoke(quit,null);
    var closing=(Window)t.GetField("panel",flags).GetValue(quit);
    ((Slider)closing.FindName("Lines")).Value=69;
    ((Slider)closing.FindName("Amount")).Value=33;
    quit.Close();
    var saved=File.ReadAllText("preferences.txt").Split(',');
    Check(saved[0]=="33"&&saved[9]=="69","host shutdown flushes unsaved slider values");
}

[STAThread]static int Main(){
try{
var a=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};var v=new Signal(true);
var t=typeof(Signal);var flags=BindingFlags.Instance|BindingFlags.NonPublic;
var panProbe=new Signal(true){Left=-8000,Top=-8000,Width=640,Height=440};
panProbe.Show();
t.GetField("prevX",flags).SetValue(panProbe,-8000);
t.GetField("prevY",flags).SetValue(panProbe,-8000);
t.GetField("prevW",flags).SetValue(panProbe,640);
t.GetField("prevH",flags).SetValue(panProbe,440);
for(int attempt=0;attempt<2;attempt++){
    t.GetField("inOpening",flags).SetValue(panProbe,true);
    t.GetMethod("OpenProjector",flags).Invoke(panProbe,null);
    var panLayer=t.GetField("projector",flags);
    var surfaceProbe=(Window)panLayer.GetValue(panProbe);
    Check(surfaceProbe!=null&&surfaceProbe.IsVisible&&!surfaceProbe.AllowsTransparency&&!surfaceProbe.ShowActivated
       &&!surfaceProbe.IsActive&&!surfaceProbe.ShowInTaskbar&&!surfaceProbe.Topmost&&surfaceProbe.Owner==panProbe,
       "opaque camera surface stays inactive and owned");
    t.GetMethod("FinishOpening",flags).Invoke(panProbe,null);
    Check(!surfaceProbe.IsVisible&&panLayer.GetValue(panProbe)==null,"interrupted camera surface released");
}
var clientProbe=new System.Windows.Interop.WindowInteropHelper(panProbe).Handle;
for(int run=0;run<2;run++){
    panProbe.UpdateLayout();
    t.GetMethod("LayoutScene",flags).Invoke(panProbe,null);
    var livePortrait=t.GetField("dressBase",flags).GetValue(panProbe);
    Check((bool)t.GetMethod("OpenCover",flags).Invoke(panProbe,new object[]{clientProbe}),"opening curtain created");
    var coverField=t.GetField("cover",flags);
    var sheet=(Window)coverField.GetValue(panProbe);
    var fadeImage=(Image)sheet.Content;
    Check(sheet.IsVisible&&!sheet.IsActive&&!sheet.ShowActivated&&sheet.Owner==panProbe&&sheet.AllowsTransparency
        &&fadeImage==t.GetField("curtain",flags).GetValue(panProbe),"owned curtain leaves live portrait in place");
    t.GetField("inOpening",flags).SetValue(panProbe,true);
    var present=t.GetMethod("PresentShot",flags);
    present.Invoke(panProbe,new object[]{(double)Signal.FadeChat});
    var lastImage=fadeImage.Source;
    present.Invoke(panProbe,new object[]{Signal.FadeChat+270.0});
    Check(lastImage!=null&&lastImage.IsFrozen&&lastImage==fadeImage.Source&&fadeImage.Opacity>0&&fadeImage.Opacity<1,
        "fade changes opacity only");
    Check((bool)t.GetField("lightsPrimed",flags).GetValue(panProbe)&&!(bool)t.GetField("idleRunning",flags).GetValue(panProbe),
        "highlight preparation never starts background glitches");
    t.GetMethod("FinishOpening",flags).Invoke(panProbe,null);
    Check(!sheet.IsVisible&&coverField.GetValue(panProbe)==null&&fadeImage.Source==null&&fadeImage.Parent==null
        &&t.GetField("fadeStill",flags).GetValue(panProbe)==null,"release curtain and fade image on finish");
    t.GetMethod("LayoutScene",flags).Invoke(panProbe,null);
    Check(livePortrait!=null&&livePortrait==t.GetField("dressBase",flags).GetValue(panProbe)
        &&t.GetField("master",flags).GetValue(panProbe)==null,"handoff keeps the active portrait without retaining its decoded master");
}
panProbe.Close();
if(SystemParameters.ClientAreaAnimation){
    var replayTest=new Signal(true);
    t.GetMethod("BuildPanel",flags).Invoke(replayTest,null);
    var replayCard=(Window)t.GetField("panel",flags).GetValue(replayTest);
    var replayButton=(Button)replayCard.FindName("Replay");
    replayButton.IsEnabled=true;
    replayButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    Check(t.GetField("panel",flags).GetValue(replayTest)==null,"one Replay click closes the card");
    Check((bool)t.GetField("openingPending",flags).GetValue(replayTest)&&(bool)t.GetField("replaying",flags).GetValue(replayTest),"one Replay click queues the opening without another input event");
    replayTest.Close();
}
var swFile=Path.GetFullPath("native-switch.toml");
var readSwitch=t.GetMethod("ReadSwitch",BindingFlags.NonPublic|BindingFlags.Static);
Func<string,bool?> readFlag=contents=>{
    File.WriteAllText(swFile,contents);return (bool?)readSwitch.Invoke(null,new object[]{swFile});};
Check(readFlag("[plugins.\"yetong@yetong-desktop\"]\nenabled = true\n")==true,"native true");
Check(readFlag("[plugins.'yetong@yetong-desktop'] # optional\nenabled=false # pause\n[plugins.other]\nenabled=true\n")==false,"native false");
Check(readFlag("[plugins.\"yetong@yetong-local\"]\nenabled=true")==null,"old plugin ignored");
Check(readFlag("[plugins.\"yetong@yetong-desktop\"]\n[plugins.other]\nenabled=true")==null,"different plugin ignored");
Check(readFlag("[plugins.\"yetong@yetong-desktop\"]\nenabled=")==null,"partial write ignored");
const int trayPopup=unchecked((int)0x84000000);
Check(!Signal.MainSurface(0x16000000,0x80088,false,false,240,325),"Weixin popup without WS_POPUP");
Check(!Signal.MainSurface(trayPopup,0x80,false,false,230,380),"invisible tray helper");
Check(!Signal.MainSurface(0x16cf0000,0x40000,false,true,1000,800),"native menu tracking on app window");
Check(!Signal.MainSurface(0x16cf0000,0x40000,true,false,1000,800),"owned dialog");
Check(!Signal.MainSurface(0x16cf0000,0x40000,false,false,1,1),"tiny helper");
Check(!Signal.MainSurface(0x16000000,0,false,false,277,380),"unowned custom menu");
Check(!Signal.MainSurface(0x16000000,8,false,false,700,650),"always on top popup");
Check(!Signal.MainSurface(0x16cf0000,0x8000000,false,false,1000,800),"no-activate popup");
Check(!Signal.MainSurface(0x16cf0000,0x80,false,false,500,650),"tool popup with caption");
Check(Signal.MainSurface(0x15070000,0x240100,false,false,1380,790),"maximized chat can anchor");
Check(Signal.MainSurface(0x16cf0000,0,false,false,650,480),"switch to main app");
Check(Signal.MainSurface(unchecked((int)0x94000000),0x40000,false,false,1920,1080),"switch to full-screen game");
Check(!Signal.MainSurface(0x16000000,0x40000,false,false,137,375),"compact menu carrying app flag");
Check(!Signal.MainSurface(0x16cf0000,0x40000,false,false,0,0),"zero-sized proxy");
#if !OFFLINE
var r=t.GetMethod("ResolveTarget",flags);
IntPtr chat=IntPtr.Zero;
foreach(var name in new[]{"ChatGPT","Codex"}){
    foreach(var p in Process.GetProcessesByName(name))using(p){
        if(p.MainWindowHandle!=IntPtr.Zero)chat=p.MainWindowHandle;
    }
    if(chat!=IntPtr.Zero)break;
}
var bar=FindWindow("Shell_TrayWnd",null);
Check(bar!=IntPtr.Zero&&chat!=IntPtr.Zero,"taskbar + ChatGPT HWND");
Func<IntPtr,IntPtr> resolve=(h)=>(IntPtr)r.Invoke(v,new object[]{h});
if(IsIconic(chat)){Check(resolve(chat)==IntPtr.Zero&&resolve(bar)==IntPtr.Zero,"minimized stays hidden");}else{
Check(resolve(chat)==chat,"direct ChatGPT");
Check(resolve(bar)==chat,"taskbar keeps background");
Check(resolve(IntPtr.Zero)==chat,"transient focus");
var popupSpec=new System.Windows.Interop.HwndSourceParameters("TrayMenuTest"){WindowStyle=trayPopup,ExtendedWindowStyle=0x80,Width=5,Height=5};
var normalSpec=new System.Windows.Interop.HwndSourceParameters("NormalAppTest"){WindowStyle=0x00cf0000,ExtendedWindowStyle=0x40000,Width=5,Height=5};
using(var menu=new System.Windows.Interop.HwndSource(popupSpec))
using(var nested=new System.Windows.Interop.HwndSource(popupSpec))
using(var other=new System.Windows.Interop.HwndSource(normalSpec)){
 Check(resolve(menu.Handle)==chat,"tray popup after transient focus keeps original chat");
 Check(resolve(nested.Handle)==chat,"submenu anchored to chat");
 Check(resolve(menu.Handle)==chat,"return from submenu");
 Check(resolve(chat)==chat,"dismiss returns to chat");
 Check(resolve(bar)==chat&&resolve(menu.Handle)==chat,"open popup again");
 Check(resolve(other.Handle)==chat,"hidden helper with main window styles keeps chat");
  Check(resolve(chat)==chat,"back to original chat");
 var realApp=new Window{ShowActivated=false,Opacity=0,Width=710,Height=460,Left=0,Top=0};
 realApp.Show();
 var appHost=new System.Windows.Interop.WindowInteropHelper(realApp).Handle;
 Check(resolve(appHost)==IntPtr.Zero,"actual visible independent app hides overlay");
 Check(resolve(bar)==IntPtr.Zero&&resolve(menu.Handle)==IntPtr.Zero,"popup over unrelated app leaves chat hidden");
 realApp.Close();
 Check(resolve(chat)==chat&&resolve(menu.Handle)==chat,"popup directly from chat without taskbar event");
}
}
Check(resolve(FindWindow("Progman",null))==IntPtr.Zero,"desktop hides background");
#else
Console.WriteLine("SKIP live host and taskbar interaction (-Offline)");
#endif
t.GetMethod("BuildPanel",flags).Invoke(v,null);var panel=(Window)t.GetField("panel",flags).GetValue(v);
var slider=(Slider)panel.FindName("Amount");slider.Value=41;
var sw=(ToggleButton)panel.FindName("Shift");sw.IsChecked=false;sw.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
var data=File.ReadAllText("preferences.txt");
Check(data.StartsWith("41,1,True,1,False,True,False,"),"settings saved");
var v2=new Signal(true);Check((int)t.GetField("strength",flags).GetValue(v2)==41&&!(bool)t.GetField("shift",flags).GetValue(v2),"reloaded");
((Button)panel.FindName("Reset")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
Check(slider.Value==20 && sw.IsChecked==true,"reset");
Check(!File.ReadAllText("preferences.txt").Contains("41"),"saved reset");
var motionTab=(RadioButton)panel.FindName("Tab3");
motionTab.IsChecked=true;motionTab.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
Check(((StackPanel)panel.FindName("Page3")).Visibility==Visibility.Visible,"animation tab");
foreach(string id in new[]{"Blink","Tear","Opening"}){
 var opt=(ToggleButton)panel.FindName(id);
 Check(opt.IsChecked==true,id+" default");
 opt.IsChecked=false;opt.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
}
Check(File.ReadAllText("preferences.txt").EndsWith(",0,0,0,1"),"animation switches persisted");
((Button)panel.FindName("Reset")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
var avoid=(ToggleButton)panel.FindName("AvoidPreview");
Check(avoid!=null&&avoid.IsChecked==true,"preview avoidance default");
avoid.IsChecked=false;avoid.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
var optOut=new Signal(true);
Check(!(bool)t.GetField("avoidPreview",flags).GetValue(optOut),"preview setting persists");
optOut.Close();
avoid.IsChecked=true;avoid.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
var fromChat=Signal.ViewportBounds(2560,1380,1.25,326,102,951,1380);
var fromPreview=Signal.ViewportBounds(2560,1380,1.25,952,102,2560,1380);
var closedColumn=Signal.ViewportBounds(2560,1380,1.25,326,102,2560,1380);
Check(fromChat==true&&fromPreview==null&&closedColumn==false,"125 percent wide preview cannot be mistaken for closed chat");
double probeX=Signal.ChatSampleX(2560,1.25);
Check(probeX>326&&probeX<951,"fallback point lands in chat instead of 1608 pixel preview");
Check(Signal.ViewportBounds(2560,1380,1.25,0,102,625,1380)==true,"wide preview with collapsed sidebar");
var reopenGuard=new Signal.PreviewState();
for(int tick=0;tick<100;tick++){
    if(!reopenGuard.Step(tick*32,tick%4==3?fromPreview:fromChat))throw new Exception("flashed during preview refresh");
}
Check(!reopenGuard.Step(3200,closedColumn),"no flash over three seconds and restore on first full width");
var guard=new Signal.PreviewState();
Check(!guard.Step(0,false)&&!guard.Step(7000,false),"no pointer or dwell trigger");
Check(guard.Step(7010,true),"immediate avoidance on confirmed panel");
Check(guard.Step(7040,null)&&guard.Step(7140,true),"ignore transient missing frame");
Check(guard.Step(7300,null)&&guard.Step(7410,null),"unavailable layout cannot toggle background");
Check(!guard.Step(8500,false)&&!guard.Step(8575,false),"start restoring on first confirmed close");
Check(guard.Step(8620,true)&&!guard.Step(8660,false)&&guard.Step(8700,true),"fast reopen cancels return");
guard.Reset();
Check(!guard.clear,"preview mode resets on window switch");
Check(Signal.ChatColumn(2560,1528,1.5,390,90,1460,1527),"split chat bounds");
Check(!Signal.ChatColumn(2560,1528,1.5,390,90,2560,1527)&&!Signal.ChatColumn(2560,1528,1.5,390,90,1440,330),"ignore full width chat and short messages");
Check(Signal.RightPane(2560,1528,1.5,1400,100,2559,1490),"right pane at high DPI");
Check(!Signal.RightPane(2560,1528,1.5,0,0,2560,1528)&&!Signal.RightPane(2560,1528,1.5,1160,50,2560,95),"ignore full renderer and narrow toolbar");
Check(Signal.ChatColumn(2560,1528,1.5,391,123,1141,1529)&&!Signal.ChatColumn(2560,1528,1.5,391,123,2561,1529),"maximized real preview open and close");
Check(Signal.ChatColumn(1675,1168,1.5,391,124,944,1170)&&!Signal.ChatColumn(1675,1168,1.5,391,124,1676,1170),"windowed real preview open and close");
Check(guard.Step(9000,true)&&guard.Step(9010,null)&&!guard.Step(9710,null),"lost renderer cannot leave art hidden indefinitely");
guard.Reset();
var fadePreview=t.GetMethod("FadePreview",flags);
var surface=(Canvas)t.GetField("plane",flags).GetValue(v);
fadePreview.Invoke(v,new object[]{true,true});
Check(surface.Opacity==0&&panel!=null,"art removed without hiding controls");
if(SystemParameters.ClientAreaAnimation){
    // Use the actual attached WPF clock. Offscreen windows do not guarantee
    // a compositor tick at the time a dispatcher timer runs.
    Func<System.Windows.Media.Animation.AnimationClock> beginFade=()=>
        (System.Windows.Media.Animation.AnimationClock)fadePreview.Invoke(v,new object[]{false,false});
    var fadeClock=beginFade();
    Check(fadeClock.Timeline.Duration.TimeSpan.TotalMilliseconds==200,"preview fade duration");
    var origin=System.Windows.Media.Animation.TimeSeekOrigin.BeginTime;
    fadeClock.Controller.SeekAlignedToLastTick(TimeSpan.FromMilliseconds(83),origin);
    double halfway=surface.Opacity;
    Console.WriteLine("Preview fade at 83 ms: {0}",halfway);
    Check(halfway>0&&halfway<1,"progressive opacity during preview return");
    fadePreview.Invoke(v,new object[]{true,true});
    Check(surface.Opacity==0,"reopening instantly cancels partial return");
    fadeClock=beginFade();
    fadeClock.Controller.SeekAlignedToLastTick(TimeSpan.FromMilliseconds(275),origin);
    Check(surface.Opacity==1,"opacity reaches configured strength");
}
fadePreview.Invoke(v,new object[]{false,true});
Check(surface.Opacity==1,"art restored without changing strength");
Check(Signal.IntroLength==8200&&Signal.PullEnd-Signal.PullStart==2550&&Signal.Settle-Signal.Hit==1650&&Signal.FadeChat==Signal.Settle&&Signal.IntroLength-Signal.FadeChat==400,"shorter pullback keeps five cuts and no hold before chat");
var gate=new Signal.OpeningGate();
var firstHost=new IntPtr(21);var replacement=new IntPtr(22);
Check(!gate.Stable(firstHost,0)&&!gate.Stable(replacement,110)&&!gate.Stable(replacement,230)&&gate.Stable(replacement,310),
      "startup waits for a stable foreground window after splash replacement");
gate.Started();
Check(gate.Retry(500,190)&&!gate.Stable(IntPtr.Zero,510)&&!gate.Stable(firstHost,800)&&gate.Stable(firstHost,1000),
      "early focus loss re-arms launch after foreground settles");
Check(!gate.Expired(1100)&&gate.Expired(15501),"no delayed replay after a long app switch");
gate.Started();
Check(!gate.Retry(1500,80),"limit recovery to one automatic retry");
var lateGate=new Signal.OpeningGate();lateGate.Started();
Check(!lateGate.Retry(9000,Signal.PullEnd),"never restart after camera lands");
var fast=new Signal.SplashClock{ready=true};
Check(fast.Time(1120)==1120&&fast.Time(6800)==6800,"normal time with ready host");
var slow=new Signal.SplashClock();
Check(slow.Time(500)==500&&slow.Time(2750)==1800,"pause only on logo");
slow.ready=true;
Check(slow.Time(2850)==1900&&slow.Time(7750)==6800,"continue without skipping eyes");
var missing=new Signal.SplashClock();
Check(missing.Time(4300)==1800&&missing.Time(4650)==2150&&missing.Time(9300)==6800,"bounded loading wait");
var replayClock=new Signal.SplashClock();replayClock.Begin(IntPtr.Zero,true);
Check(replayClock.Time(2150)==2150,"replay never waits");
var splashSurface=(Image)t.GetField("curtain",flags).GetValue(v);
var openingFlag=t.GetField("inOpening",flags);
openingFlag.SetValue(v,true);
foreach(var btn in new[]{System.Windows.Input.MouseButton.Left,System.Windows.Input.MouseButton.Right,System.Windows.Input.MouseButton.Middle}){
    foreach(var evt in new[]{System.Windows.Input.Mouse.PreviewMouseDownEvent,System.Windows.Input.Mouse.PreviewMouseUpEvent}){
        var click=new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,btn){RoutedEvent=evt};
        splashSurface.RaiseEvent(click);
        Check(click.Handled&&(bool)openingFlag.GetValue(v),"opening consumes "+btn+" "+evt.Name+" without skipping");
    }
}
openingFlag.SetValue(v,false);
var intro=t.GetMethod("IntroFrame",flags);
foreach(var dim in new[]{new Size(440,700),new Size(1280,800),new Size(2560,1080)}){
 foreach(double time in new double[]{0,202,250,319,390,515,610,775,885,942,1000,1060,1250,1530,1900,2270,2550,3060,3110,3130,3170,3198,3250,3320,3420,3490,3526,3630,3750,3830,3890,3980,4170,4570,4720,4800,4910,4970,5025,5080,5130,5210,5290,5320,5400,5670,6000,6080,6200,6250,6280,6300,6320,6400,6550,6800,7000,7210,7620,7800,8100,8350,8500}){
   var image=(System.Windows.Media.DrawingImage)intro.Invoke(v,new object[]{time,dim.Width,dim.Height});
   Check(Math.Abs(image.Width-dim.Width)<.01 && Math.Abs(image.Height-dim.Height)<.01,"opening frame "+time+" "+dim);
 }
}
Func<double,Int32Rect,int> litPixels=(time,rect)=>{
    var sceneImage=(System.Windows.Media.DrawingImage)intro.Invoke(v,new object[]{time,960.0,600.0});
    var canvas=new System.Windows.Media.DrawingVisual();
    using(var dc=canvas.RenderOpen())dc.DrawImage(sceneImage,new Rect(0,0,960,600));
    var snapshot=new System.Windows.Media.Imaging.RenderTargetBitmap(960,600,96,96,System.Windows.Media.PixelFormats.Pbgra32);
    snapshot.Render(canvas);
    byte[] region=new byte[rect.Width*rect.Height*4];
    snapshot.CopyPixels(rect,region,rect.Width*4,0);
    int n=0;for(int i=2;i<region.Length;i+=4)if(region[i]>36)n++;
    return n;
};
Check(litPixels(1890,new Int32Rect(390,210,180,180))>300,"logo remains visible during extra hold");
Check(litPixels(3000,new Int32Rect(10,120,930,360))==0,"closed eyelashes have no pale edge");
var shutImage=(System.Windows.Media.DrawingImage)intro.Invoke(v,new object[]{3000.0,960.0,600.0});
var shutView=new System.Windows.Media.DrawingVisual();
using(var ctx=shutView.RenderOpen())ctx.DrawImage(shutImage,new Rect(0,0,960,600));
var shutShot=new System.Windows.Media.Imaging.RenderTargetBitmap(960,600,96,96,System.Windows.Media.PixelFormats.Pbgra32);
shutShot.Render(shutView);
byte[] shutBytes=new byte[960*600*4];shutShot.CopyPixels(shutBytes,960*4,0);
int darkL=0,darkR=0;
for(int pos=0;pos<shutBytes.Length;pos+=4){
    if(shutBytes[pos]<14&&shutBytes[pos+3]==255){if((pos/4)%960<480)darkL++;else darkR++;}
}
Check(darkL>300&&darkR>300,"both closed eyelash silhouettes remain darker than the background");
Check(litPixels(Signal.PullEnd,new Int32Rect(740,519,220,76))>4500,"gown continues below original crop");
var lashImage=(System.Windows.Media.DrawingImage)intro.Invoke(v,new object[]{2800.0,960.0,600.0});
var lashView=new System.Windows.Media.DrawingVisual();
using(var ctx=lashView.RenderOpen())ctx.DrawImage(lashImage,new Rect(0,0,960,600));
var lashPixels=new byte[960*600*4];
var lashShot=new System.Windows.Media.Imaging.RenderTargetBitmap(960,600,96,96,System.Windows.Media.PixelFormats.Pbgra32);
lashShot.Render(lashView);lashShot.CopyPixels(lashPixels,960*4,0);
int blackLeft=0,blackRight=0;
for(int i=0;i<lashPixels.Length;i+=4){
    if(lashPixels[i]+lashPixels[i+1]+lashPixels[i+2]==0&&lashPixels[i+3]==255){
        if((i/4)%960<480)blackLeft++;else blackRight++;
    }
}
Check(blackLeft>1000&&blackRight>1000,"both eyelash silhouettes contain opaque neutral black");
// The portrait must stay fully hidden through the first blink.
var sf=BindingFlags.NonPublic|BindingFlags.Static;
Func<string,double,double> sample=(name,ms)=>Convert.ToDouble(t.GetMethod(name,sf).Invoke(null,new object[]{ms}));
// Simulate delayed compositor callbacks during a cold start. Check the
// values sent to the renderer, not just ideal moments on a stopwatch.
foreach(int hz in new[]{24,60,144}){
    var steady=new Signal.SplashClock{ready=true};
    for(int frame=0;frame<=hz*9;frame++){
        double time=frame*1000.0/hz;
        if(Math.Abs(steady.FrameTime(time)-time)>.001)throw new Exception("opening slowed at "+hz+" Hz");
    }
    Check(true,"normal opening timing at "+hz+" Hz");
}
foreach(int delay in new[]{180,510,1200}){
    var delayed=new Signal.SplashClock();
    double frameTime=0;
    int closedFrames=0,closingFrames=0,liftingFrames=0;
    bool stalled=false;
    int burstCount=0,prevBand=0;
    for(int tick=0;tick<900&&frameTime<Signal.IntroLength;tick++){
        if(tick==171)delayed.ready=true;
        if(frameTime>=(delay==180?2930:2780))stalled=true;
        double next=delayed.FrameTime(tick*1000.0/60+(stalled?delay:0));
        if(next<frameTime)throw new Exception("opening clock reversed");
        frameTime=next;
        int band=Signal.Pulse(next,true);
        if(prevBand==0&&band!=0)burstCount++;
        prevBand=band;
        if(next<Signal.BlinkStart||next>Signal.PullStart)continue;
        double lid=sample("LidPosition",next);
        if(lid>=.9999)closedFrames++;
        else if(lid>0){if(closedFrames==0)closingFrames++;else liftingFrames++;}
    }
    Check(closingFrames>=3&&closedFrames>=3&&liftingFrames>=3&&burstCount==2
        &&frameTime>=Signal.IntroLength,"automatic blink survives "+delay+" ms stall");
}
var lateFirstFrame=new Signal.SplashClock{ready=true};
Check(lateFirstFrame.FrameTime(4120)<=Signal.BlackEnd+50,"late first callback still starts with eyes");

int bursts=0,blinks=0,lastSignal=0;
bool wasClosed=true;
Check(sample("EyePower",2220)==0&&sample("LidPosition",2220)==1&&sample("LidPosition",2350)>.1&&sample("LidPosition",2475)==0,"black lead then open eyes");
for(int ms=0;ms<Signal.IntroLength;ms++){
    int band=Signal.Pulse(ms,true);
    bool closed=sample("LidPosition",ms)>.999;
    if(closed&&!wasClosed)blinks++;
    if(lastSignal==0&&band!=0)bursts++;
    if(Signal.Pulse(ms,false)!=0||(band!=0&&sample("LidPosition",ms)>0))throw new Exception("bad pulse timing");
    lastSignal=band;wasClosed=closed;
}
Check(blinks==1&&bursts==2,"two distinct pulses, one blink, no overlap, glitch setting respected");
Check(Signal.Pulse(2635,true)==2&&Signal.Pulse(3389,true)==5,"opposite pulses before and after blink");
Check(sample("LidPosition",3000)==1&&sample("LidPosition",3270)==0&&sample("FaceLight",3500)==0,"one blink before pullback");
Check(sample("FaceLight",3970)>0&&sample("DressLight",3970)==0&&sample("DressLight",5100)<.6&&sample("DressLight",6070)>.7,"eyes before face before clothing");
Check(Signal.PullEnd<Signal.Hit&&sample("ChatCover",Signal.PullEnd)==1,"clean portrait when zoom ends");
Check(sample("ChatCover",Signal.Settle)==1&&sample("ChatCover",Signal.IntroLength)==0,"final art settles before chat");
var arrivalMethod=t.GetMethod("DrawArrival",flags);
Func<double,byte[]> renderArrival=ms=>{
    var visual=new System.Windows.Media.DrawingVisual();
    using(var ctx=visual.RenderOpen())arrivalMethod.Invoke(v,new object[]{ctx,ms});
    var bmpArrival=new System.Windows.Media.Imaging.RenderTargetBitmap(1586,1586,96,96,System.Windows.Media.PixelFormats.Pbgra32);
    bmpArrival.Render(visual);
    var pixels=new byte[1586*1586*4];
    bmpArrival.CopyPixels(pixels,1586*4,0);
    return pixels;
};
Func<byte[],byte[],int,int,int> changed=(first,second,y,h)=>{
    int count=0;
    for(int row=y;row<y+h;row++)for(int col=800;col<1586;col++){
        int i=4*(row*1586+col);
        if(Math.Abs(first[i]-second[i])+Math.Abs(first[i+2]-second[i+2])>8)count++;
    }
    return count;
};
var cleanEnd=renderArrival(Signal.PullEnd);
var endArt=renderArrival(Signal.Settle);
t.GetMethod("PrepareMove",flags).Invoke(v,new object[]{t.GetField("neutralFrame",flags).GetValue(v)});
var panCache=t.GetField("moveCache",flags).GetValue(v);
var panReady=panCache.GetType().GetField("ready",flags);
Check(System.Threading.SpinWait.SpinUntil(()=>(bool)panReady.GetValue(panCache),5000),"frozen camera cache prepared");
t.GetMethod("ReleaseMove",flags).Invoke(v,null);
Check(t.GetField("moveCache",flags).GetValue(v)==null,"camera cache released on handoff");
var whole=(System.Windows.Media.Imaging.BitmapSource)t.GetField("master",flags).GetValue(v);
Check(whole.PixelWidth==1586&&whole.PixelHeight==1586,"complete square illustration");
var bodyPixels=new byte[1586*4*650];
whole.CopyPixels(new Int32Rect(0,860,1586,650),bodyPixels,1586*4,0);
foreach(string artName in new[]{"neutralFrame","shiftFrame"}){
    var layer=(System.Windows.Media.Imaging.BitmapSource)t.GetField(artName,flags).GetValue(v);
    var actual=new byte[bodyPixels.Length];
    layer.CopyPixels(new Int32Rect(0,860,1586,650),actual,1586*4,0);
        if(artName=="neutralFrame")
        Check(System.Linq.Enumerable.SequenceEqual(bodyPixels,actual),"unshifted gown preserves the original");
    else{
        Check(changed(cleanEnd,endArt,870,150)>8000&&changed(cleanEnd,endArt,1140,120)>4800&&changed(cleanEnd,endArt,1330,160)>3000,"static split extends from shoulders through waist");
        var fullArt=t.GetMethod("FullPortrait",flags);
        var headKey=t.GetField("shiftKey",flags).GetValue(v);
        t.GetField("split",flags).SetValue(v,0);
        var unshiftedBody=(System.Windows.Media.Imaging.BitmapSource)fullArt.Invoke(v,new object[]{headKey,true});
        unshiftedBody.CopyPixels(new Int32Rect(0,860,1586,650),actual,1586*4,0);
        Check(System.Linq.Enumerable.SequenceEqual(bodyPixels,actual),"zero split restores every dress pixel");
        t.GetField("split",flags).SetValue(v,100);
    }
}
// The moving camera must not alter the source coordinates within a held cut.
Action<int,int,int,int> traceLine=(time,y,dx,dy)=>{
    var frame=renderArrival(time);
    var basis=time<6864?cleanEnd:endArt;
    for(int x=975;x<1390;x++)for(int c=0;c<3;c++){
        int sx=(1586+x+dx+(1-c)*(dx/48))%1586;
        if(frame[4*(y*1586+x)+c]!=basis[4*((y+dy)*1586+sx)+c])
            throw new Exception("wrong source at "+time+" row "+y);
    }
    Check(true,"independent slab at "+time+" row "+y+" offset "+dx);
};
traceLine(4460,210,54,1);traceLine(4493,210,54,1);traceLine(4494,210,-116,-2);
traceLine(4542,210,28,0);traceLine(4572,210,0,0);
traceLine(5420,130,335,-7);traceLine(5470,130,-125,2);traceLine(5540,130,81,-1);
traceLine(6150,690,56,1);traceLine(6195,690,-44,-1);traceLine(6250,690,23,0);
traceLine(6810,720,1110,25);traceLine(6863,720,1110,25);traceLine(6864,720,-818,-18);
traceLine(6940,720,318,7);traceLine(6990,720,0,0);
traceLine(7600,400,0,0);traceLine(7655,400,158,3);traceLine(7737,500,-399,9);
traceLine(7700,720,1320,30);traceLine(7740,400,0,0);traceLine(7800,720,0,0);
Check(Signal.PupilWidth(2390)>1.5&&Signal.PupilWidth(2632)<.9&&Signal.PupilWidth(3099)>1.6&&Signal.PupilWidth(3306)<.8&&Math.Abs(Signal.PupilWidth(3500)-1)<.001,"pupils dilate, contract and recover after blink");
var roomy=Signal.ChatBounds(1920,1200,0,0,true);var crop=Signal.ChatBounds(1920,1200,0,0,false);
Check(roomy[3]>=crop[3]*1.5&&roomy[1]==crop[1]&&roomy[2]==crop[2],"full dress without moving face");
foreach(int screenW in new[]{1366,1920,2560,3440}){
    foreach(int screenH in new[]{768,1080,1440,1600}){
        for(int n=0;n<9;n++){
            var oldRect=Signal.ChatBounds(screenW,screenH,n%3,n/3,false);
            var newRect=Signal.ChatBounds(screenW,screenH,n%3,n/3,true);
            var wingRect=Signal.OverlayBounds(screenW,screenH,n%3,n/3,true);
            if(wingRect[0]<0||wingRect[0]+wingRect[2]!=screenW||wingRect[1]!=newRect[1]||
                wingRect[3]!=newRect[3]||Math.Abs(wingRect[2]*1586.0/1954-oldRect[2]/.52)>1)
                throw new Exception("wings moved the face or expanded past the client");
            if(newRect[3]<oldRect[3]||newRect[3]+newRect[1]>screenH||oldRect[0]!=newRect[0]||oldRect[1]!=newRect[1]||oldRect[2]!=newRect[2])
                throw new Exception("portrait bounds changed the anchor or extended past the client");
        }
    }
}
Check(true,"144 extended dress layouts respect the client and original anchor");
int zoomHits=0,arrivalHits=0,lastCut=-1;
var heldFrames=new int[5];
for(int time=Signal.PullStart;time<Signal.IntroLength;time++){
    int cut=Signal.CutAt(time);
    if(cut>=0){
        if(cut!=lastCut){
            if(time<Signal.PullEnd)zoomHits++;
            else arrivalHits++;
        }
        heldFrames[cut]++;
    }
    lastCut=cut;
}
Check(zoomHits==2&&arrivalHits==3,"two camera cuts followed by three transition cuts");
Check(String.Join(",",heldFrames)=="112,138,136,180,200","short cuts on unchanged intro clock");
Check(sample("ChatCover",Signal.Hit+1670)<1&&sample("ChatCover",Signal.Hit+2050)==0,"no hold after last glitch");
foreach(int gapTime in new[]{4459,4572,5419,5558,6050,6149,6286,6809,6990,7599,7800})
    Check(changed(renderArrival(gapTime),gapTime<6864?cleanEnd:endArt,0,1586)==0,"no residual offset at "+gapTime);
foreach(int start in new[]{4460,5420,6150,6810,7600}){
    var firstPose=renderArrival(start);
    var fixedPose=renderArrival(start+31);
    Check(changed(firstPose,fixedPose,0,1586)==0,"frame holds without sliding "+start);
}
var splitRow=renderArrival(7700);
var edges=new System.Collections.Generic.HashSet<int>();
foreach(int y in new[]{32,192,254,346,374,450,485,608,673,845,916,1062,1126,1260,1310,1460}){
    int first=0;
    for(;first<1586;first++){
        int i=(y*1586+first)*4;
        if(splitRow[i]!=endArt[i]||splitRow[i+1]!=endArt[i+1]||splitRow[i+2]!=endArt[i+2])break;
    }
    if(first<1586)edges.Add(first);
}
Check(edges.Count>=9&&System.Linq.Enumerable.Max(edges)-System.Linq.Enumerable.Min(edges)>350,"staggered leading edges in actual frame");
Check(changed(splitRow,endArt,0,28)==0&&changed(splitRow,endArt,1494,92)==0,"outside strips remain fixed");
foreach(int y in new[]{70,280,380,490,680,910,1130,1360})
    Check(changed(splitRow,endArt,y,58)>2000,"wide independent displacement at "+y);
var plan=t.GetMethod("PlanArrival",flags);
var gains=(int[])t.GetField("beatGain",flags).GetValue(v);
for(int pass=0;pass<64;pass++){
    plan.Invoke(v,null);
    int p1=56*gains[0],p2=1110*gains[1],p3=1320*gains[2];
    if(p1*17>=p2||p2*1.19>=p3||p1*22>=p3||p2<=92600||p3>132000)throw new Exception("replay accents collapsed");
}
Check(true,"replays preserve three distinct amplitudes and both strong hits exceed old limit");
for(int i=0;i<3;i++)gains[i]=100;
Check(changed(cleanEnd,endArt,370,90)>0,"cyan split arrives after zoom");
var animated=t.GetMethod("AnimateArrival",flags);
t.GetField("tearOn",flags).SetValue(v,false);
Check(!(bool)animated.Invoke(v,null),"arrival respects signal toggle");
t.GetField("tearOn",flags).SetValue(v,true);
t.GetField("shift",flags).SetValue(v,false);
Check((bool)animated.Invoke(v,null)&&changed(renderArrival(4460),cleanEnd,0,1586)>0,"local cuts work independently of chromatic separation");
t.GetField("shift",flags).SetValue(v,true);
Check(changed(endArt,renderArrival(Signal.FadeChat),0,992)==0,"settled image is stable while fading");
var boundsMethod=t.GetMethod("Bounds",sf);
int alignmentCases=0;
double maxDistance=0;
foreach(var screen in new[]{new Size(440,700),new Size(1280,800),new Size(1920,1200),new Size(2560,1528),new Size(1919,997),new Size(3440,1440),new Size(3840,2160)})
foreach(var zoom in new[]{1.0,1.25,1.5,1.75,2.0}){
 int width=(int)screen.Width,height=(int)screen.Height;
 if(width<440*zoom||height<330*zoom)continue;
 for(int sz=0;sz<3;sz++)for(int pos=0;pos<3;pos++){
    var bounds=(int[])boundsMethod.Invoke(null,new object[]{width,height,sz,pos});
    var camera=Signal.Camera(Signal.PullEnd,width,height,zoom,sz,pos);
    if(camera!=Signal.Camera(Signal.IntroLength,width,height,zoom,sz,pos))throw new Exception("camera moved during fade");
    foreach(var eyePos in new[]{new Point(1156,439),new Point(1321,395)}){
        var actual=camera.Transform(eyePos);
        double x=width-(1586-eyePos.X)*bounds[2]/.52/1586.0;
        double y=bounds[1]+eyePos.Y*bounds[3]/992.0;
        maxDistance=Math.Max(maxDistance,(new Point(actual.X*zoom,actual.Y*zoom)-new Point(x,y)).Length);
    }
    alignmentCases++;
 }
}
Check(maxDistance<.001,"endpoint matches background in "+alignmentCases+" layouts; max error in pixels "+maxDistance);
var gap=t.GetMethod("Gap",flags);
for(int k=0;k<250;k++){var ms=(int)gap.Invoke(v,null);if(ms<6000||ms>7000)throw new Exception("wrong gap");}
Check(true,"tear intervals 6000 to 7000 ms");
int lastOffset=0;
for(int cycle=0;cycle<48;cycle++){
    t.GetMethod("PlanTear",flags).Invoke(v,null);
    int amp=Math.Abs((int)t.GetField("bandOffset",flags).GetValue(v));
    if(amp<2||amp>10||(amp>3&&amp<8)||(cycle>0&&((lastOffset>3)==(amp>3))))throw new Exception("ambient accents repeated");
    lastOffset=amp;
}
Check(true,"ambient tear alternates narrow and strong offsets");
var baseGown=(System.Windows.Media.Imaging.BitmapSource)t.GetField("shiftFrame",flags).GetValue(v);
var liveGown=(Image)t.GetField("dress",flags).GetValue(v);
t.GetField("dressBase",flags).SetValue(v,baseGown);
t.GetField("stillFrame",flags).SetValue(v,t.GetField("shifted",flags).GetValue(v));
t.GetMethod("PlanTear",flags).Invoke(v,null);
liveGown.Source=(System.Windows.Media.ImageSource)t.GetMethod("DressTear",flags).Invoke(v,new object[]{7.0});
var gownVisual=new System.Windows.Media.DrawingVisual();
using(var ctx=gownVisual.RenderOpen())ctx.DrawImage(liveGown.Source,new Rect(0,0,1586,1586));
var gownBmp=new System.Windows.Media.Imaging.RenderTargetBitmap(1586,1586,96,96,System.Windows.Media.PixelFormats.Pbgra32);
gownBmp.Render(gownVisual);
var tornGown=new byte[endArt.Length];gownBmp.CopyPixels(tornGown,1586*4,0);
Check(changed(tornGown,endArt,850,330)>30&&changed(tornGown,endArt,1190,282)>30&&changed(tornGown,endArt,760,85)==0,"ambient tears affect bodice and waist while collar stays fixed");
t.GetMethod("ClearBeat",flags).Invoke(v,null);
Check(liveGown.Source==baseGown,"ambient tear restores exact cached dress");
var motion=(ToggleButton)panel.FindName("Motion");
var read=(ToggleButton)panel.FindName("Reading");
var readLevel=(Slider)panel.FindName("ReadLevel");
var lights=t.GetMethod("SyncLights",flags);
Func<bool> active=()=> (bool)t.GetField("playing",flags).GetValue(v);
var renderHost=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,ShowInTaskbar=false,ShowActivated=false,Left=-80,Top=-80,Width=8,Height=8,Background=System.Windows.Media.Brushes.Transparent};
renderHost.Show();v.Opacity=1;
lights.Invoke(v,null);
Check(active()==SystemParameters.ClientAreaAnimation,"lighting respects system animation preference");
v.Opacity=0;lights.Invoke(v,null);Check(!active(),"hidden scene pauses lights");
v.Opacity=1;
t.GetMethod("ToggleReading",flags).Invoke(v,null);lights.Invoke(v,null);
Check(!active()&&read.IsChecked==true&&sw.IsEnabled==false&&sw.IsChecked==true,"reading pauses lights and keeps split setting");
Check(t.GetMethod("ActiveArt",flags).Invoke(v,null)==t.GetMethod("CleanArt",flags).Invoke(v,null),"reading removes shifted image");
readLevel.Value=7;
motion.IsChecked=false;motion.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
var v3=new Signal(true);
Check((int)t.GetField("readLevel",flags).GetValue(v3)==7 && !(bool)t.GetField("dynamicLight",flags).GetValue(v3),"reading level and animation switch persisted");v3.Close();
t.GetMethod("ToggleReading",flags).Invoke(v,null);lights.Invoke(v,null);
Check(!active()&&read.IsChecked==false&&sw.IsEnabled&&sw.IsChecked==true,"reading exit preserves motion off");
Check(t.GetMethod("ActiveArt",flags).Invoke(v,null)==t.GetMethod("RenderArt",flags).Invoke(v,new object[]{100}),"reading exit restores shifted image");
motion.IsChecked=true;motion.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));lights.Invoke(v,null);
Check(active()==SystemParameters.ClientAreaAnimation,"animation resumes");
if(active()){
    var clock=Stopwatch.StartNew();
    var frame=new System.Windows.Threading.DispatcherFrame();
    var sampler=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(60)};
    Canvas[] layers=Array.ConvertAll(new[]{"irisLight","silverLight","rubyLight","sleeveLight","stitchLight"},key=>(Canvas)t.GetField(key,flags).GetValue(v));
    double[] peaks=new double[5],when=new double[5];
    sampler.Tick+=delegate{
        for(int j=0;j<5;j++)if(layers[j].Opacity>peaks[j]){
            peaks[j]=layers[j].Opacity;when[j]=clock.Elapsed.TotalSeconds;
        }
        if(clock.Elapsed.TotalSeconds>8.7){sampler.Stop();frame.Continue=false;}
    };
    sampler.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);
    Console.WriteLine("Light peaks {0:F2}, {1:F2}, {2:F2} s at {3:F2} / {4:F2} / {5:F2}",when[0],when[1],when[2],peaks[0],peaks[1],peaks[2]);
    Check(peaks[0]>.31&&peaks[1]>.5&&peaks[2]>.68&&when[0]<when[1]&&when[1]<when[2],"three timed highlights");Check(peaks[4]>.24&&peaks[4]<peaks[3]&&peaks[3]<peaks[2]&&when[2]<when[3]&&when[3]<when[4],"light softens down sleeve and embroidery");
}
v.Opacity=0;lights.Invoke(v,null);
renderHost.Close();
var fadeControl=(Slider)panel.FindName("Fade");
Check(fadeControl.Value==fadeControl.Maximum,"default chat fade reaches the portrait");
fadeControl.Value=20;
var lineControl=(Slider)panel.FindName("Lines");
var liveMask=(Grid)t.GetField("scanHost",flags).GetValue(v);
var thumb=(Image)panel.FindName("Portrait");
Func<int,int> scanContrast=level=>{
    lineControl.Value=level;
    Check(thumb.OpacityMask==liveMask.OpacityMask,"live thumbnail mask at "+level);
    var probeLine=new Border{Background=System.Windows.Media.Brushes.White,OpacityMask=liveMask.OpacityMask};
    probeLine.Measure(new Size(10,80));probeLine.Arrange(new Rect(0,0,10,80));probeLine.UpdateLayout();
    var raster=new System.Windows.Media.Imaging.RenderTargetBitmap(10,80,96,96,System.Windows.Media.PixelFormats.Pbgra32);
    raster.Render(probeLine);var bgra=new byte[10*80*4];raster.CopyPixels(bgra,40,0);
    int min=255,max=0;
    for(int y=0;y<80;y++){int n=bgra[y*40+7];min=Math.Min(min,n);max=Math.Max(max,n);}
    return max-min;
};
int faint=scanContrast(0),medium=scanContrast(50),strong=scanContrast(100);
Check(faint==0&&medium>40&&strong>medium+40,"scan contrast increases at 0/50/100");
t.GetMethod("ApplyPanel",flags).Invoke(v,null);
t.GetMethod("ToggleReading",flags).Invoke(v,null);
Check(liveMask.OpacityMask==null&&thumb.OpacityMask==null&&!lineControl.IsEnabled,"reading suspends scan overlay");
surface.Measure(new Size(1232,1000));surface.Arrange(new Rect(0,0,1232,1000));
t.GetMethod("LayoutScene",flags).Invoke(v,null);
var readDress=liveGown.Source as System.Windows.Media.Imaging.BitmapSource;
Check(readDress!=null&&readDress.PixelHeight==1586&&liveGown.Opacity>0&&liveGown.Clip.Bounds.Bottom>990,
    "reading retains the whole winged dress");
var tipImage=(Image)t.GetField("tipImage",flags).GetValue(v);
Check(tipImage.Source!=null&&tipImage.Width>220&&tipImage.Opacity==liveGown.Opacity&&
    Math.Abs(tipImage.Width+liveGown.Width-1232)<1,"reading spans both wing surfaces without a gap");
var fadeStops=((System.Windows.Media.LinearGradientBrush)tipImage.OpacityMask).GradientStops;
Check(fadeStops.Count>=48&&fadeStops[0].Offset>.60&&fadeStops[0].Color.A==0&&fadeStops[1].Color.A<=1
    &&fadeStops[fadeStops.Count-1].Color.A==255,"soft fade starts inside the clip and reaches full strength");
t.GetMethod("ToggleReading",flags).Invoke(v,null);
Check(liveMask.OpacityMask!=null&&lineControl.Value==100&&lineControl.IsEnabled,"reading exit restores scan amount");
Func<double> fadeStart=()=>((System.Windows.Media.LinearGradientBrush)liveGown.OpacityMask).GradientStops[0].Offset;
Check(fadeStart()>.12&&fadeStart()<.22&&fadeControl.Value==20,"reading restores saved chat fade");
double priorFade=-1;
for(int pos=0;pos<=fadeControl.Maximum;pos++){
    fadeControl.Value=pos;
    double start=fadeStart();
    if(start<=priorFade||start-priorFade>.02&&pos>0)throw new Exception("fade boundary jumped or stopped");
    priorFade=start;
}
Check(fadeStart()>.61&&fadeStart()<.66,"one continuous fade clears the wing before the face");
var finalEdge=(System.Windows.Media.LinearGradientBrush)liveGown.OpacityMask;
Check(finalEdge.GradientStops[48].Offset<(1155.0+368)/1954,"left eye remains beyond soft edge");
t.GetMethod("ApplyPanel",flags).Invoke(v,null);
var fadeRestore=new Signal(true);
Check((int)t.GetField("fadeWidth",flags).GetValue(fadeRestore)==fadeControl.Maximum,"maximum chat fade survives restart");
fadeRestore.Close();
lineControl.Value=0;
Check(liveMask.OpacityMask==null&&thumb.OpacityMask==null,"no scan cost at zero");
Func<Signal,double,byte[]> eyeShot=(owner,ms)=>{
    var img=(System.Windows.Media.DrawingImage)intro.Invoke(owner,new object[]{ms,440.0,170.0});
    var view=new System.Windows.Media.DrawingVisual();
    using(var dc=view.RenderOpen())dc.DrawImage(img,new Rect(0,0,440,170));
    var eyeBmp=new System.Windows.Media.Imaging.RenderTargetBitmap(440,170,96,96,System.Windows.Media.PixelFormats.Pbgra32);
    eyeBmp.Render(view);var bytes=new byte[440*170*4];eyeBmp.CopyPixels(bytes,440*4,0);return bytes;
};
var hashes=new System.Collections.Generic.HashSet<int>();
var colorsSeen=new System.Collections.Generic.HashSet<int>();
var pulseSeen=new System.Collections.Generic.HashSet<int>();
for(int i=0;i<5;i++){
    var radio=(RadioButton)panel.FindName("Theme"+i);radio.IsChecked=true;radio.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    var restoredTheme=new Signal(true);
    Check((int)t.GetField("theme",flags).GetValue(restoredTheme)==i,"theme saved on selection "+i);
    var initialScene=(Image)t.GetField("scene",flags).GetValue(restoredTheme);
    Check(initialScene.Source==t.GetMethod("ActiveArt",flags).Invoke(restoredTheme,null),"themed from first frame "+i);
    var badgePixels=eyeShot(restoredTheme,510);
    for(int side=-1;side<=1;side+=2){
        int drawnWing=0;
        for(int row=64;row<107;row++)for(int offset=35;offset<76;offset++){
            int index=4*(row*440+220+side*offset);
            if(badgePixels[index]>45)drawnWing++;
        }
        Check(drawnWing>75,"visible opening wing "+side+" in theme "+i);
        // At minimum scale the root has to reach the outside loop on
        // both sides, even when using only pencil strokes.
        int emptyColumns=0;
        for(int offset=19;offset<=32;offset++){
            int peak=0;
            for(int row=77;row<=91;row++)
                peak=Math.Max(peak,(int)badgePixels[4*(row*440+220+side*offset)]);
            if(peak<24)emptyColumns++;
        }
        Check(emptyColumns==0,"no gap between knot and wing "+side+" in theme "+i);
    }
    var openEye=eyeShot(v,2790);
    Check(System.Linq.Enumerable.SequenceEqual(openEye,eyeShot(restoredTheme,2790)),"restart restores same opening eyes "+i);
    int pupilPixel=(75*440+300)*4;
    colorsSeen.Add(BitConverter.ToInt32(openEye,pupilPixel));
    if(i==1)Check(openEye[pupilPixel]>openEye[pupilPixel+2]&&openEye[pupilPixel+2]>openEye[pupilPixel+1],"purple iris after switching from red");
    if(i!=3){
        var plainGaze=(System.Windows.Media.Imaging.BitmapSource)t.GetMethod("CleanArt",flags).Invoke(restoredTheme,null);
        t.GetField("shift",flags).SetValue(restoredTheme,true);
        foreach(int amount in new[]{50,100}){
            t.GetField("split",flags).SetValue(restoredTheme,amount);
            var offsetGaze=(System.Windows.Media.Imaging.BitmapSource)t.GetMethod("ActiveArt",flags).Invoke(restoredTheme,null);
            foreach(var zone in new[]{new Int32Rect(1137,432,37,17),new Int32Rect(1303,388,37,17)}){
                var noSplit=new byte[zone.Width*zone.Height*4];var withSplit=new byte[noSplit.Length];
                plainGaze.CopyPixels(zone,noSplit,zone.Width*4,0);
                offsetGaze.CopyPixels(zone,withSplit,zone.Width*4,0);
                Check(System.Linq.Enumerable.SequenceEqual(noSplit,withSplit),"registered iris "+i+" strength "+amount+" at "+zone.X);
                if(i==4){
                    int inkCount=0;
                    for(int p=3;p<noSplit.Length;p+=4)if(noSplit[p]>80)inkCount++;
                    Check(inkCount>10&&inkCount<zone.Width*zone.Height*.8,"ink slit visible with no solid fill");
                }
            }
        }
    }
    if(i==3){
        var originalEyes=(System.Windows.Media.Imaging.BitmapSource)t.GetMethod("CleanArt",flags).Invoke(restoredTheme,null);
        foreach(int eye in new[]{0,1}){
            var drawn=(System.Windows.Media.Drawing)t.GetMethod("EyeInk",flags).Invoke(restoredTheme,new object[]{eye,2790.0});
            var moving=(System.Windows.Media.Drawing)t.GetMethod("EyeInk",flags).Invoke(restoredTheme,new object[]{eye,2390.0});
            Check(VectorEye(drawn)&&VectorEye(moving),"snow iris and catchlight are vector paths "+eye);
            var a0=EyePixels(drawn);var a1=EyePixels(moving);
            int moved=0,outside=0;
            for(int px=0;px<a0.Length;px+=4)if(BitConverter.ToInt32(a0,px)!=BitConverter.ToInt32(a1,px)){
                moved++;
                int x=px/4%1280;
                if(Math.Abs(x-(eye==0?390:1040))>55)outside++;
            }
            Check(moved>100&&outside==0,"snow dilation stays local "+eye);
        }
        foreach(int amount in new[]{0,50,100}){
            t.GetField("split",flags).SetValue(restoredTheme,amount);
            var headSnow=t.GetMethod("ActiveArt",flags).Invoke(restoredTheme,null);
            var fullSnow=(System.Windows.Media.Imaging.BitmapSource)t.GetMethod("FullPortrait",flags).Invoke(restoredTheme,new object[]{headSnow,true});
            var anchorColor=new byte[4];
            var activeColor=new byte[4];
            foreach(var irisPoint in new[]{new Point(1154,445),new Point(1332,395)}){
                var rectIris=new Int32Rect((int)irisPoint.X,(int)irisPoint.Y,1,1);
                originalEyes.CopyPixels(rectIris,anchorColor,4,0);
                fullSnow.CopyPixels(rectIris,activeColor,4,0);
                Check(System.Linq.Enumerable.SequenceEqual(anchorColor,activeColor)&&activeColor[2]-activeColor[1]>110,
                    "snow iris retains chroma through split "+amount+" at "+irisPoint);
            }
            var sampleSnow=new byte[4];
            Func<int,int,byte> coverage=(x,y)=>{
                fullSnow.CopyPixels(new Int32Rect(x,y,1,1),sampleSnow,4,0);return sampleSnow[3];
            };
            Check(coverage(1110,10)==0&&coverage(1570,40)==0&&coverage(875,240)==0
                &&coverage(454,439)==0&&coverage(875,1150)==0&&coverage(800,1040)==0&&coverage(890,1110)==0,"snow transparent between horns, outside hair and gown "+amount);
            Check(coverage(666,747)==255&&coverage(510,868)==255&&coverage(340,811)==255&&coverage(120,814)==255,
                "large wing reaches the outer portrait edge "+amount);
            var leftWing=(System.Windows.Media.Imaging.BitmapSource)t.GetMethod("WingTip",flags).Invoke(restoredTheme,new object[]{amount});
            var tipPixel=new byte[4];
            leftWing.CopyPixels(new Int32Rect(230,785,1,1),tipPixel,4,0);
            Check(leftWing.PixelWidth==368&&tipPixel[3]>240,"snow wing extends outside original square "+amount);
            leftWing.CopyPixels(new Int32Rect(20,100,1,1),tipPixel,4,0);
            Check(tipPixel[3]==0,"clear above extended wing "+amount);
            Check(coverage(1155,435)==255&&coverage(1319,390)==255&&coverage(1235,620)==255
                &&coverage(1235,1150)==255,"snow preserves pupils, jaw shadow and dress "+amount);
        }
        var paintBox=(Grid)t.GetField("picture",flags).GetValue(restoredTheme);
        paintBox.Width=1586;paintBox.Height=992;
        var boost=(Image[])t.GetField("eyes",flags).GetValue(restoredTheme);
        t.GetField("highlight",flags).SetValue(restoredTheme,true);
        var clipEyes=t.GetMethod("ClipIrisLight",flags);
        clipEyes.Invoke(restoredTheme,new object[]{0.0});
        Check(boost[0].Clip.FillContains(new Point(1155,440))&&boost[1].Clip.FillContains(new Point(1323,397)),
            "snow iris boost reaches both pupils");
        clipEyes.Invoke(restoredTheme,new object[]{1.0});
        Check(boost[0].Clip.GetArea()<1&&boost[1].Clip.GetArea()<1,"no iris light on shut eyelids");
        t.GetField("reading",flags).SetValue(restoredTheme,true);
        clipEyes.Invoke(restoredTheme,new object[]{0.0});
        Check(boost[0].Clip==null&&boost[1].Clip==null,"no snow boost clip in reading mode");
        var sampleColor=new byte[4];
        var snowCamera=Signal.Camera(2790,440,170,1,1,1);
        foreach(var anchor in new[]{new Point(1154,445),new Point(1332,395)}){
            originalEyes.CopyPixels(new Int32Rect((int)anchor.X,(int)anchor.Y,1,1),sampleColor,4,0);
            Point projected=snowCamera.Transform(anchor);
            int pos=4*((int)projected.Y*440+(int)projected.X);
            int d=0;
            for(int channel=0;channel<3;channel++)d=Math.Max(d,Math.Abs(sampleColor[channel]-openEye[pos+channel]));
            Check(d<=25&&openEye[pos+2]>openEye[pos+1]+70,"snow iris matches rose-violet artwork at "+anchor+" delta "+d);
        }
    }
    var pulsePixels=eyeShot(v,2650);
    pulseSeen.Add(BitConverter.ToInt32(pulsePixels,(69*440+248)*4));
    if(i>0){
        Check(GownColors(renderArrival(Signal.Settle),i),"palette preserved below shoulder after separation "+i);
        Check(GownColors(renderArrival(7700),i),"palette preserved below shoulder through tear "+i);
    }
    if(i==4){
        foreach(double moment in new[]{510.0,2650.0,2790.0,3000.0}){
            var lineShot=(System.Windows.Media.DrawingImage)intro.Invoke(restoredTheme,new object[]{moment,960.0,600.0});
            Check(TraceCount(lineShot.Drawing)>=6,"stable textured strokes without fill at "+moment);
        }
        Check(System.Linq.Enumerable.SequenceEqual(openEye,eyeShot(v,2791)),"ink texture stays fixed between identical poses");
        var inkBlink=(System.Windows.Media.DrawingImage)t.GetMethod("ClosedFrame",flags).Invoke(restoredTheme,new object[]{initialScene.Source,.7,true});
        Check(TraceCount(inkBlink.Drawing)>=2,"ink ambient blink uses strokes without skin patches");
        var still=renderArrival(Signal.Settle);
        Check(still[4*(240*1586+1176)+3]<40,"baked scan pattern does not fill ink hair");
    }
    restoredTheme.Close();
    var im=(System.Windows.Media.Imaging.BitmapSource)t.GetMethod("ActiveArt",flags).Invoke(v,null);
    var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();
    enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(im));
    using(var f=File.Create("art"+i+".png")){enc.Save(f);hashes.Add((int)f.Length);}
}
Check(hashes.Count==5&&colorsSeen.Count==5&&pulseSeen.Count==5,"five distinct themes, opening eyes and glitch accents");
t.GetMethod("ImportPicture",flags).Invoke(v,new object[]{Path.GetFullPath("Art/Signal.png")});
t.GetField("theme",flags).SetValue(v,0);t.GetField("lines",flags).SetValue(v,32);t.GetField("split",flags).SetValue(v,55);
var original=t.GetMethod("ActiveArt",flags).Invoke(v,null);
t.GetField("focus",flags).SetValue(v,70);
Check(original!=t.GetMethod("ActiveArt",flags).Invoke(v,null),"custom crop");
t.GetField("anchorX",flags).SetValue(v,7500);t.GetField("anchorY",flags).SetValue(v,1500);
t.GetField("reading",flags).SetValue(v,true);
t.GetMethod("Save",flags).Invoke(v,null);
Check(panel.FindName("HiddenButton")==null,"no hide toggle on settings card");
var legacy=File.ReadAllText("preferences.txt").Split(',');
Array.Resize(ref legacy,22);legacy[16]="1";legacy[17]="0";legacy[18]="7";
File.WriteAllText("preferences.txt",String.Join(",",legacy));
var copy=new Signal(true);
Check((bool)t.GetField("avoidPreview",flags).GetValue(copy),"legacy profile enables avoidance");var state=(int[])t.GetMethod("State",flags).Invoke(copy,null);
Check(state[9]==0&&state[10]==0&&(int)t.GetField("readLevel",flags).GetValue(copy)==7,"legacy hidden flag ignored without shifting motion or reading strength");
state[9]=1;
t.GetMethod("UseState",flags).Invoke(copy,new object[]{state});
Check(((int[])t.GetMethod("State",flags).Invoke(copy,null))[9]==0,"old controllers cannot hide launcher");
t.GetMethod("Save",flags).Invoke(copy,null);
Check(File.ReadAllText("preferences.txt").Split(',')[16]=="0","obsolete preference cleared on save");
Check((bool)t.GetField("manual",flags).GetValue(copy)&&(bool)t.GetField("reading",flags).GetValue(copy)&&(int)t.GetField("anchorY",flags).GetValue(copy)==1500,"image, reading and position persisted");
Check(t.GetMethod("ActiveArt",flags).Invoke(copy,null)!=null,"custom loads on restart");copy.Close();
try{t.GetMethod("ImportPicture",flags).Invoke(v,new object[]{Path.GetFullPath("preferences.txt")});return 5;}catch(TargetInvocationException){Check(true,"reject invalid import");}
((Button)panel.FindName("Reset")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
Check(!(bool)t.GetField("reading",flags).GetValue(v)&&!(bool)t.GetField("manual",flags).GetValue(v),"restore defaults");
panel.Close();
var fixture=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Top=20,Left=30,Width=1200,Height=760,Opacity=0,ShowActivated=false,ShowInTaskbar=false};
fixture.Show();
var host=new System.Windows.Interop.WindowInteropHelper(fixture).Handle;
t.GetField("probe",flags).SetValue(v,host);
t.GetMethod("BuildLauncher",flags).Invoke(v,null);
var button=(Button)t.GetField("launcherButton",flags).GetValue(v);
var pill=(Window)t.GetField("launcher",flags).GetValue(v);
pill.Opacity=0;
Action<IntPtr> place=h=>t.GetMethod("PlaceLauncher",flags).Invoke(v,new object[]{h});
place(host);
Check(pill.IsVisible&&!pill.ShowInTaskbar,"launcher visible without taskbar button");
var mark=(System.Windows.Shapes.Path)((StackPanel)button.Content).Children[0];
var normalMark=mark.Data;
t.GetField("reading",flags).SetValue(v,true);place(host);var readingMark=mark.Data;
Check(normalMark!=null&&readingMark!=normalMark&&mark.Stroke==button.Resources["Accent"],"launcher shows themed reading icon");
t.GetField("reading",flags).SetValue(v,false);place(host);
Check(mark.Data==normalMark,"launcher eye restored");
button.Measure(new Size(108,34));button.Arrange(new Rect(0,0,108,34));button.UpdateLayout();
var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(324,102,288,288,System.Windows.Media.PixelFormats.Pbgra32);
bmp.Render(button);png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
using(var f=File.Create("button.png"))png.Save(f);
t.GetField("dragging",flags).SetValue(v,true);
t.GetField("nextLayout",flags).SetValue(v,long.MaxValue);
button.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=System.Windows.Input.Mouse.LostMouseCaptureEvent});
Check(!(bool)t.GetField("dragging",flags).GetValue(v)&&(long)t.GetField("nextLayout",flags).GetValue(v)==0,"drag release resumes right-pane checks");
button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
Check(t.GetField("panel",flags).GetValue(v)==null,"drag release never opens panel");
button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
var card=(Window)t.GetField("panel",flags).GetValue(v);
Check(card!=null && (bool)t.GetField("docked",flags).GetValue(v),"opens chat card");
card.Opacity=0;Check(((Button)card.FindName("Stop")).Visibility==Visibility.Visible,"chat card offers exit");
t.GetMethod("PlaceDock",flags).Invoke(v,new object[]{host});place(host);
Check(mark.Data!=normalMark&&mark.Data!=readingMark&&button.Resources["Accent"]==card.Resources["Accent"],"launcher collapse mark and panel color agree");
Check(card.IsVisible&&System.Windows.Automation.AutomationProperties.GetName(button)=="收起调节卡","open caption");
button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
Check(t.GetField("panel",flags).GetValue(v)==null,"second click closes");
t.GetField("paused",flags).SetValue(v,true);place(host);
Check(pill.IsVisible&&System.Windows.Automation.AutomationProperties.GetName(button)=="夜瞳调节","button survives pause");
Check(mark.Data!=normalMark&&mark.Data!=readingMark,"launcher shows closed eye while paused");
button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
Check(t.GetField("panel",flags).GetValue(v)!=null&&(bool)t.GetField("paused",flags).GetValue(v),"launcher opens settings while background paused");
var toggle=t.GetMethod("ApplySwitch",flags);
toggle.Invoke(v,new object[]{false});place(host);
Check(!pill.IsVisible&&t.GetField("panel",flags).GetValue(v)==null&&(bool)t.GetField("nativeOff",flags).GetValue(v),"plugin off hides launcher");
toggle.Invoke(v,new object[]{true});place(host);
Check(pill.IsVisible&&!(bool)t.GetField("paused",flags).GetValue(v),"plugin on restores launcher and background");
place(IntPtr.Zero);Check(!pill.IsVisible,"hidden outside app");fixture.Close();v.Close();v2.Close();CheckPanelTools();return 0;
}catch(Exception e){Console.WriteLine(e);return 1;}}
}
