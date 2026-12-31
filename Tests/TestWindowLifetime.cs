using System;
using System.Windows.Forms;
using System.Runtime.InteropServices;
class LifetimeTest {
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd,int cmd);
    class Sample : Form {
        protected override bool ShowWithoutActivation { get { return true; } }
        internal Sample(){ ShowInTaskbar=true; Opacity=0; FormBorderStyle=FormBorderStyle.None; Width=580; Height=400; }
    }
    static void Check(bool ok,string label){Console.WriteLine((ok?"PASS ":"FAIL ")+label);if(!ok)throw new Exception(label);}
    [STAThread] static void Main(){
#if !OFFLINE
        var actual=new Signal.WindowLifetime();
        Check(!actual.ShouldExit(61000),"recognizes current ChatGPT main window");
#endif
        var empty=new Signal.WindowLifetime(w=>false);
        Check(!empty.ShouldExit(0) && !empty.ShouldExit(59000) && empty.ShouldExit(60000),"bounded first-launch wait");
        using(var a=new Sample())using(var b=new Sample())using(var c=new Sample()){
            var one=a.Handle;var two=b.Handle;var three=c.Handle;
            var l=new Signal.WindowLifetime(w=>w==one||w==two||w==three);
            Check(!l.ShouldExit(0),"startup before window creation");
            a.Show();b.Show();Application.DoEvents();
            Check(!l.ShouldExit(1000),"two windows");
            a.Close();Application.DoEvents();
            Check(!l.ShouldExit(4800),"one remaining");
            ShowWindow(two,7);Application.DoEvents();
            Check(IsIconic(two)&&!l.ShouldExit(8600),"minimized is retained");
            b.Hide();Application.DoEvents();
            Check(!l.ShouldExit(9400),"brief hide");
            c.Show();Application.DoEvents();
            Check(!l.ShouldExit(10600)&&!l.ShouldExit(14000),"window replacement");
            c.Close();Application.DoEvents();
            Check(!l.ShouldExit(14700)&&!l.ShouldExit(16100)&&l.ShouldExit(16800),"last window closed, hidden helper does not prevent exit");
        }
    }
}
