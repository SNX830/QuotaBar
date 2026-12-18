using System;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

// Renders the README images with demo data: QuotaBar.exe --previews writes them to docs\.
// The acrylic of Windows cannot be captured offline, so it is imitated with a blurred wallpaper.
class Previews {
    const double S=2;      // output pixels per DIP
    const double Pad=120;  // wallpaper margin so the blur does not darken the edges
    static Color C(string s){return (Color)ColorConverter.ConvertFromString(s);}
    static RenderTargetBitmap Shot(Visual v,double w,double h){
        var b=new RenderTargetBitmap((int)Math.Ceiling(w*S),(int)Math.Ceiling(h*S),96*S,96*S,PixelFormats.Pbgra32);
        b.Render(v); return b;
    }
    static RenderTargetBitmap Element(FrameworkElement e,double w,double h){
        e.Measure(new Size(w,h)); e.Arrange(new Rect(0,0,w,h)); e.UpdateLayout(); return Shot(e,w,h);
    }
    // A Windows 11 style bloom, drawn larger than the image by Pad on every side.
    static BitmapSource Wallpaper(double w,double h){
        double W=w+2*Pad,H=h+2*Pad;
        var v=new DrawingVisual();
        using(var dc=v.RenderOpen()){
            dc.DrawRectangle(new LinearGradientBrush(C("#050C1F"),C("#0A2463"),35),null,new Rect(0,0,W,H));
            Petal(dc,W*.62,H*.70,W*.55,H*.42,-18,"#C02F6BFF");
            Petal(dc,W*.80,H*.52,W*.34,H*.30,-32,"#A06FA8FF");
            Petal(dc,W*.40,H*.92,W*.48,H*.26,8,"#902250E0");
            Petal(dc,W*.92,H*.82,W*.30,H*.24,-50,"#80A9CCFF");
            Petal(dc,W*.18,H*.30,W*.30,H*.22,25,"#501C3FB0");
        }
        return Shot(v,W,H);
    }
    static void Petal(DrawingContext dc,double x,double y,double rx,double ry,double angle,string color){
        var c=C(color);
        var brush=new RadialGradientBrush(c,Color.FromArgb(0,c.R,c.G,c.B));
        dc.PushTransform(new RotateTransform(angle,x,y));
        dc.DrawEllipse(brush,null,new Point(x,y),rx,ry);
        dc.Pop();
    }
    static BitmapSource Blur(BitmapSource wall,double w,double h){
        var canvas=new Canvas{Width=w,Height=h};
        var img=new Image{Source=wall,Width=w+2*Pad,Height=h+2*Pad,Effect=new BlurEffect{Radius=36,KernelType=KernelType.Gaussian}};
        Canvas.SetLeft(img,-Pad); Canvas.SetTop(img,-Pad);
        canvas.Children.Add(img);
        return Element(canvas,w,h);
    }
    static void Glass(DrawingContext dc,BitmapSource blurred,Rect r,double radius,Size full){
        for(int i=1;i<=8;i++)  // soft shadow
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(7,0,0,0)),null,new Rect(r.X-i,r.Y-i+3,r.Width+2*i,r.Height+2*i),radius+i,radius+i);
        dc.PushClip(new RectangleGeometry(r,radius,radius));
        dc.DrawImage(blurred,new Rect(0,0,full.Width,full.Height));
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0xB4,0x1E,0x1F,0x24)),null,r);
        dc.Pop();
        dc.DrawRoundedRectangle(null,new Pen(new SolidColorBrush(Color.FromArgb(0x38,255,255,255)),1),
            new Rect(r.X+.5,r.Y+.5,r.Width-1,r.Height-1),radius,radius);
    }
    static void Text(DrawingContext dc,string s,double x,double y,double size,Brush ink,TextAlignment align=TextAlignment.Left){
        var ft=new FormattedText(s,CultureInfo.GetCultureInfo("fr-FR"),FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),size,ink,S);
        ft.TextAlignment=align;
        dc.DrawText(ft,new Point(x,y));
    }
    static BitmapSource Render(Panel p){return Element(p,p.W,p.H);}
    static void Save(BitmapSource b,string name){
        var e=new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
        using(var f=File.Create(Path.Combine("docs",name))) e.Save(f);
    }
    static Usage Demo(double h5,double d7,double inH,double inD){
        long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return new Usage{live=true,seen=DateTime.Today.AddHours(15).AddMinutes(7),values=new[]{
            new Meter{left=h5,reset=now+(long)(inH*3600)},new Meter{left=d7,reset=now+(long)(inD*86400)}}};
    }
    public static int Run(){
        try{
            Directory.CreateDirectory("docs");
            Panel.sources=new[]{Demo(62,81,2.2,4.3),Demo(38,54,3.7,5.2)};
            Panel.enabled=new[]{true,true};
            Panel.narrow=false; Panel.light=false;
            var bar=new Panel(false); var detail=new Panel(true); var mini=new Panel(false,true);
            var barImg=Render(bar); var detailImg=Render(detail); var miniImg=Render(mini);

            // Overview: desktop corner with the transparent taskbar, the meter, the panel and the floating window.
            double w=1120,h=560,tb=48;
            var wall=Wallpaper(w,h); var blurred=Blur(wall,w,h); var full=new Size(w,h);
            var v=new DrawingVisual();
            using(var dc=v.RenderOpen()){
                dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
                dc.DrawImage(wall,new Rect(-Pad,-Pad,w+2*Pad,h+2*Pad));
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0x26,0,0,0)),null,new Rect(0,h-tb,w,tb));
                var white=new SolidColorBrush(Color.FromArgb(0xF0,255,255,255));
                Text(dc,"15:07",w-14-80,h-tb+7,12,white,TextAlignment.Right);
                Text(dc,DateTime.Today.ToString("dd/MM/yyyy"),w-14-80,h-tb+24,12,white,TextAlignment.Right);
                Text(dc,"⌃",w-140,h-tb+12,15,white);
                double bx=w-160-bar.W, by=h-tb+(tb-bar.H)/2;
                dc.DrawImage(barImg,new Rect(bx,by,bar.W,bar.H));
                var pr=new Rect(Math.Min(w-12-detail.W,bx+bar.W/2-detail.W/2),h-tb-12-detail.H,detail.W,detail.H);
                Glass(dc,blurred,pr,8,full);
                dc.DrawImage(detailImg,pr);
                var fr=new Rect(40,40,mini.W,mini.H);
                Glass(dc,blurred,fr,8,full);
                dc.DrawImage(miniImg,fr);
                dc.Pop();
            }
            var hero=Shot(v,w,h);
            Save(hero,"apercu.png");

            // Close-up of the taskbar meter, cut from the overview.
            double cx=w-160-bar.W-40;
            Save(new CroppedBitmap(hero,new Int32Rect((int)(cx*S),(int)((h-tb)*S),(int)((w-cx)*S),(int)(tb*S))),"barre.png");

            // Close-ups of the detail panel and of the floating window on their glass.
            foreach(var item in new[]{Tuple.Create(detail,detailImg,"panneau.png"),Tuple.Create(mini,miniImg,"flottante.png")}){
                double m=28,ww=item.Item1.W+2*m,hh=item.Item1.H+2*m;
                var wl=Wallpaper(ww,hh); var bl=Blur(wl,ww,hh);
                var v3=new DrawingVisual();
                using(var dc=v3.RenderOpen()){
                    dc.DrawImage(wl,new Rect(-Pad,-Pad,ww+2*Pad,hh+2*Pad));
                    var r=new Rect(m,m,item.Item1.W,item.Item1.H);
                    Glass(dc,bl,r,8,new Size(ww,hh));
                    dc.DrawImage(item.Item2,r);
                }
                Save(Shot(v3,ww,hh),item.Item3);
            }
            return 0;
        }catch(Exception e){File.WriteAllText("previews.log",e.ToString());return 1;}
    }
}
