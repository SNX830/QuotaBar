using System;
using System.Windows;
using System.Windows.Media;
using System.Globalization;
using System.Linq;

class Panel : FrameworkElement {
    public static Usage[] sources={new Usage(),new Usage()};
    public static bool[] enabled={true,true};
    public static bool narrow;
    readonly bool detail,floating;
    public Panel(bool big,bool floats=false){detail=big; floating=floats; IsHitTestVisible=true;}
    public int Count {get{return enabled.Count(x=>x);}}
    // floating: the movable always-on-top window, one provider per line.
    public double W {get{return detail?380:floating?164:narrow?88:Count*156+4;}}
    public double H {get{return detail?Count*125+48:floating?Count*26+10:narrow?Count*50+6:30;}}
    static Brush Ink(string s){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));}
    // Follows the Windows taskbar theme (light or dark), like the system flyouts.
    public static bool light;
    static Brush white {get{return light?Ink("#E6000000"):Ink("#FFFFFFFF");}}
    static Brush muted {get{return light?Ink("#9E000000"):Ink("#C5FFFFFF");}}
    static Brush track {get{return light?Ink("#24000000"):Ink("#33FFFFFF");}}
    static FontFamily font=Fonts.SystemFontFamilies.Any(f=>f.Source=="Segoe UI Variable Text")?new FontFamily("Segoe UI Variable Text"):new FontFamily("Segoe UI");
    static Brush[] colors={Ink("#FF996C"),Ink("#6DACFF")};
    void Text(DrawingContext dc,string label,double x,double y,double size,Brush ink,bool bold=false){
        var ft=new FormattedText(label,CultureInfo.GetCultureInfo("fr-FR"),FlowDirection.LeftToRight,
            new Typeface(font,FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),size,ink,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(ft,new Point(x,y));
    }
    static void Ring(DrawingContext dc,double x,double y,double r,Brush ink,Meter m){
        double width=r>10?5:2.6;
        dc.DrawEllipse(null,new Pen(track,width),new Point(x,y),r,r);
        if(m==null || m.Left<=0) return;
        double left=m.Left;
        var pen=new Pen(ink,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        if(left>=100){dc.DrawEllipse(null,pen,new Point(x,y),r,r);return;}
        double angle=left*Math.PI/50;
        var path=new StreamGeometry();
        using(var g=path.Open()){
            g.BeginFigure(new Point(x,y-r),false,false);
            g.ArcTo(new Point(x+r*Math.Sin(angle),y-r*Math.Cos(angle)),new Size(r,r),0,left>50,SweepDirection.Clockwise,true,false);
        }
        dc.DrawGeometry(null,pen,path);
    }
    protected override void OnRender(DrawingContext dc){
        // No background: the panel shows the Windows acrylic behind it, and the bar shows the
        // taskbar itself. Alpha 1 keeps the bar clickable while staying invisible.
        dc.DrawRectangle(detail||floating?Brushes.Transparent:Ink("#01000000"),null,new Rect(0,0,W,H));
        if(detail){
            Text(dc,"Quotas restants",18,11,17,white,true);
            Text(dc,"5 HEURES   /   7 JOURS",251,17,10,muted,true);
        }
        int row=0;
        for(int i=0;i<2;i++){
            if(!enabled[i]) continue;
            Usage u=sources[i]; Brush color=colors[i];
            double y=45+125*row;
            if(detail){
                dc.DrawLine(new Pen(track,1),new Point(18,y),new Point(W-18,y));
                dc.DrawEllipse(color,null,new Point(24,y+22),4.5,4.5);
                Text(dc,i==0?"Claude Code":"ChatGPT / Codex",36,y+11,15,white,true);
                string seen=u.note!=null?u.note:u.seen==default(DateTime)?"En attente":u.seen.ToString(u.live?"'À jour · 'HH:mm":"'Relevé le 'dd/MM' à 'HH:mm");
                Text(dc,seen,246,y+14,11,muted);
            }
            for(int j=0;j<2;j++){
                Meter m=u.values[j];
                if(detail){
                    double x=18+177*j;
                    Ring(dc,x+25,y+74,22,color,m);
                    Text(dc,j==0?"5 heures":"Semaine",x+60,y+43,12,muted);
                    Text(dc,Usage.Show(m),x+59,y+57,24,white,true);
                    string date=m==null?"Indisponible":m.When;
                    Text(dc,date,x+60,y+91,11,muted);
                } else {
                    double x=floating?9+j*76:narrow?6:9+row*156+j*76, top=floating?5+26*row:narrow?3+50*row+25*j:3;
                    Ring(dc,x+9,top+12,7,color,m);
                    Text(dc,j==0?"5h":"7j",x+21,top+5,10.5,muted,true);
                    Text(dc,Usage.Show(m),x+37,top+3,12.5,white,true);
                }
            }
            row++;
        }
    }
    static Color InkColor(string s){return (Color)ColorConverter.ConvertFromString(s);}
}

