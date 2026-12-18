using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Linq;
using Microsoft.Win32;
using F=System.Windows.Forms;
using D=System.Drawing;

class App : Application {
    [StructLayout(LayoutKind.Sequential)] public struct R {public int l,t,r,b;}
    [DllImport("user32.dll")] static extern IntPtr FindWindow(string c,string n);
    [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string c,string n);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out R rect);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr z,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h,int msg,IntPtr wp,IntPtr lp);
    [StructLayout(LayoutKind.Sequential)] struct Margins {public int l,r,t,b;}
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h,ref Margins m);
    static readonly int[] periods={30,60,120,300,600};
    static string prefs=Path.Combine(Usage.Data,"options.txt");
    const string key=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static string command="\""+F.Application.ExecutablePath+"\"";
    F.NotifyIcon icon;
    F.ContextMenuStrip menu=new F.ContextMenuStrip();
    Panel small=new Panel(false),big=new Panel(true),mini=new Panel(false,true);
    Window bar,info,pin;
    // Floating window: shown, locked in place, and its last position in screen pixels.
    bool pinOn,pinLocked;
    int pinX=int.MinValue,pinY;
    F.ContextMenuStrip pinMenu=new F.ContextMenuStrip();
    int offset;
    bool busy,onlyTray;
    DispatcherTimer slow;
    Window Make(Panel panel){
        // The bar is a layered, see-through window. The panel is a normal window so that
        // Windows can draw its own acrylic backdrop behind it, as in the tray flyouts.
        var w=new Window{Title="QuotaBar",Content=panel,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            ShowActivated=panel==big,ShowInTaskbar=false,Topmost=true,AllowsTransparency=panel==small,Background=Brushes.Transparent};
        w.SourceInitialized+=delegate{
            var src=HwndSource.FromHwnd(new WindowInteropHelper(w).Handle);
            // The floating window never takes the focus and stays out of Alt+Tab.
            if(panel==mini) SetWindowLong(src.Handle,-20,GetWindowLong(src.Handle,-20)|0x80|0x08000000);
            if(panel!=small){
                src.CompositionTarget.BackgroundColor=Colors.Transparent;
                var m=new Margins{l=-1,r=-1,t=-1,b=-1};
                DwmExtendFrameIntoClientArea(src.Handle,ref m);
                Attr(src.Handle,33,2);  // rounded corners
                Attr(src.Handle,38,3);  // acrylic backdrop of transient windows
            }
            src.AddHook(delegate(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
                if(msg==0x21 && panel!=big){handled=true;return new IntPtr(3);}
                // Keep the acrylic of the floating window even though it is never the active window.
                if(msg==0x86 && panel==mini){handled=true;return DefWindowProc(h,msg,new IntPtr(1),lp);}
                return IntPtr.Zero;
            });
        };
        w.MouseRightButtonUp+=delegate{(panel==mini?pinMenu:menu).Show(F.Cursor.Position);};
        return w;
    }
    static void Attr(IntPtr h,int attr,int value){try{DwmSetWindowAttribute(h,attr,ref value,4);}catch(Exception){}}
    static bool LightTheme(){
        return Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0),1);
    }
    void Put(Window w,Panel p,int x,int y,double scale){
        int width=(int)Math.Ceiling(p.W*scale),height=(int)Math.Ceiling(p.H*scale);
        w.Width=p.W; w.Height=p.H;
        var h=new WindowInteropHelper(w).EnsureHandle();
        R old;
        if(!w.IsVisible || !GetWindowRect(h,out old) || old.l!=x || old.t!=y || old.r-x!=width || old.b-y!=height)
            SetWindowPos(h,new IntPtr(-1),x,y,width,height,0x10);
        if(!w.IsVisible) w.Show();
    }
    // True while some of the meter is still on screen, so it slides in and out with an auto-hidden taskbar.
    public static bool Visible(R a,D.Rectangle screen){
        var cut=D.Rectangle.Intersect(D.Rectangle.FromLTRB(a.l,a.t,a.r,a.b),screen);
        return cut.Width>=4 && cut.Height>=4;
    }
    // True when window top is above window below in the z-order.
    static bool Above(IntPtr top,IntPtr below){
        IntPtr w=below;
        for(int i=0;i<2000 && w!=IntPtr.Zero;i++){w=GetWindow(w,3);if(w==top)return true;}
        return false;
    }
    R lastBar;
    DateTime moved;
    DispatcherTimer fast;
    void Follow(){
        var h=FindWindow("Shell_TrayWnd",null);
        R a,t;
        if(onlyTray || !IsWindowVisible(h) || !GetWindowRect(h,out a)){bar.Hide();return;}
        var screen=F.Screen.FromHandle(h).Bounds;
        // A full-screen window hides the meter unless the taskbar is shown over it.
        var active=GetForegroundWindow();
        if(active!=h && GetWindowRect(active,out t) && t.l<=screen.Left && t.r>=screen.Right && t.t<=screen.Top && t.b>=screen.Bottom && !Above(h,active)){
            bar.Hide();return;
        }
        // Poll every frame while the taskbar moves, then slow down again.
        if(a.l!=lastBar.l || a.t!=lastBar.t || a.r!=lastBar.r || a.b!=lastBar.b){lastBar=a;moved=DateTime.Now;}
        fast.Interval=TimeSpan.FromMilliseconds((DateTime.Now-moved).TotalMilliseconds<600?15:80);
        double s=GetDpiForWindow(h)/96.0;
        if(s<=0) return;
        Panel.narrow=a.r-a.l<a.b-a.t;
        bool tray=GetWindowRect(FindWindowEx(h,IntPtr.Zero,"TrayNotifyWnd",null),out t);
        int width=(int)Math.Ceiling(s*small.W),height=(int)Math.Ceiling(s*small.H);
        int gap=(int)((8+offset)*s);
        int x=Panel.narrow?a.l+(a.r-a.l-width)/2:(tray?t.l:a.r-(int)(240*s))-width-gap;
        int y=Panel.narrow?(tray?t.t:a.b-(int)(180*s))-height-gap:a.t+(a.b-a.t-height)/2;
        if(x<a.l || y<a.t || x+width>a.r || y+height>a.b || !Visible(new R{l=x,t=y,r=x+width,b=y+height},screen)){bar.Hide();return;}
        Put(bar,small,x,y,s);
        // The taskbar comes to the front when it appears or is clicked: stay above it so clicks reach the meter.
        var me=new WindowInteropHelper(bar).Handle;
        if(Above(h,me)) SetWindowPos(me,new IntPtr(-1),0,0,0,0,0x13);
    }
    void ShowPin(){
        if(!pinOn){pin.Hide();return;}
        pin.Width=mini.W;pin.Height=mini.H;
        var h=new WindowInteropHelper(pin).EnsureHandle();
        Attr(h,20,Panel.light?0:1);
        // First use, or a screen that is gone: start above the clock.
        if(pinX==int.MinValue || !F.Screen.AllScreens.Any(sc=>sc.WorkingArea.Contains(pinX+20,pinY+20))){
            var area=F.Screen.PrimaryScreen.WorkingArea;
            pinX=area.Right-(int)(mini.W*1.5)-24;pinY=area.Bottom-(int)(mini.H*1.5)-24;
        }
        if(!pin.IsVisible) pin.Show();
        SetWindowPos(h,new IntPtr(-1),pinX,pinY,0,0,0x11);
        mini.InvalidateVisual();
    }
    void MovePin(){
        if(pinLocked){Details();return;}
        R before,after;
        var h=new WindowInteropHelper(pin).Handle;
        GetWindowRect(h,out before);
        try{pin.DragMove();}catch(InvalidOperationException){}
        GetWindowRect(h,out after);
        if(after.l==before.l && after.t==before.t){Details();return;}
        pinX=after.l;pinY=after.t;Save();
    }
    void Details(){
        if(info.IsVisible){info.Hide();return;}
        Attr(new WindowInteropHelper(info).EnsureHandle(),20,Panel.light?0:1); // dark or light acrylic
        var pt=F.Cursor.Position;
        var area=F.Screen.FromPoint(pt).Bounds;
        double scale=Math.Max(1,GetDpiForWindow(FindWindow("Shell_TrayWnd",null))/96.0);
        int w=(int)(big.W*scale),height=(int)(big.H*scale);
        int y=pt.Y>area.Top+height+40?pt.Y-height-40:pt.Y+40;
        Put(info,big,Math.Max(area.Left+6,Math.Min(area.Right-w-6,pt.X-w/2)),Math.Min(area.Bottom-height-6,y),scale);
        info.Activate();
    }
    async void Refresh(){
        if(busy)return;
        busy=true;
        bool light=LightTheme();
        if(light!=Panel.light){Panel.light=light;small.InvalidateVisual();ShowPin();}
        var next=(Usage[])Panel.sources.Clone();
        await Task.Run(delegate{
            if(Panel.enabled[0]) try{next[0]=Usage.ClaudeNow();} catch(Exception){}
            if(Panel.enabled[1]) try{next[1]=Usage.CodexNow();} catch(Exception){}
        });
        Panel.sources=next;
        small.InvalidateVisual();big.InvalidateVisual();mini.InvalidateVisual();
        icon.Text="QuotaBar · 5h / 7j"+String.Concat(Enumerable.Range(0,2).Where(i=>Panel.enabled[i]).Select(i=>"\n"+(i==0?"Claude ":"Codex ")+String.Join(" / ",next[i].values.Select(Usage.Show))));
        busy=false;
    }
    // Opens a console with the Claude Code sign-in, which stores the token QuotaBar reads.
    void ConnectClaude(){
        string exe=Usage.ClaudeExe();
        if(exe==null){MessageBox.Show("Claude Code introuvable. Installe-le ou ouvre l’appli Claude une fois.","QuotaBar");return;}
        try{
            var p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe","/c \"\""+exe+"\" auth login & echo. & echo Tu peux fermer cette fenetre. & pause\""){UseShellExecute=true});
            if(p!=null){p.EnableRaisingEvents=true;p.Exited+=delegate{Dispatcher.BeginInvoke(new Action(()=>{Usage.Invalidate();Refresh();}));};}
        }catch(Exception e){MessageBox.Show(e.Message,"QuotaBar");}
    }
    void Save(){
        try{
            Directory.CreateDirectory(Usage.Data);
            File.WriteAllLines(prefs,new[]{Panel.enabled[0].ToString(),Panel.enabled[1].ToString(),offset.ToString(),onlyTray.ToString(),Usage.interval.ToString(),
                pinOn.ToString(),pinLocked.ToString(),pinX.ToString(),pinY.ToString()});
        }catch(Exception e){MessageBox.Show(e.Message);}
        info.Hide();small.InvalidateVisual();big.InvalidateVisual();ShowPin();Follow();Refresh();
    }
    F.ToolStripMenuItem Item(string title,Action action){
        return (F.ToolStripMenuItem)menu.Items.Add(title,null,delegate{action();});
    }
    void StartupOption(bool on){
        try{
            using(var run=Registry.CurrentUser.CreateSubKey(key)){
                if(on)run.SetValue("QuotaBar",command);
                else run.DeleteValue("QuotaBar",false);
            }
        }catch(Exception e){MessageBox.Show(e.Message,"Démarrage de QuotaBar");}
    }
    void Init(bool smoke){
        ShutdownMode=ShutdownMode.OnExplicitShutdown;
        try{
            var p=File.ReadAllLines(prefs);
            Panel.enabled=new[]{bool.Parse(p[0]),bool.Parse(p[1])};
            offset=int.Parse(p[2]);onlyTray=bool.Parse(p[3]);
            int sec=int.Parse(p[4]); if(periods.Contains(sec))Usage.interval=sec;
            pinOn=bool.Parse(p[5]);pinLocked=bool.Parse(p[6]);pinX=int.Parse(p[7]);pinY=int.Parse(p[8]);
        }catch(Exception){}
        Panel.light=LightTheme();
        if(!Panel.enabled.Any(b=>b))Panel.enabled[1]=true;
        bar=Make(small);info=Make(big);
        bar.MouseLeftButtonUp+=delegate{Details();};
        pin=Make(mini);
        pin.MouseLeftButtonDown+=delegate{MovePin();};
        var lockItem=(F.ToolStripMenuItem)pinMenu.Items.Add("Figer la position",null,delegate{pinLocked=!pinLocked;Save();});
        pinMenu.Items.Add("Quotas restants",null,delegate{Details();});
        pinMenu.Items.Add(new F.ToolStripSeparator());
        pinMenu.Items.Add("Fermer la fenêtre flottante",null,delegate{pinOn=false;Save();});
        pinMenu.Opening+=delegate{lockItem.Checked=pinLocked;};
        info.Deactivated+=delegate{info.Hide();};
        info.KeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.Escape)info.Hide();};
        Item("Quotas restants",Details);
        Item("Actualiser",delegate{Usage.Invalidate();Refresh();});
        Item("Connecter Claude Code…",ConnectClaude);
        menu.Items.Add(new F.ToolStripSeparator());
        var providers=new F.ToolStripMenuItem[2];
        for(int i=0;i<2;i++){
            int k=i;
            providers[k]=Item(k==0?"Claude Code":"ChatGPT / Codex",delegate{
                Panel.enabled[k]=!Panel.enabled[k];Save();
            });
        }
        var tray=Item("Icône seule",delegate{onlyTray=!onlyTray;Save();});
        var floatItem=Item("Fenêtre flottante",delegate{pinOn=!pinOn;Save();});
        var every=new F.ToolStripMenuItem("Actualisation");
        foreach(int sec in periods){
            int k=sec;
            var it=(F.ToolStripMenuItem)every.DropDownItems.Add(k<60?k+" secondes":k==60?"1 minute":k/60+" minutes");
            it.Click+=delegate{Usage.interval=k;slow.Interval=TimeSpan.FromSeconds(k);Usage.Invalidate();Save();};
        }
        every.DropDownOpening+=delegate{
            for(int i=0;i<periods.Length;i++)((F.ToolStripMenuItem)every.DropDownItems[i]).Checked=periods[i]==Usage.interval;
        };
        menu.Items.Add(every);
        Item("Décaler vers le début de la barre",delegate{offset+=24;Save();});
        Item("Rapprocher de l’horloge",delegate{offset=Math.Max(0,offset-24);Save();});
        Item("Réinitialiser la position",delegate{offset=0;Save();});
        Func<bool> starts=()=>Equals(Registry.GetValue(@"HKEY_CURRENT_USER\"+key,"QuotaBar",null),command);
        var start=Item("Démarrer avec Windows",delegate{StartupOption(!starts());});
        menu.Opening+=delegate{
            for(int i=0;i<2;i++){
                providers[i].Checked=Panel.enabled[i];providers[i].Enabled=Panel.enabled[1-i];
            }
            tray.Checked=onlyTray; start.Checked=starts(); floatItem.Checked=pinOn;
        };
        menu.Items.Add(new F.ToolStripSeparator());
        Item("Quitter",delegate{Shutdown();});
        using(var bmp=new D.Bitmap(32,32))
        using(var g=D.Graphics.FromImage(bmp))
        using(var orange=new D.Pen(D.Color.Coral,5))
        using(var blue=new D.Pen(D.Color.DodgerBlue,5)){
            g.SmoothingMode=D.Drawing2D.SmoothingMode.AntiAlias;
            g.DrawArc(orange,3,3,26,26,-90,155);g.DrawArc(blue,3,3,26,26,90,155);
            var ptr=bmp.GetHicon();
            icon=new F.NotifyIcon{Icon=(D.Icon)D.Icon.FromHandle(ptr).Clone(),Text="QuotaBar",ContextMenuStrip=menu,Visible=true};
            DestroyIcon(ptr);
        }
        icon.MouseClick+=(o,e)=>{if(e.Button==F.MouseButtons.Left)Details();};
        Exit+=delegate{icon.Visible=false;icon.Dispose();menu.Dispose();};
        if(smoke){Details();info.Hide(); Dispatcher.BeginInvoke(new Action(()=>Shutdown()));return;}
        if(!File.Exists(prefs)){StartupOption(true);Save();}
        ShowPin();
        fast=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(80)};
        fast.Tick+=delegate{Follow();};fast.Start();
        slow=new DispatcherTimer{Interval=TimeSpan.FromSeconds(Usage.interval)};
        slow.Tick+=delegate{Refresh();};slow.Start();Refresh();
    }
    [STAThread] static int Main(string[] args){
        if(args.Contains("--connect") || args.Contains("--disconnect"))return Setup.Run(args.Contains("--disconnect"));
        if(args.Contains("--test"))return Tests.Run();
        if(args.Contains("--previews"))return Previews.Run();
        if(args.Contains("--claude")){try{Usage.Collect();return 0;}catch(Exception){return 1;}}
        bool first;
        using(var guard=new System.Threading.Mutex(true,@"Local\QuotaBar-SNX830",out first)){
            if(!first)return 0;
            var app=new App();try{app.Init(args.Contains("--smoke"));return app.Run();}catch(Exception e){if(args.Contains("--smoke"))File.WriteAllText("smoke.log",e.ToString());else MessageBox.Show(e.Message,"QuotaBar");return 1;}
        }
    }
}


