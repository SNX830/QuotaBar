using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
class Tests{
    static void Check(bool ok){if(!ok)throw new Exception("Test failed");}
    public static int Run(){
        try{
            var u=Usage.Claude(@"{""rate_limits"":{""five_hour"":{""used_percentage"":62,""resets_at"":2000000000},""seven_day"":{""used_percentage"":35,""resets_at"":2000055555}}}");
            Check(u.values[0].Label=="38%" && u.values[1].Label=="65%");
            var v=Usage.Codex(@"{""timestamp"":""2026-01-01T10:00:00Z"",""type"":""event_msg"",""payload"":{""type"":""token_count"",""rate_limits"":{""primary"":{""window_minutes"":300,""used_percent"":85,""resets_at"":2000000000},""secondary"":{""window_minutes"":10080,""used_percent"":48,""resets_at"":2000055555}}}}");
            Check(v.values[0].Label=="15%" && v.values[1].Label=="52%");
            Check(new Meter{left=10,reset=1}.Label=="100%" && Usage.Claude("{}").values[0]==null);
            var c=Usage.ClaudeApi(@"{""five_hour"":{""utilization"":12.5,""resets_at"":""2033-05-18T03:33:20.000000+00:00""},""seven_day"":{""utilization"":40,""resets_at"":null}}");
            Check(c.values[0].Label=="88%" && c.values[0].reset==2000000000 && c.values[1].Label=="60%" && c.values[1].When=="Fenêtre non entamée");
            var x=Usage.CodexApi(@"{""rate_limit"":{""primary_window"":{""used_percent"":97,""limit_window_seconds"":18000,""reset_at"":2000000000},""secondary_window"":{""used_percent"":46,""limit_window_seconds"":604800,""reset_at"":2000055555}}}");
            Check(x.values[0].Label=="3%" && x.values[1].Label=="54%" && x.live);
            var screen=new System.Drawing.Rectangle(0,0,1920,1080);
            Check(App.Visible(new App.R{l=1500,t=1040,r=1800,b=1070},screen));
            Check(App.Visible(new App.R{l=1500,t=1070,r=1800,b=1100},screen));
            Check(!App.Visible(new App.R{l=1500,t=1078,r=1800,b=1108},screen));
            Panel.sources=new[]{u,v};
            foreach(bool detail in new[]{true,false}){
                var p=new Panel(detail);
                p.Measure(new Size(p.W,p.H));p.Arrange(new Rect(0,0,p.W,p.H));p.UpdateLayout();
                var bmp=new RenderTargetBitmap((int)p.W*2,(int)p.H*2,192,192,PixelFormats.Pbgra32);
                // Previews sit on a dark backdrop standing in for the taskbar and the acrylic.
                var back=new DrawingVisual();
                using(var dc=back.RenderOpen())dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0x20,0x20,0x20)),null,new Rect(0,0,p.W,p.H),detail?8:0,detail?8:0);
                bmp.Render(back);bmp.Render(p);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                using(var f=File.Create(detail?"detail.png":"bar.png"))png.Save(f);
            }
            var real=Usage.Latest();
            var cl=Usage.ClaudeNow(); var cx=Usage.CodexNow();
            File.WriteAllText("test.log","OK. Codex local: "+(real.seen!=default(DateTime))+" | Codex direct: "+(cx.live?"oui":cx.note)+" | Claude direct: "+(cl.live?"oui":cl.note));
            return 0;
        }catch(Exception e){File.WriteAllText("test.log",e.ToString());return 1;}
    }
}
