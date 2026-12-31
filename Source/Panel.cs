using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class Signal {
    Window panel;
    EventWaitHandle request;
    bool syncing;
    T Find<T>(string id) where T:FrameworkElement {return (T)panel.FindName(id);}
    ToggleButton Check(string id){return Find<ToggleButton>(id);}
    void RefreshPanel(){
        syncing=true;
        Check("Enabled").IsChecked=!paused;
        Check("Quiet").IsChecked=quiet;Check("AvoidPreview").IsChecked=avoidPreview;
        Check("Shift").IsChecked=shift;
        Check("Eyes").IsChecked=highlight;
        Check("Size"+size).IsChecked=true;
        Check("Place"+placement).IsChecked=true;
        Find<Slider>("Amount").Value=strength;
        Check("Motion").IsChecked=dynamicLight;
        Check("Blink").IsChecked=blinkOn;Check("Tear").IsChecked=tearOn;Check("Opening").IsChecked=openingOn;
        Find<Slider>("ReadLevel").Value=readLevel;
        Check("Reading").IsChecked=reading;
        Check("Theme"+theme).IsChecked=true;
        Find<Slider>("FocusPoint").Value=focus;
        Find<Slider>("Fade").Value=fadeWidth;
        Find<Slider>("Lines").Value=lines;
        Find<Slider>("Split").Value=split;
        PreviewPanel();
        syncing=false;
    }
    void PreviewPanel(){
        Find<TextBlock>("Readout").Text=strength+"%";
        var preview=Find<Image>("Portrait");
        preview.Source=ActiveArt();
        UpdateScan(VisualTreeHelper.GetDpi(plane).DpiScaleY);
        preview.OpacityMask=scanMask;
        var badge=Find<TextBlock>("Badge");
        badge.Text="YETONG   /   "+themes[theme];
        badge.Foreground=Find<TextBlock>("Readout").Foreground=Find<TextBlock>("Current").Foreground=Look.silver;
        Find<TextBlock>("EffectHint").Text=reading?"阅读中暂停分色和扫描线，退出后恢复。":
            manual?"拖动取景调整自选图。扫描线设为 0% 可关闭。":
            "左侧渐隐拉满只留人物，往左拖动可展开龙翼。"+(shift?"":"开启主题分色可调强度。");
        Find<TextBlock>("ReplayHint").Text=manual?"自选图不播放开场":reading?"退出阅读后可重播":
            paused?"请先显示背景":!SystemParameters.ClientAreaAnimation?"系统已关闭动画":
            lifetime.Current==IntPtr.Zero?"请先打开聊天窗口":themes[theme]+" · 单击不会跳过";
        Find<TextBlock>("Current").Text=(manual?"自选图":"龙娘")+" · "+themes[theme];
        foreach(var k in new[]{"Split","Lines","Fade","FocusPoint"})
            Find<TextBlock>(k+"Val").Text=((int)Find<Slider>(k).Value)+"%";
        Find<Slider>("FocusPoint").IsEnabled=manual;
        Check("Eyes").IsEnabled=!manual&&!reading;
        Find<Button>("Replay").IsEnabled=CanMove()&&lifetime.Current!=IntPtr.Zero;
        foreach(var id in new[]{"Blink","Tear","Opening","Motion"})
            Check(id).IsEnabled=!manual&&SystemParameters.ClientAreaAnimation;
        Find<Slider>("Fade").IsEnabled=!reading;
        if(reading)Find<TextBlock>("FadeVal").Text="自动";
        if(reading||!shift)Find<TextBlock>("SplitVal").Text="关闭";
        if(reading)Find<TextBlock>("LinesVal").Text="暂停";
        if(!manual)Find<TextBlock>("FocusPointVal").Text="—";
        Find<Button>("Original").IsEnabled=manual||File.Exists(customFile);
        Find<TextBlock>("MotionHint").Text="　"+(manual?"自选图保持静止":!SystemParameters.ClientAreaAnimation?"系统已关闭动画":reading?"阅读中暂停，退出后恢复":"眼底、银饰、胸针与裙绣");
        Find<DockPanel>("ReadRow").Visibility=reading?Visibility.Visible:Visibility.Collapsed;
        Find<TextBlock>("ReadVal").Text=readLevel+"%";
        Check("Shift").IsEnabled=!reading;
        Check("Quiet").IsEnabled=!reading;
        Find<Slider>("Lines").IsEnabled=!reading;
        Find<Slider>("Split").IsEnabled=shift&&!reading;
        Find<Button>("Forget").IsEnabled=File.Exists(customFile);
        Find<Button>("Original").Content=manual?"内置龙娘":File.Exists(customFile)?"上次图片":"内置龙娘";
        preview.Opacity=paused?.17:reading?Math.Min(readLevel,strength*.65)*.021:.32+strength*.012;
    }
    void ApplyPanel(){
        if(syncing||panel==null)return;
        strength=(int)Math.Round(Find<Slider>("Amount").Value);
        paused=Check("Enabled").IsChecked!=true;
        quiet=Check("Quiet").IsChecked==true;avoidPreview=Check("AvoidPreview").IsChecked==true;
        shift=Check("Shift").IsChecked==true;
        highlight=Check("Eyes").IsChecked==true;
        for(int i=0;i<3;i++){
            if(Check("Size"+i).IsChecked==true)size=i;
            if(Check("Place"+i).IsChecked==true)placement=i;
        }
        blinkOn=Check("Blink").IsChecked==true;tearOn=Check("Tear").IsChecked==true;openingOn=Check("Opening").IsChecked==true;
        dynamicLight=Check("Motion").IsChecked==true;readLevel=(int)Find<Slider>("ReadLevel").Value;
        reading=Check("Reading").IsChecked==true;
        for(int i=0;i<5;i++)if(Check("Theme"+i).IsChecked==true)theme=i;
        split=(int)Find<Slider>("Split").Value;lines=(int)Find<Slider>("Lines").Value;
        fadeWidth=(int)Find<Slider>("Fade").Value;focus=(int)Find<Slider>("FocusPoint").Value;
        ClearBeat();PreviewPanel();LayoutScene();Update();
        var status=Find<TextBlock>("Info");
        status.Text=Save()?(docked?"已保存，下次启动沿用当前设置。":"已保存，下次启动沿用当前设置。"):"保存失败，请检查目录写入权限。";
    }
    void BuildPanel(){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))
            panel=(Window)XamlReader.Load(stream);
        panel.MaxHeight=Math.Max(300,SystemParameters.WorkArea.Height-20);
        panel.Closed+=delegate{
            panel=null;
            if(!disposed&&ipc!=null&&!docked&&!lifetime.Seen&&lifetime.Current==IntPtr.Zero)
                Dispatcher.BeginInvoke(new Action(delegate{if(!disposed&&panel==null&&!lifetime.Seen)Close();}));
        };
        Check("Tab0").IsChecked=true;
        for(int i=0;i<4;i++){int index=i;
            Check("Tab"+i).Click+=delegate{
                for(int j=0;j<4;j++)Find<StackPanel>("Page"+j).Visibility=j==index?Visibility.Visible:Visibility.Collapsed;
            };
        }
        if(importError!=null)Find<TextBlock>("Info").Text=importError;
        RefreshPanel();
        foreach(var id in new[]{"Theme0","Theme1","Theme2","Theme3","Theme4","Blink","Tear","Opening","Motion","Reading","Enabled","Quiet","AvoidPreview","Eyes","Shift","Size0","Size1","Size2","Place0","Place1","Place2"})
            Check(id).Click+=delegate{ApplyPanel();};
        var pending=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(105)};
        pending.Tick+=delegate{pending.Stop();ApplyPanel();};
        panel.Closed+=delegate{pending.Stop();};
        foreach(var k in new[]{"Split","Lines","Fade","FocusPoint"}){
            string key=k;Find<Slider>(key).ValueChanged+=delegate{
                if(syncing||panel==null)return;
                Find<TextBlock>(key+"Val").Text=(int)Find<Slider>(key).Value+"%";
                if(key=="Lines"){
                    lines=(int)Find<Slider>(key).Value;
                    UpdateScan(VisualTreeHelper.GetDpi(plane).DpiScaleY);
                }
                if(key=="Fade"){
                    fadeWidth=(int)Find<Slider>(key).Value;
                    ApplyReadingMask();
                }
                pending.Stop();pending.Start();
            };
        }
        panel.Closing+=delegate{if(pending.IsEnabled&&!disposed){pending.Stop();ApplyPanel();}};
        Find<Button>("Recenter").Click+=delegate{anchorX=anchorY=-1;RefreshPanel();ApplyPanel();};
        Find<Button>("Import").Click+=delegate{
            var picker=new Microsoft.Win32.OpenFileDialog{Filter="图片|*.png;*.jpg;*.jpeg;*.bmp",Title="选择本地图片"};
            if(picker.ShowDialog(panel)!=true)return;
            try{ImportPicture(picker.FileName);RefreshPanel();ApplyPanel();}
            catch(Exception){Find<TextBlock>("Info").Text="无法读取。请选用 32 MB 以内的 PNG、JPG 或 BMP。";}
        };
        Find<Button>("Original").Click+=delegate{
            try{
                if(manual)manual=false;
                else if(File.Exists(customFile)){imported=ReadLocal(customFile);manual=true;renderKey="";}
                RefreshPanel();ApplyPanel();
            }catch{Find<TextBlock>("Info").Text="图片无法加载，请重新导入。";}
        };
        Find<Button>("Forget").Click+=delegate{
            if(MessageBox.Show(panel,"只移除夜瞳保存的图片副本，保留原文件。继续吗？","夜瞳",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            try{File.Delete(customFile);manual=false;imported=null;renderKey="";rendered=null;RefreshPanel();ApplyPanel();}
            catch{Find<TextBlock>("Info").Text="副本正在使用，请稍后再试。";}
        };
        Find<Button>("Guide").Click+=delegate{Launch("使用说明.txt","");};
        Find<Button>("Uninstall").IsEnabled=File.Exists(Path.Combine(root,"Manage.exe"));
        Find<Button>("Uninstall").Click+=delegate{Launch("Manage.exe","--remove");};
        Find<Slider>("ReadLevel").ValueChanged+=delegate{ApplyPanel();};
        Find<Slider>("Amount").ValueChanged+=delegate{ApplyPanel();};
        Find<Button>("Reset").Click+=delegate{
            DefaultExtra();strength=DefaultStrength;size=placement=1;paused=false;quiet=highlight=shift=true;
            RefreshPanel();ApplyPanel();
        };
        Find<Button>("CopyCode").Click+=delegate{Copy();};
        Find<Button>("Stop").Click+=delegate{Close();};
        Find<Button>("Replay").Click+=delegate{Replay(true);};
        Find<Button>("Done").Click+=delegate{if(panel!=null)panel.Close();};
        panel.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){
            if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;panel.Close();}
        };
    }
    void Launch(string path,string args){
        try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(root,path),args){UseShellExecute=true});}
        catch{Find<TextBlock>("Info").Text="无法打开，请查看安装目录。";}
    }
    void OpenPanel(){
        if(nativeOff){MessageBox.Show("请在 ChatGPT 的「插件 → 已安装 → 夜瞳」重新启用插件。","夜瞳");return;}
        if(docked&&panel!=null)panel.Close();
        if(panel==null){BuildPanel();panel.Show();}
        if(panel.WindowState==WindowState.Minimized)panel.WindowState=WindowState.Normal;
        // The command can arrive from another process after the shell gave it focus.
        // Raise the requested panel once without keeping it pinned over other apps.
        if(!panel.Activate()){
            panel.Topmost=true;
            panel.Topmost=false;
            panel.Activate();
        }
    }
    bool TestPanel(){
        BuildPanel();
        var body=Find<StackPanel>("Body");
        body.Measure(new Size(456,double.PositiveInfinity));
        body.Arrange(new Rect(0,0,456,body.DesiredSize.Height));
        body.UpdateLayout();
        bool valid=Check("Place"+placement).IsChecked==true&&Check("Size"+size).IsChecked==true&&
            Find<Slider>("Amount").Value==strength&&Find<Image>("Portrait").Source!=null;
        var dest=Environment.GetEnvironmentVariable("YETONG_PANEL_PREVIEW");
        if(!String.IsNullOrEmpty(dest)){
            var b=new RenderTargetBitmap(912,(int)Math.Ceiling(body.ActualHeight*2),192,192,PixelFormats.Pbgra32);
            b.Render(body);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(b));
            using(var file=new FileStream(dest,FileMode.CreateNew))png.Save(file);
        }
        panel.Close();
        return valid;
    }
}
