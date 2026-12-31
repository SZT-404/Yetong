using System;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

partial class Signal {
    const string channel=@"Local\YetongPluginV3";
    MemoryMappedFile ipc;
    EventWaitHandle ping,ack;
    bool docked,placing;
    IntPtr dockHost;
    int dx=int.MinValue,dy,dw,dh;
    // Follow only this plugin's per-user enabled flag. Never write host settings.
    bool nativeOff,hasSwitch;
    string configPath;
    long nextSwitchCheck,configStamp=-1;
    static bool? ReadSwitch(string file){
        try{
            using(var fs=new System.IO.FileStream(file,System.IO.FileMode.Open,System.IO.FileAccess.Read,
                     System.IO.FileShare.ReadWrite|System.IO.FileShare.Delete)){
                if(fs.Length>4*1024*1024)return null;
                using(var reader=new System.IO.StreamReader(fs)){
                    bool inPlugin=false; string line;
                    while((line=reader.ReadLine())!=null){
                        line=line.Trim();
                        if(line.Length==0||line[0]=='#')continue;
                        if(line[0]=='['){
                            if(inPlugin)return null;
                            int comment=line.IndexOf('#');
                            if(comment>=0)line=line.Substring(0,comment);
                            line=line.Replace(" ","").Replace("\t","");
                            inPlugin=line=="[plugins.\"yetong@yetong-desktop\"]"||line=="[plugins.'yetong@yetong-desktop']";
                        }else if(inPlugin){
                            int hash=line.IndexOf('#');if(hash>=0)line=line.Substring(0,hash);
                            int eq=line.IndexOf('=');
                            if(eq>0&&line.Substring(0,eq).Trim()=="enabled"){
                                var value=line.Substring(eq+1).Trim();
                                if(value=="true")return true;
                                if(value=="false")return false;
                                return null;
                            }
                        }
                    }
                }
            }
        }catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
        return null;
    }
    void ConnectSwitch(){
        if(!System.IO.File.Exists(System.IO.Path.Combine(root,".plugin")))return;
        string profile=Environment.GetEnvironmentVariable("CODEX_HOME");
        if(string.IsNullOrWhiteSpace(profile))profile=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
        if(!System.IO.Path.IsPathRooted(profile)||profile.StartsWith(@"\\",StringComparison.Ordinal))return;
        configPath=System.IO.Path.Combine(profile,"config.toml");
        PollSwitch();
    }
    void PollSwitch(){
        if(configPath==null||elapsed.ElapsedMilliseconds<nextSwitchCheck)return;
        nextSwitchCheck=elapsed.ElapsedMilliseconds+750;
        long stamp;
        try{stamp=System.IO.File.GetLastWriteTimeUtc(configPath).Ticks;}
        catch(System.IO.IOException){return;}catch(UnauthorizedAccessException){return;}
        if(stamp==configStamp)return;
        bool? current=ReadSwitch(configPath);
        if(current==null)return;
        configStamp=stamp;
        ApplySwitch(current.Value);
    }
    void ApplySwitch(bool on){
        bool waking=hasSwitch&&nativeOff&&on;
        hasSwitch=true;nativeOff=!on;
        if(nativeOff){
            openingPending=false;
            if(inOpening)FinishOpening();
            if(panel!=null)panel.Close();
        }
        if(waking){
            paused=false;Save();
            LayoutScene();
        }
        if(win!=IntPtr.Zero)Update();
    }
    void StartPlugin(){
        ipc=MemoryMappedFile.CreateOrOpen(channel,256);
        ping=new EventWaitHandle(false,EventResetMode.AutoReset,channel+"_ping");
        ack=new EventWaitHandle(false,EventResetMode.AutoReset,channel+"_ack");
    }
    void EndPlugin(){
        if(launcher!=null)launcher.Close();
        if(ping!=null)ping.Dispose();
        if(ack!=null)ack.Dispose();
        if(ipc!=null)ipc.Dispose();
    }
    // Keep slot 9 reserved for compatibility with older controllers.
    int[] State(){
        return new[]{strength,size,placement,paused?0:1,shift?1:0,highlight?1:0,quiet?1:0,theme,reading?1:0,0,dynamicLight?1:0,blinkOn?1:0,tearOn?1:0,openingOn?1:0};
    }
    void UseState(int[] a){
        strength=a[0];size=a[1];placement=a[2];paused=a[3]==0;
        shift=a[4]==1;highlight=a[5]==1;quiet=a[6]==1;theme=a[7];reading=a[8]==1;dynamicLight=a[10]==1;blinkOn=a[11]==1;tearOn=a[12]==1;openingOn=a[13]==1;
    }
    // One fixed-size settings message on the local desktop. No paths or commands are accepted.
    void ReadPlugin(){
        if(ping==null||!ping.WaitOne(0))return;
        using(var buffer=ipc.CreateViewAccessor()){
            int command=buffer.ReadInt32(0),status=0;
            try{
                if(nativeOff&&command!=0&&command!=4)status=5;
                else if(command==1||command==2){
                    var old=Snapshot();
                    var values=command==2?new[]{DefaultStrength,1,1,1,1,1,1,0,0,0,1,1,1,1}:State();
                    if(command==1)for(int j=0;j<(buffer.ReadInt32(44)==32?14:buffer.ReadInt32(44)==31?11:10);j++){
                        int v=buffer.ReadInt32(j>=11?128+4*(j-11):j==10?52:4+4*j);
                        if(j==9||v==-1)continue;
                        if(v<(j==0?6:0)||v>(j==0?52:j<3?2:j==7?4:1))throw new ArgumentException();
                        values[j]=v;
                    }
                    UseState(values);if(command==2)DefaultExtra();
                    if(!Save()){LoadSnapshot(old);status=2;}else DropUndo();
                    ClearBeat();
                    if(panel!=null)RefreshPanel();
                    LayoutScene();Update();
                }else if(command==3)OpenDock();
                else if(command==4){if(panel!=null&&docked)panel.Close();}
                else if(command==5){if(!CanMove())status=4;else if(!inOpening)Replay();}
                else if(command!=0)status=1;
            }catch(Exception){status=3;}
            buffer.WriteArray<int>(64,State(),0,11);
            buffer.WriteArray<int>(144,State(),11,3);
            buffer.Write(156,inOpening?1:0);buffer.Write(160,idleRunning?1:0);
            buffer.Write(164,nativeOff?0:1);buffer.Write(168,hasSwitch?1:0);
            buffer.Write(172,avoidPreview?1:0);buffer.Write(176,previewClear?1:0);
            buffer.Write(108,playing?1:0);
            buffer.Write(112,docked&&panel!=null?1:0);
            buffer.Write(116,status);
            buffer.Write(120,buffer.ReadInt32(48));
        }
        ack.Set();
    }
    Window launcher;
    Button launcherButton;
    TextBlock launcherLabel;
    bool movingLauncher;
    IntPtr launcherHost;
    int lx=int.MinValue,ly,lw,lh;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetCursorPos(out PointI pt);
    bool dragging,suppressDragClick;
    PointI dragStart;
    int startX,startY;
    static int Relative(int pos,int range){return Clamp((int)Math.Round(pos*10000.0/Math.Max(1,range)),0,10000);}
    void TrackDrag(){
        launcherButton.PreviewMouseLeftButtonDown+=delegate{
            dragging=suppressDragClick=false;GetCursorPos(out dragStart);startX=lx;startY=ly;
        };
        launcherButton.PreviewMouseMove+=delegate(object sender,System.Windows.Input.MouseEventArgs e){
            if(!launcherButton.IsMouseCaptured||e.LeftButton!=System.Windows.Input.MouseButtonState.Pressed)return;
            PointI pt,origin=new PointI();RectI client;
            if(!GetCursorPos(out pt)||!GetClientRect(launcherHost,out client)||!ClientToScreen(launcherHost,ref origin))return;
            int mx=pt.x-dragStart.x,my=pt.y-dragStart.y;
            if(!dragging&&Math.Abs(mx)+Math.Abs(my)<7)return;
            if(!dragging)layoutEpoch++;
            dragging=true;
            anchorX=Relative(startX+mx-origin.x,client.r-lw);
            anchorY=Relative(startY+my-origin.y,client.b-lh);
            PlaceLauncher(launcherHost);
        };
        launcherButton.LostMouseCapture+=delegate{
            if(!dragging)return;
            // Capture can end before WPF raises Click. Resume preview checks
            // immediately while ignoring only the click from this gesture.
            dragging=false;suppressDragClick=true;nextLayout=0;
            DropUndo();Save();
        };
    }
    static readonly Geometry eyeMark=PathOf("M1,10 Q9,-1 19,10 Q10,20 1,10 Z M10,6 Q7,10 10,14 Q13,10 10,6 Z");
    static readonly Geometry closedMark=PathOf("M1,8 Q10,18 19,8 M4,11 L2,14 M10,13 V16 M16,11 L18,14");
    static readonly Geometry bookMark=PathOf("M10,5 Q6,2 1,4 V16 Q6,14 10,17 Q14,14 19,16 V4 Q14,2 10,5 V17");
    static readonly Geometry closeMark=PathOf("M4,4 L16,16 M4,16 L16,4");
    int badgeState=-1;
    void StyleLauncher(bool open){
        int state=theme*4+(open?3:paused?2:reading?1:0);
        if(state==badgeState)return;
        badgeState=state;
        launcherButton.Resources["Accent"]=Look.control;
        launcherButton.Resources["Outline"]=Look.border;
        launcherButton.Resources["Surface"]=Look.header;
        launcherButton.Resources["Selected"]=Look.selection;
        var mark=(System.Windows.Shapes.Path)((StackPanel)launcherButton.Content).Children[0];
        mark.Data=open?closeMark:paused?closedMark:reading?bookMark:eyeMark;
    }
    void BuildLauncher(){
        launcher=new Window{
            Title="夜瞳调节",ShowInTaskbar=false,ShowActivated=false,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            AllowsTransparency=true,Background=Brushes.Transparent,
            WindowStartupLocation=WindowStartupLocation.Manual,UseLayoutRounding=true,
            Width=108,Height=34,Focusable=false
        };
        launcherButton=(Button)System.Windows.Markup.XamlReader.Parse(@"
<Button xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' FontFamily='Microsoft YaHei UI' FontSize='13'
 FontWeight='SemiBold' Foreground='#F1ECFF' Cursor='Hand' Focusable='False'
 AutomationProperties.AutomationId='YetongToggle'>
 <Button.Template>
  <ControlTemplate TargetType='Button'>
   <Border Name='body' BorderBrush='{DynamicResource Outline}' BorderThickness='1' Background='{DynamicResource Surface}' CornerRadius='16'>
    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
   </Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='body' Property='Background' Value='{DynamicResource Selected}'/><Setter TargetName='body' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='body' Property='Background' Value='{DynamicResource Outline}'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate>
 </Button.Template>
 <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
  <Path Width='20' Height='20' Margin='0,0,6,0' VerticalAlignment='Center' Stroke='{DynamicResource Accent}' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeThickness='1.6'/>
  <TextBlock Text='夜瞳调节' VerticalAlignment='Center'/>
 </StackPanel>
</Button>");
        launcherLabel=(TextBlock)((StackPanel)launcherButton.Content).Children[1];
        launcher.Content=launcherButton;StyleLauncher(false);TrackDrag();
        launcher.SourceInitialized+=delegate{
            var h=new WindowInteropHelper(launcher).Handle;
            SetWindowLong(h,-20,GetWindowLong(h,-20)|0x80|0x08000000);
        };
        launcherButton.PreviewMouseRightButtonUp+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){
            if(disposed||launcherHost==IntPtr.Zero)return;
            e.Handled=true;
            ToggleReading();
        };
        launcherButton.Click+=delegate{
            if(suppressDragClick){suppressDragClick=false;return;}
            if(dragging||disposed||launcherHost==IntPtr.Zero)return;
            if(docked&&panel!=null&&dockHost==launcherHost)panel.Close();
            else OpenDock(launcherHost);
            Update();
        };
    }
    void ToggleReading(){
        reading=!reading;
        if(!Save()){reading=!reading;return;}
        DropUndo();ClearBeat();
        if(panel!=null)RefreshPanel();
        LayoutScene();Update();
    }
    void PlaceLauncher(IntPtr host){
        if(movingLauncher||disposed)return;
        movingLauncher=true;
        try{
            RectI rect;PointI point=new PointI();
            double d=host==IntPtr.Zero?1:Math.Max(1,GetDpiForWindow(host)/96.0);
            if(nativeOff||host==IntPtr.Zero||IsIconic(host)||!GetClientRect(host,out rect)||
                !ClientToScreen(host,ref point)||rect.r<330*d||rect.b<215*d){
                launcherHost=IntPtr.Zero;
                if(launcher!=null&&launcher.IsVisible)launcher.Hide();
                return;
            }
            if(launcher==null)BuildLauncher();
            launcherHost=host;
            bool open=docked&&panel!=null&&panel.IsVisible&&dockHost==host;
            StyleLauncher(open);
            string caption=open?"收起调节卡":reading?"阅读模式":"夜瞳调节";
            if(launcherLabel.Text!=caption||launcherButton.ToolTip==null){
                launcherLabel.Text=caption;
                launcherButton.ToolTip=open?"收起夜瞳调节卡":reading?"右键退出阅读模式，左键打开调节卡":"左键调节，右键阅读，按住可拖动";
                System.Windows.Automation.AutomationProperties.SetName(launcherButton,caption);
            }
            int w=(int)Math.Round(108*d),h=(int)Math.Round(34*d);
            int x=point.x+rect.r-w-(int)Math.Round(22*d),y=point.y+(int)Math.Round(100*d);
            if(anchorX>=0&&anchorY>=0){x=point.x+(int)Math.Round((rect.r-w)*anchorX/10000.0);y=point.y+(int)Math.Round((rect.b-h)*anchorY/10000.0);}
            if(!launcher.IsVisible||lx!=x||ly!=y||lw!=w||lh!=h){
                if(!launcher.IsVisible){
                    launcher.Left=x/d;launcher.Top=y/d;
                    launcher.Show();
                }
                var btn=new WindowInteropHelper(launcher).Handle;
                SetWindowPos(btn,IntPtr.Zero,x,y,w,h,0x14);
                lx=x;ly=y;lw=w;lh=h;
            }
            var handle=new WindowInteropHelper(launcher).Handle;
            var anchor=open?new WindowInteropHelper(panel).Handle:Opacity>0?win:host;
            var before=GetWindow(anchor,3);
            if(before!=handle){
                if(before!=IntPtr.Zero&&(GetWindowLong(before,-20)&8)!=0)before=IntPtr.Zero;
                SetWindowPos(handle,before,0,0,0,0,0x13);
            }
        }finally{movingLauncher=false;}
    }
    void OpenDock(IntPtr requested=default(IntPtr)){
        if(nativeOff)return;
        if(panel!=null&&!docked)panel.Close();
        var active=GetForegroundWindow();
        dockHost=requested!=IntPtr.Zero?requested:active!=IntPtr.Zero&&Client(active)?active:lifetime.Current;
        if(panel==null){
            BuildPanel();
            docked=true;dx=int.MinValue;
            panel.ShowInTaskbar=false;panel.ShowActivated=false;
            panel.WindowStyle=WindowStyle.None;panel.ResizeMode=ResizeMode.NoResize;
            panel.WindowStartupLocation=WindowStartupLocation.Manual;
            panel.SizeToContent=SizeToContent.Manual;
            panel.AllowsTransparency=true;
            panel.Background=Brushes.Transparent;
            var content=(UIElement)panel.Content;
            panel.Content=null;
            panel.Content=new Border{Child=content,CornerRadius=new CornerRadius(13),
                Padding=new Thickness(1,10,1,9),BorderThickness=new Thickness(1),
                BorderBrush=new SolidColorBrush(Color.FromRgb(78,73,118)),
                Background=new SolidColorBrush(Color.FromRgb(16,17,38))};
            PreviewPanel();

            panel.Closed+=delegate{docked=false;dockHost=IntPtr.Zero;};
        }
        Update();
    }
    void PlaceDock(IntPtr current){
        if(!docked||panel==null||placing)return;
        placing=true;
        try{
            if(dockHost==IntPtr.Zero||!IsWindowVisible(dockHost))dockHost=current;
            RectI rect;PointI origin=new PointI();
            if(current==IntPtr.Zero||current!=dockHost||IsIconic(current)||
               !GetClientRect(current,out rect)||!ClientToScreen(current,ref origin)){
                if(panel.IsVisible)panel.Hide();return;
            }
            double scale=Math.Max(1,GetDpiForWindow(current)/96.0);
            double cw=rect.r/scale,ch=rect.b/scale;
            if(cw<330||ch<215){if(panel.IsVisible)panel.Hide();return;}
            int w=(int)Math.Round(Math.Min(446,cw-22)*scale);
            int inset=cw<610?144:58;
            int h=(int)Math.Round(Math.Min(664,ch-inset-18)*scale);
            // Reserve the right side for live preview, even on the large artwork setting.
            int x=origin.x+Math.Max((int)(10*scale),(int)(rect.r*.60)-w-(int)(16*scale));
            int y=origin.y+(int)(inset*scale);
            if(!panel.IsVisible||dx!=x||dy!=y||dw!=w||dh!=h){
                panel.Width=w/scale;panel.Height=h/scale;
                if(!panel.IsVisible){panel.Left=x/scale;panel.Top=y/scale;panel.Show();}
                IntPtr ph=new WindowInteropHelper(panel).Handle;
                SetWindowPos(ph,IntPtr.Zero,x,y,w,h,0x14);
                dx=x;dy=y;dw=w;dh=h;
            }
            var handle=new WindowInteropHelper(panel).Handle;
            var anchor=Opacity>0?win:current;
            var before=GetWindow(anchor,3);
            if(before!=handle){
                if(before!=IntPtr.Zero&&(GetWindowLong(before,-20)&8)!=0)before=IntPtr.Zero;
                SetWindowPos(handle,before,0,0,0,0,0x13);
            }
        }finally{placing=false;}
    }
}
