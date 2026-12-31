using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Security.Principal;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
[assembly:AssemblyTitle("夜瞳 3 安装助手")]
[assembly:AssemblyVersion("3.3.43.0")]

class Setup {
    const string title="夜瞳 3";
    static readonly string sid=WindowsIdentity.GetCurrent().User.Value;
#if TRIAL
    static readonly string testBase=Path.GetFileName(Assembly.GetExecutingAssembly().Location)=="Manage.exe"?Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\..\..")):AppDomain.CurrentDomain.BaseDirectory;
    static readonly string home=Path.Combine(testBase,"测试 用户","Programs","Yetong3");
    static readonly string menu=Path.Combine(testBase,"测试 用户","Menu");
    static readonly string task="Yetong3-Test-"+sid;
    const string reg=@"Software\Yetong3-Install-Test";
    const string appId="Yetong3.TestOnly!App";
#else
    static readonly string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\Yetong3");
    static readonly string menu=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
    static readonly string task="Yetong3-"+sid;
    const string reg=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Yetong3";
    const string appId="OpenAI.Codex_2p2nqsd0c76g0!App";
#endif
    static readonly string exe=FileAt("Yetong.exe"),manage=FileAt("Manage.exe");
    static string FileAt(string name){return Path.Combine(home,name);}
    static string runPath=Assembly.GetExecutingAssembly().Location;
    static bool Same(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    static readonly string[] files={__FILES__};
    static readonly string[] links={"夜瞳 3 设置","夜瞳 3 启动 ChatGPT","卸载夜瞳 3"};
    static string Arg(string s){return "\""+s+"\"";}
    static string warning="";
    static void Warn(string message){warning+=message+"\n";}
    static bool Installed(){return File.Exists(FileAt(".yetong3"));}
    static dynamic Com(string name){return Activator.CreateInstance(Type.GetTypeFromProgID(name,true));}
    static void Guard(string file){
        string path=Path.GetFullPath(file);
        if(!path.StartsWith(home+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("路径不在夜瞳目录。");
        while(path.Length>=home.Length){
            if((File.Exists(path)||Directory.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("安装位置包含链接，请先检查夜瞳目录。");
            path=Path.GetDirectoryName(path);
        }
    }
    static void Shortcut(int index,bool remove){
        dynamic shell=Com("WScript.Shell");
        string path=Path.Combine(menu,links[index]+".lnk");
        bool exists=File.Exists(path);
        if(!exists&&remove)return;
        dynamic link=shell.CreateShortcut(path);
        string target=index==2?manage:exe;
        if(exists&&!Same((string)link.TargetPath,target)){Warn("已保留同名快捷方式。");return;}
        if(remove){File.Delete(path);return;}
        link.TargetPath=target;link.WorkingDirectory=home;
        link.Arguments=index==0?"--settings":index==1?"--launch":"--remove";
        link.IconLocation=target+",0";link.Save();
    }
    static void ConfigureTask(bool enable){
        dynamic service=Com("Schedule.Service");service.Connect();
        dynamic folder=service.GetFolder(@"\");
        dynamic existing=null;
        try{existing=folder.GetTask(task);}catch(FileNotFoundException){}
        catch(System.Runtime.InteropServices.COMException e){if((uint)e.ErrorCode!=0x80070002)throw;}
        if(existing!=null){
            var actions=existing.Definition.Actions;
            if(actions.Count!=1||!Same((string)actions.Item(1).Path,exe))throw new IOException("存在其他同名任务。");
            if(!enable){folder.DeleteTask(task,0);return;}
            if(existing.Enabled && existing.Definition.Triggers.Count==1 && ((string)existing.Definition.Triggers.Item(1).Subscription).Contains(appId))return;
        }
        if(!enable)return;
        dynamic d=service.NewTask(0);
        d.RegistrationInfo.Description="当前用户从 Windows 启动 ChatGPT 桌面版时打开夜瞳 3。";
        d.Principal.UserId=sid;d.Principal.LogonType=3;d.Principal.RunLevel=0;
        d.Settings.Enabled=true;d.Settings.DisallowStartIfOnBatteries=false;d.Settings.StopIfGoingOnBatteries=false;
        d.Settings.MultipleInstances=2;d.Settings.ExecutionTimeLimit="PT0S";d.Settings.StartWhenAvailable=false;
        dynamic trig=d.Triggers.Create(0);
        const string log="Microsoft-Windows-TWinUI/Operational";
        trig.Subscription="<QueryList><Query Id='0' Path='"+log+"'><Select Path='"+log+"'>*[System[EventID=1621 and Security[@UserID='"+sid+"']] and EventData[Data[@Name='ApplicationId']='"+appId+"' and Data[@Name='Result']='0']]</Select></Query></QueryList>";
        trig.Enabled=true;
        dynamic act=d.Actions.Create(0);act.Path=exe;act.Arguments="--follow";act.WorkingDirectory=home;
        string xml=d.XmlText;
        var spec=Path.Combine(Path.GetTempPath(),"Yetong-"+Guid.NewGuid().ToString("N")+".xml");
        try{
            File.WriteAllText(spec,xml,System.Text.Encoding.Unicode);
            string flags="/Create /TN "+Arg(task)+" /XML "+Arg(spec)+(existing==null?"":" /F");
            using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"schtasks.exe"),flags){
                 UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true})){
                string error=p.StandardError.ReadToEnd();p.WaitForExit();
                if(p.ExitCode!=0)throw new IOException("任务计划程序未接受启动事件。"+error.Trim());
            }
        }finally{File.Delete(spec);}
        dynamic saved=folder.GetTask(task);
        if(!saved.Enabled)throw new InvalidOperationException("启动任务未启用");
    }
    static void Stop(){
        foreach(var p in Process.GetProcessesByName("Yetong"))using(p){
            try{if(!Same(p.MainModule.FileName,exe))continue;}catch{continue;}
            try{using(var signal=EventWaitHandle.OpenExisting(@"Local\YetongChat_v3_stop"))signal.Set();}catch(WaitHandleCannotBeOpenedException){}
            if(!p.WaitForExit(4500))throw new IOException("夜瞳仍在运行，请先退出夜瞳。");
        }
    }
    // The Store client can be closed during the first install. Ask Windows only
    // for the current user's installed package, then validate the CLI location.
    static string StoreClient(){
        try{
            var ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
            var info=new ProcessStartInfo(ps,"-NoProfile -NonInteractive -Command \"(Get-AppxPackage -Name OpenAI.Codex).InstallLocation\""){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
            using(var p=Process.Start(info)){
                if(!p.WaitForExit(8500)||p.ExitCode!=0)return null;
                string location=p.StandardOutput.ReadToEnd().Trim();
                if(!location.EndsWith("__2p2nqsd0c76g0",StringComparison.OrdinalIgnoreCase))return null;
                return Path.Combine(location,@"app\resources\codex.exe");
            }
        }catch(Exception){return null;}
    }
    static bool ChatOpen(){
        foreach(var p in Process.GetProcessesByName("ChatGPT"))using(p){
            try{if(p.MainWindowHandle!=IntPtr.Zero)return true;}catch(InvalidOperationException){}
        }
        return false;
    }
    static string readyText="";
    static void ApplyImmediately(){
        bool follow=File.Exists(FileAt(".follow"));
        readyText=follow?"下次打开 ChatGPT 时自动启用夜瞳。":"下次请用「夜瞳 3 启动 ChatGPT」。";
        if(!ChatOpen())return;
        try{
            var app=new ProcessStartInfo(exe,"--follow"){WorkingDirectory=home,UseShellExecute=false};
            using(var p=Process.Start(app)){
                if(p==null||(p.WaitForExit(750)&&p.ExitCode!=0))throw new InvalidOperationException();
            }
            readyText="夜瞳已启动。回到 ChatGPT，点击「夜瞳调节」。";
        }catch(Exception){
            Warn("夜瞳已安装，未能启动。请检查系统提示，再从开始菜单打开「夜瞳 3 设置」。");
        }
    }
    static bool CLI(string args){
        var clients=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var p in Process.GetProcessesByName("codex"))using(p){
            try{clients.Add(p.MainModule.FileName);}catch{}
        }
        if(File.Exists(FileAt(".cli")))clients.Add(File.ReadAllText(FileAt(".cli")));
        clients.RemoveWhere(p=>!File.Exists(p)||!p.StartsWith(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"WindowsApps\OpenAI.Codex_"),StringComparison.OrdinalIgnoreCase));
        if(clients.Count==0){
            var installedClient=StoreClient();
            if(!String.IsNullOrEmpty(installedClient))clients.Add(installedClient);
        }
        foreach(var path in clients){
            if(!Path.IsPathRooted(path)||!Same(Path.GetFileName(path),"codex.exe")||!Same(path,Path.GetFullPath(path)))continue;
            if(!path.StartsWith(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"WindowsApps\OpenAI."),StringComparison.OrdinalIgnoreCase))continue;
            if(!File.Exists(path))continue;
            using(var tool=Process.Start(new ProcessStartInfo(path,"plugin "+args){WorkingDirectory=home,UseShellExecute=false,CreateNoWindow=true})){
                bool ok=tool.WaitForExit(20000)&&tool.ExitCode==0;
                if(ok)File.WriteAllText(FileAt(".cli"),path);
                return ok;
            }
        }
        return false;
    }
    static void AddPlugin(){
        if(!File.Exists(FileAt(".market"))){
            if(!CLI("marketplace add "+Arg(FileAt("Extension")))){Warn("无法添加本地插件源。请在支持本地插件的 ChatGPT 打开后再修复安装。仍可使用「夜瞳调节」。");return;}
            File.WriteAllText(FileAt(".market"),"yetong-desktop");
        }
        if(CLI("add yetong@yetong-desktop"))File.WriteAllText(FileAt(".plugin"),"3.3.43");
        else Warn("对话插件未启用。请从插件目录安装夜瞳，或直接使用调节卡。");
    }
    // Windows ReplaceFile may leave the previous file under an OS-generated
    // name when a replacement fails. Keep an independent rollback snapshot.
    static bool EqualBytes(byte[] a,byte[] b){
        if(a==null||a.Length!=b.Length)return false;
        for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;
        return true;
    }
    static void UpdateFiles(Assembly asm){
        var before=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
        var edits=new List<string>();
        foreach(string f in files){
            string path=FileAt(f);
            before[path]=File.Exists(path)?File.ReadAllBytes(path):null;
            using(var stream=asm.GetManifestResourceStream("app/"+f)){
                if(stream==null)throw new IOException("安装包缺少 "+f);
            }
        }
        string active="";
        try{
            foreach(string f in files){
                active=f;
                string dest=FileAt(f);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                byte[] incoming;
                using(var data=asm.GetManifestResourceStream("app/"+f))
                using(var output=new MemoryStream()){
                    data.CopyTo(output);incoming=output.ToArray();
                }
                if(before[dest]!=null&&EqualBytes(before[dest],incoming))continue;
                // Write only the files in the manifest. Request exclusive access
                // before truncating any old file. Never change ACLs or security settings.
                using(var output=new FileStream(dest,before[dest]==null?FileMode.CreateNew:FileMode.Open,FileAccess.Write,FileShare.None)){
                    edits.Add(dest);output.SetLength(0);
                    output.Write(incoming,0,incoming.Length);output.Flush(true);
                }
                if(!EqualBytes(incoming,File.ReadAllBytes(dest)))
                    throw new IOException("验证文件失败。");
            }
        }catch(Exception error){
            var failed=new List<string>();
            edits.Reverse();
            foreach(string path in edits){
                try{
                    Guard(path);
                    if(before[path]==null)File.Delete(path);
                    else File.WriteAllBytes(path,before[path]);
                }catch(Exception){failed.Add(Path.GetFileName(path));}
            }
            throw new IOException("写入 "+active+" 时出错。"+error.Message+
                (failed.Count==0?" 已撤销本次文件更改。":" 请检查未能恢复的文件 "+String.Join("、",failed))+
                " 请查看系统或安全软件的提示。",error);
        }
    }
    static void RollOut(){
        if(!Directory.Exists(home))Directory.CreateDirectory(home);
        Guard(FileAt(".yetong3"));
        if(!Installed()&&Directory.GetFileSystemEntries(home).Length!=0){
            foreach(var item in Directory.GetFileSystemEntries(home)){
                string n=Path.GetFileName(item);
                if(Directory.Exists(item)||Array.Exists(files,f=>Same(n,f))||Same(n,"preferences.txt")||Same(n,"wallpaper.png")||Same(n,"opening-status.txt")||n.EndsWith(".new")||n.EndsWith(".install")||n.StartsWith("."))throw new IOException("目标文件夹中有同名项目，请先检查该目录。");
            }
        }
        foreach(string f in files)Guard(FileAt(f));
        if(Installed())Stop();
        var asm=Assembly.GetExecutingAssembly();
        File.WriteAllText(FileAt(".yetong3"),"Yetong Desktop 3");
        UpdateFiles(asm);
        Directory.CreateDirectory(menu);
        for(int i=0;i<3;i++)Shortcut(i,false);
        using(var key=Registry.CurrentUser.CreateSubKey(reg)){
            key.SetValue("DisplayName","夜瞳 3 · 龙娘背景");key.SetValue("DisplayVersion","3.3.43");
            key.SetValue("DisplayIcon",exe);key.SetValue("InstallLocation",home);
            key.SetValue("UninstallString",Arg(manage)+" --remove");key.SetValue("NoModify",1);key.SetValue("NoRepair",1);
        }
    }
    static void Install(bool follow,bool plugin){
        bool upgrade=Installed();
        try{RollOut();}catch{
            if(!upgrade&&Installed())try{Remove();}catch{}
            throw;
        }
        try{
            if(follow||File.Exists(FileAt(".follow")))ConfigureTask(follow);
            if(follow)File.WriteAllText(FileAt(".follow"),"1");else File.Delete(FileAt(".follow"));
        }catch(Exception e){
#if TRIAL
            Console.Error.WriteLine(e.ToString());
#endif
            Warn("未能更新自动跟随。可从开始菜单选「夜瞳 3 启动 ChatGPT」。"+e.Message);}
        if(plugin)try{AddPlugin();}catch{Warn("对话插件安装失败，调节卡仍然可用。");}
#if !TRIAL
        ApplyImmediately();
#endif
    }
    static void Remove(){
        if(!Installed())throw new IOException("找不到本用户的夜瞳 3 安装记录。");
        Guard(FileAt(".yetong3"));
        if(File.Exists(FileAt(".plugin"))){
            if(!CLI("remove yetong@yetong-desktop"))Warn("未能自动移除对话插件。请在插件目录检查夜瞳。");
            File.Delete(FileAt(".plugin"));
        }
        if(File.Exists(FileAt(".market"))){
            if(!CLI("marketplace remove yetong-desktop"))Warn("请在客户端检查本地插件源 yetong-desktop。");
            File.Delete(FileAt(".market"));
        }
        if(File.Exists(FileAt(".follow"))){ConfigureTask(false);File.Delete(FileAt(".follow"));}
        Stop();
        for(int i=0;i<3;i++)Shortcut(i,true);
        var dirs=new HashSet<string>();
        foreach(string f in files){
            string file=FileAt(f);Guard(file);
            if(!Same(file,manage))File.Delete(file);
            File.Delete(file+".install");
            string d=Path.GetDirectoryName(file);
            while(d.Length>home.Length){dirs.Add(d);d=Path.GetDirectoryName(d);}
        }
        foreach(string f in new[]{".cli","opening-status.txt","preferences.txt","preferences.txt.new","wallpaper.png","wallpaper.png.new"}){
            Guard(FileAt(f));File.Delete(FileAt(f));
        }
        var sorted=new List<string>(dirs);sorted.Sort((a,b)=>b.Length.CompareTo(a.Length));
        foreach(var path in sorted)if(Directory.Exists(path)&&Directory.GetFileSystemEntries(path).Length==0)Directory.Delete(path);
        if(Same(runPath,manage))throw new IOException("请从安装助手运行卸载。");
        for(int i=0;i<16&&File.Exists(manage);i++){
            try{File.Delete(manage);}catch(IOException){Thread.Sleep(150);}catch(UnauthorizedAccessException){Thread.Sleep(150);}
        }
        if(File.Exists(manage))throw new IOException("安装管理程序仍被占用。请稍后重试。");
        Registry.CurrentUser.DeleteSubKey(reg,false);
        File.Delete(FileAt(".yetong3"));
        if(Directory.GetFileSystemEntries(home).Length==0)Directory.Delete(home);
    }

    static int ExternalManager(bool trial){
#if TRIAL
        string folder=testBase;
#else
        string folder=Path.GetTempPath();
#endif
        string copy=Path.Combine(folder,"Yetong-Remove-"+Guid.NewGuid().ToString("N")+".exe");
        File.Copy(manage,copy,false);
        var start=new ProcessStartInfo(copy,trial?"--trial-clean":"--remove"){WorkingDirectory=folder,UseShellExecute=false};
        using(var p=Process.Start(start)){return 0;}
    }
    static Window window;
    static T Find<T>(string key) where T:FrameworkElement{return (T)window.FindName(key);}
    static void Label(string key,string text){Find<TextBlock>(key).Text=text;}
    static void StartUI(bool remove){
        var asm=Assembly.GetExecutingAssembly();
        using(var data=asm.GetManifestResourceStream("Setup.xaml"))window=(Window)XamlReader.Load(data);
        var image=new BitmapImage();
        using(var data=asm.GetManifestResourceStream("cover")){
            if(data!=null){image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=data;image.EndInit();
                Find<Image>("Art").Source=image;}
        }
        Label("PathLabel",home);
        var follow=Find<CheckBox>("Follow");
        var plugin=Find<CheckBox>("Plugin");
        var button=Find<Button>("Go");
        if(remove){
            window.Title="卸载夜瞳 3";
            Label("TitleText","卸载夜瞳");Label("Summary","将移除程序、启动任务、设置和自选图副本。原图及 ChatGPT 客户端会保留。手动导入的配色需在客户端中自行切回。");
            follow.Visibility=plugin.Visibility=Visibility.Collapsed;button.Content="确认卸载";
        }else if(Installed()){
            button.Content="修复或升级";follow.IsChecked=File.Exists(FileAt(".follow"));plugin.IsChecked=File.Exists(FileAt(".plugin"));
            if(File.Exists(FileAt(".plugin"))){plugin.IsChecked=true;plugin.Content="更新已安装的对话插件";}
        }
        Find<Button>("Cancel").Click+=delegate{window.Close();};
        bool busy=false,done=false;
        window.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){if(busy)e.Cancel=true;};
        button.Click+=delegate{
            if(done){window.Close();return;}
            bool auto=follow.IsChecked==true,extras=plugin.IsChecked==true;
            busy=true;button.IsEnabled=follow.IsEnabled=plugin.IsEnabled=false;button.Content="正在处理…";
            var thread=new Thread(delegate(){
                string error=null;warning="";
                try{if(remove)Remove();else Install(auto,extras);}catch(Exception e){error=e.Message;}
                window.Dispatcher.Invoke(new Action(delegate{
                    busy=false;button.IsEnabled=true;
                    if(error!=null){Label("Summary","未完成。"+error);button.Content="重试";follow.IsEnabled=plugin.IsEnabled=true;return;}
                    done=true;button.Content="完成";follow.Visibility=plugin.Visibility=Visibility.Collapsed;
                    Find<Button>("Cancel").Visibility=Visibility.Collapsed;
                    Label("TitleText",remove?"卸载完成":"夜瞳已就绪");
                    Label("Summary",warning+(remove?"夜瞳已移除。":readyText));

                }));
            });
            thread.SetApartmentState(ApartmentState.STA);thread.Start();
        };
    }
    [STAThread]static int Main(string[] args){
        try{
#if TRIAL
            if(args.Length==1&&args[0]=="--trial"){
                bool opt=File.Exists("test-plugin");
                string config=Path.Combine(testBase,"TestProfile");
                if(opt){Directory.CreateDirectory(config);Environment.SetEnvironmentVariable("CODEX_HOME",config);}
                Install(!File.Exists("test-manual"),opt);
                if(opt&&!File.Exists(FileAt(".plugin")))throw new IOException("Test plugin not installed. "+warning);
                if(warning!="")throw new Exception(warning);
                if(!Installed()||!File.Exists(exe))throw new Exception("Missing output");
                using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream("app/Yetong.exe"))
                using(var actual=File.OpenRead(exe)){
                    if(data.Length!=actual.Length)throw new IOException("Test payload length mismatch");
                    for(int k=0;k<data.Length;k++)if(actual.ReadByte()!=data.ReadByte())throw new IOException("Test payload mismatch");
                }
                Console.WriteLine("Installed into trial folder, payload, shortcuts OK, event task="+File.Exists(FileAt(".follow"))+", plugin="+opt);
                File.WriteAllText(FileAt("keep_me.txt"),"test");
                File.WriteAllText(FileAt("opening-status.txt"),"completed");
                Install(!File.Exists("test-manual"),false);
                if(!File.Exists("test-manual")&&!File.Exists(FileAt(".follow")))throw new Exception("Follow task missing after repair");
                if(warning!="")throw new Exception(warning);
                var p=Process.Start(new ProcessStartInfo(manage,"--trial-remove"){WorkingDirectory=Path.GetTempPath(),UseShellExecute=false,CreateNoWindow=true});
                if(!p.WaitForExit(18000)||p.ExitCode!=0)throw new Exception("Remove failed");
                for(int i=0;i<100&&Installed();i++)Thread.Sleep(130);
                if(File.Exists(exe)||File.Exists(manage)||Installed()||File.Exists(FileAt("opening-status.txt"))||!File.Exists(FileAt("keep_me.txt"))||Registry.CurrentUser.OpenSubKey(reg)!=null)throw new Exception("Cleanup");
                Console.WriteLine("Repair, self-uninstall, unrelated file preservation OK");
                return 0;
            }
            if(args.Length==1&&args[0]=="--trial-remove"){return ExternalManager(true);}
            if(args.Length==1&&args[0]=="--trial-clean"){Remove();return 0;}
#endif
            if(Same(runPath,manage))return ExternalManager(false);
            bool first;
            using(var guard=new Mutex(true,@"Local\Yetong3Installer",out first)){
                if(!first)return 0;
                // Update an existing user installation without changing its optional features.
                if(args.Length==1&&args[0]=="--upgrade"){
                    if(!Installed()){Console.Error.WriteLine("No installed copy.");return 2;}
                    try{
                        Install(File.Exists(FileAt(".follow")),File.Exists(FileAt(".plugin")));
                        if(warning.Length>0){Console.Error.WriteLine(warning);return 3;}
                        return 0;
                    }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
                }
                var app=new Application();
                StartUI(Same(runPath,manage)||args.Length==1&&args[0]=="--remove");
#if TRIAL
                if(args.Length==1&&args[0]=="--preview"){
                    Label("PathLabel",@"%LOCALAPPDATA%\Programs\Yetong3");
                    var body=Find<StackPanel>("Body");
                    body.Measure(new Size(472,double.PositiveInfinity));body.Arrange(new Rect(0,0,472,body.DesiredSize.Height));body.UpdateLayout();
                    var target=new RenderTargetBitmap(944,(int)Math.Ceiling(body.ActualHeight*2),192,192,System.Windows.Media.PixelFormats.Pbgra32);
                    target.Render(body);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(target));using(var f=File.Create("preview.png"))png.Save(f);return 0;
                }
#endif
                app.Run(window);
            }
            return 0;
        }catch(Exception e){
#if TRIAL
            Console.Error.WriteLine(e);
#else
            MessageBox.Show(e.Message,title);
#endif
            return 1;
        }
    }
}
