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
    static string prefs=Path.Combine(Usage.Data,"options.txt");
    const string key=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static string command="\""+F.Application.ExecutablePath+"\"";
    F.NotifyIcon icon;
    F.ContextMenuStrip menu=new F.ContextMenuStrip();
    Panel small=new Panel(false),big=new Panel(true);
    Window bar,info;
    int offset;
    bool busy,onlyTray;
    Window Make(Panel panel){
        var w=new Window{Title="QuotaBar",Content=panel,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            ShowActivated=panel==big,ShowInTaskbar=false,Topmost=true,AllowsTransparency=true,Background=Brushes.Transparent};
        w.SourceInitialized+=delegate{
            var src=HwndSource.FromHwnd(new WindowInteropHelper(w).Handle);
            src.AddHook(delegate(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
                if(msg==0x21 && panel==small){handled=true;return new IntPtr(3);}return IntPtr.Zero;
            });
        };
        w.MouseRightButtonUp+=delegate{menu.Show(F.Cursor.Position);};
        return w;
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
    public static bool Visible(R a,D.Rectangle screen){
        var rect=D.Rectangle.FromLTRB(a.l,a.t,a.r,a.b);
        var cut=D.Rectangle.Intersect(rect,screen);
        return cut.Width>=rect.Width-2 && cut.Height>=rect.Height-2 && Math.Min(cut.Width,cut.Height)>=24;
    }
    void Follow(){
        var h=FindWindow("Shell_TrayWnd",null);
        R a,t;
        if(onlyTray || !IsWindowVisible(h) || !GetWindowRect(h,out a)){bar.Hide();return;}
        var screen=F.Screen.FromHandle(h).Bounds;
        var active=GetForegroundWindow();
        if(!Visible(a,screen) || (active!=h && GetWindowRect(active,out t) && t.l<=screen.Left && t.r>=screen.Right && t.t<=screen.Top && t.b>=screen.Bottom && F.Control.MousePosition.Y<a.t)){
            bar.Hide();return;
        }
        double s=GetDpiForWindow(h)/96.0;
        if(s<=0) return;
        Panel.narrow=a.r-a.l<a.b-a.t;
        bool tray=GetWindowRect(FindWindowEx(h,IntPtr.Zero,"TrayNotifyWnd",null),out t);
        int width=(int)Math.Ceiling(s*small.W),height=(int)Math.Ceiling(s*small.H);
        int gap=(int)((8+offset)*s);
        int x=Panel.narrow?a.l+(a.r-a.l-width)/2:(tray?t.l:a.r-(int)(240*s))-width-gap;
        int y=Panel.narrow?(tray?t.t:a.b-(int)(180*s))-height-gap:a.t+(a.b-a.t-height)/2;
        if(x<a.l || y<a.t || x+width>a.r || y+height>a.b){bar.Hide();return;}
        Put(bar,small,x,y,s);
    }
    void Details(){
        if(info.IsVisible){info.Hide();return;}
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
        var next=(Usage[])Panel.sources.Clone();
        await Task.Run(delegate{
            if(Panel.enabled[0]) try{next[0]=Usage.ClaudeNow();} catch(Exception){}
            if(Panel.enabled[1]) try{next[1]=Usage.CodexNow();} catch(Exception){}
        });
        Panel.sources=next;
        small.InvalidateVisual();big.InvalidateVisual();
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
            File.WriteAllLines(prefs,new[]{Panel.enabled[0].ToString(),Panel.enabled[1].ToString(),offset.ToString(),onlyTray.ToString()});
        }catch(Exception e){MessageBox.Show(e.Message);}
        info.Hide();small.InvalidateVisual();big.InvalidateVisual();Follow();Refresh();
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
        }catch(Exception){}
        if(!Panel.enabled.Any(b=>b))Panel.enabled[1]=true;
        bar=Make(small);info=Make(big);
        bar.MouseLeftButtonUp+=delegate{Details();};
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
        Item("Décaler vers le début de la barre",delegate{offset+=24;Save();});
        Item("Rapprocher de l’horloge",delegate{offset=Math.Max(0,offset-24);Save();});
        Item("Réinitialiser la position",delegate{offset=0;Save();});
        Func<bool> starts=()=>Equals(Registry.GetValue(@"HKEY_CURRENT_USER\"+key,"QuotaBar",null),command);
        var start=Item("Démarrer avec Windows",delegate{StartupOption(!starts());});
        menu.Opening+=delegate{
            for(int i=0;i<2;i++){
                providers[i].Checked=Panel.enabled[i];providers[i].Enabled=Panel.enabled[1-i];
            }
            tray.Checked=onlyTray; start.Checked=starts();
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
        var fast=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(80)};
        fast.Tick+=delegate{Follow();};fast.Start();
        var slow=new DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
        slow.Tick+=delegate{Refresh();};slow.Start();Refresh();
    }
    [STAThread] static int Main(string[] args){
        if(args.Contains("--connect") || args.Contains("--disconnect"))return Setup.Run(args.Contains("--disconnect"));
        if(args.Contains("--test"))return Tests.Run();
        if(args.Contains("--claude")){try{Usage.Collect();return 0;}catch(Exception){return 1;}}
        bool first;
        using(var guard=new System.Threading.Mutex(true,@"Local\QuotaBar-SNX830",out first)){
            if(!first)return 0;
            var app=new App();try{app.Init(args.Contains("--smoke"));return app.Run();}catch(Exception e){if(args.Contains("--smoke"))File.WriteAllText("smoke.log",e.ToString());else MessageBox.Show(e.Message,"QuotaBar");return 1;}
        }
    }
}


