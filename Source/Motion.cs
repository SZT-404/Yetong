using System.Windows.Automation;
using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class Signal {
    bool blinkOn=true, tearOn=true, openingOn=true, openingPending, inOpening;
    readonly Random chance=new Random();
    readonly DispatcherTimer cue=new DispatcherTimer(DispatcherPriority.Render);
    readonly Stopwatch film=new Stopwatch();
    long nextBlink,nextTear;
    int bandY, bandH, bandOffset,bodyY,waistY;
    ImageSource dressBase;
    bool idleRunning;
    IntPtr openingHost;
    ImageSource stillFrame;
    readonly Image curtain=new Image{Stretch=Stretch.Fill,Visibility=Visibility.Collapsed,ClipToBounds=true};
    internal const int BlackEnd=2220, Wake=BlackEnd+170, IntroLength=FadeChat+400;
    // The desktop shell exposes no network-ready flag. A visible composer
    // or workspace tab is an optional hint, never a prerequisite for use.
    internal sealed class SplashClock {
        internal const int HoldAt=1800,MaxWait=2500;
        internal volatile bool ready,closed;
        double extra;
        internal double Time(double elapsed){
            if(!ready&&elapsed>HoldAt)extra=Math.Min(elapsed-HoldAt,MaxWait);
            return elapsed-extra;
        }
        // Track the frame actually requested by WPF, separately from the
        // loading gate. A busy startup must not seek past the eyelids.
        double presented,deferred;
        internal double FrameTime(double elapsed){
            double ms=Time(elapsed)-deferred;
            if(presented<PullStart&&ms>BlackEnd){
                // Normal frame rates use real time. Carry large gaps forward
                // so the pupil, two pulses and camera share the same clock.
                double limit=Math.Max(BlackEnd,presented)+50;
                if(ms>limit){deferred+=ms-limit;ms=limit;}
            }
            return presented=ms;
        }
        internal void Begin(IntPtr host,bool replay){
            ready=true;
            if(replay)return;
            try{
                uint pid;GetWindowThreadProcessId(host,out pid);
                using(var process=Process.GetProcessById((int)pid)){
                    if((DateTime.Now-process.StartTime).TotalSeconds>45)return;
                }
                ready=false;
                System.Threading.ThreadPool.QueueUserWorkItem(delegate{
                    try{
                        var check=Stopwatch.StartNew();
                        var cond=new OrCondition(
                            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),
                            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem));
                        while(!closed&&check.ElapsedMilliseconds<HoldAt+MaxWait){
                            System.Threading.Thread.Sleep(240);
                            if(closed)break;
                            var window=AutomationElement.FromHandle(host);
                            var element=window.FindFirst(TreeScope.Descendants,cond);
                            if(element!=null&&!element.Current.IsOffscreen&&!element.Current.BoundingRectangle.IsEmpty)break;
                        }
                    }catch(Exception){ /* Unavailable accessibility provider: use normal timing. */ }
                    finally{ready=true;}
                });
            }catch(Exception){ready=true;}
        }
    }
    SplashClock splash;
    bool replaying;
    // The original blossom remains centered and intact. Separate horn
    // silhouettes and a ruby echo the dragon portrait around its clear space.
    static readonly Geometry blossom=PathOf("F1 M508.749 317.399C516.777 287.314 508.991 253.884 485.389 230.282C461.788 206.681 428.36 198.895 398.273 206.923C376.231 184.928 343.39 174.956 311.148 183.596C278.906 192.234 255.45 217.292 247.36 247.361C217.291 255.451 192.233 278.91 183.595 311.149C174.957 343.391 184.927 376.232 206.924 398.274C198.896 428.359 206.683 461.789 230.284 485.391C253.885 508.992 287.313 516.779 317.401 508.75C339.442 530.745 372.286 540.717 404.525 532.079C436.767 523.441 460.223 498.384 468.313 468.315C498.383 460.224 523.44 436.766 532.078 404.526C540.716 372.285 530.747 339.443 508.749 317.402V317.399ZM470.899 244.776C486.892 260.77 493.488 282.601 490.687 303.412L415.577 260.046C412.411 258.218 408.509 258.218 405.345 260.046L317.401 310.82V277.526C317.401 275.191 318.652 273.005 320.676 271.837L387.644 233.174C414.178 218.353 448.346 222.223 470.901 244.776H470.899ZM357.837 311.144L398.275 334.491V381.185L357.837 404.532L317.398 381.185V334.491L357.837 311.144ZM264.776 269.693C265.207 239.305 285.644 211.649 316.453 203.393C338.3 197.54 360.505 202.744 377.127 215.573L302.014 258.937C298.848 260.764 296.898 264.144 296.898 267.798V369.346L268.065 352.699C266.043 351.531 264.776 349.353 264.776 347.017V269.691V269.693ZM203.391 316.454C209.244 294.608 224.854 277.978 244.276 269.999V356.73C244.276 360.384 246.226 363.763 249.392 365.591L337.337 416.365L308.503 433.013C306.481 434.181 303.961 434.188 301.939 433.02L234.971 394.357C208.868 378.789 195.138 347.261 203.391 316.454ZM244.775 470.9C228.781 454.906 222.186 433.075 224.986 412.264L300.096 455.63C303.263 457.457 307.164 457.457 310.328 455.63L398.273 404.856V438.149C398.273 440.485 397.022 442.671 394.997 443.839L328.029 482.502C301.495 497.322 267.327 493.452 244.772 470.9H244.775ZM450.897 445.982C450.466 476.371 430.029 504.027 399.22 512.283C377.373 518.136 355.168 512.932 338.547 500.102L413.659 456.738C416.826 454.911 418.775 451.532 418.775 447.877V346.329L447.609 362.977C449.631 364.145 450.897 366.323 450.897 368.659V445.985V445.982ZM512.282 399.221C506.429 421.068 490.819 437.697 471.397 445.676V358.946C471.397 355.292 469.448 351.912 466.281 350.085L378.336 299.311L407.17 282.663C409.192 281.495 411.712 281.487 413.734 282.655L480.702 321.318C506.805 336.887 520.536 368.415 512.282 399.221Z");
    // One continuous taper per side, matching the portrait's segmented horns.
    static readonly Geometry horn=PathOf(
        "M-22,-38 Q-28,-29 -37,-26 C-46,-30 -53,-41 -51,-50 "+
        "C-50,-64 -37,-68 -39,-82 Q-31,-72 -36,-60 C-40,-50 -35,-44 -22,-38Z");
    static readonly Geometry hornShade=PathOf(
        "M-37,-26 C-46,-30 -53,-41 -51,-50 Q-50,-59 -44,-65 "+
        "C-53,-45 -37,-33 -26,-40 L-22,-38 Q-28,-29 -37,-26Z");
    static readonly Geometry hornLight=PathOf(
        "M-39,-82 Q-34,-74 -39,-63 Q-43,-55 -40,-48 Q-45,-53 -42,-62 Q-36,-74 -39,-82Z");
    static readonly Geometry hornRings=PathOf(
        "M-51,-50 Q-45,-58 -36.8,-57.5 M-49.5,-40 Q-45,-49 -36.5,-49 "+
        "M-44,-32 Q-40,-42 -31,-43 M-46.5,-64 Q-42,-67 -35,-65");
    static readonly Pen hornLine=new Pen(Ink("#31294f"),1.45);
    static readonly Geometry splashJewel=PathOf("M0,48 L5,55 0,64 -5,55 Z");
    static readonly Geometry rail=PathOf("M-57,55 L-11,54 -8,55 -11,56 Z M57,55 L11,54 8,55 11,56 Z");
    static readonly Brush frost=Ink("#F5F3FF");
    static Pen Contour(Brush brush,double width){
        var pen=new Pen(brush,width){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        pen.Freeze();return pen;
    }
    static readonly Brush silverInk=Ink("#A4ACD8");
    // The grain lives in artwork coordinates. A frozen tile follows the camera
    // and signal slices without repainting or changing its seed between frames.
    static ImageBrush PencilTexture(double scale,bool soft){
        const int side=192;
        var data=new byte[side*side*4];
        var noise=new Random(soft?641:1729);
        for(int y=0;y<side;y++){
            double row=.77+.23*noise.NextDouble();
            for(int x=0;x<side;x++){
                int i=4*(side*y+x);
                double grain=noise.NextDouble();
                double weight=.74+.22*Math.Sin((x+2*y)*Math.PI/48)+.13*Math.Sin((x-y)*Math.PI/8)+.09*Math.Sin(y*Math.PI/3);
                double a=soft?grain*grain*.63:(.57+.68*grain)*row*weight;
                data[i]=216;data[i+1]=172;data[i+2]=164;
                data[i+3]=(byte)Clamp((int)(a*255),0,255);
            }
        }
        var tile=BitmapSource.Create(side,side,96,96,PixelFormats.Bgra32,null,data,side*4);
        tile.Freeze();
        var texture=new ImageBrush(tile){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,
            Viewport=new Rect(0,0,side*scale,side*scale)};
        texture.Freeze();return texture;
    }
    sealed class Pencil{
        readonly Pen dry,core,edge;
        readonly TranslateTransform lift;
        internal Pencil(double width,bool small=false){
            var graphite=small?smallGrain:grain;
            var crumbs=small?smallFlecks:flecks;
            dry=Contour(crumbs,width*1.84);
            core=Contour(graphite,width);
            edge=Contour(graphite,width*.39);
            lift=new TranslateTransform(-width*.47,width*.52);
            lift.Freeze();
        }
        internal void Trace(DrawingContext dc,Geometry path){
            dc.DrawGeometry(null,dry,path);
            dc.PushTransform(lift);
            dc.DrawGeometry(null,edge,path);
            dc.Pop();
            dc.DrawGeometry(null,core,path);
        }
    }
    static readonly ImageBrush grain=PencilTexture(1.85,false),flecks=PencilTexture(1.45,true),
        smallGrain=PencilTexture(.42,false),smallFlecks=PencilTexture(.32,true);
    static readonly Pencil lashPencil=new Pencil(5.4),finePencil=new Pencil(3.7),irisPencil=new Pencil(6.1),
        hairline=new Pencil(2.5),markPencil=new Pencil(7.8),hornPencil=new Pencil(1.9,true),etchPencil=new Pencil(1.2,true);

    // Tuck the short roots into the outside strands of the knot. The mark
    // is rotationally symmetric, so its two edges differ at equal heights.
    const string badgeArc=
        "M-37 -1 Q-52 -3 -66 -21 Q-116 -16 -135 21 "+
        "C-121 4 -97 1 -89 24 Q-74 4 -59 23 ";
    static readonly Geometry badgeLeft=PathOf(badgeArc+"Q-51 10 -32 8Z");
    static readonly Geometry badgeRight=PathOf(badgeArc+"Q-53 10 -37 10Z");
    static readonly Geometry badgeShade=PathOf(
        "M-136 21 Q-104 -13 -74 -15 L-76 -8 -70 -14 "+
        "Q-70 -8 -63 -2 L-65 -10 Q-53 6 -35 8 L-33 -6 -71 -32Z");
    static readonly Geometry badgeLight=PathOf(
        "M-135 21 Q-112 -3 -100 4 L-101 1 Q-89 4 -89 24Z "+
        "M-88 22 Q-79 2 -68 9 L-69 6 Q-61 11 -59 23Z");
    static readonly Geometry badgeBone=PathOf(
        "M-36 -4 Q-52 -5 -62 -23 Q-60 -30 -61 -39 "+
        "Q-70 -34 -71 -25 Q-78 -22 -96 -19 L-101 -21 -101 -17 "+
        "Q-125 -7 -136 22 Q-118 -10 -74 -18 "+
        "Q-84 -6 -89 23 Q-80 -8 -68 -16 Q-62 -6 -59 22 "+
        "Q-58 4 -62 -11 Q-51 0 -36 2Z");
    static readonly Geometry badgeEtch=PathOf(
        "M-70 -26 Q-67 -23 -62 -25 M-57 -15 L-60 -12 M-50 -9 L-52 -6");
    static readonly Pen wingLine=Contour(Ink("#31294F"),1.12);
    void DrawBadgeWing(DrawingContext dc,bool left){
        Geometry badgeWeb=left?badgeLeft:badgeRight;
        if(theme==4){
            hornPencil.Trace(dc,badgeWeb);hornPencil.Trace(dc,badgeBone);
            etchPencil.Trace(dc,badgeEtch);return;
        }
        dc.DrawGeometry(Look.silver,null,badgeWeb);
        dc.PushClip(badgeWeb);
        dc.DrawGeometry(Look.shade,null,badgeShade);
        dc.DrawGeometry(frost,null,badgeLight);
        dc.Pop();
        dc.DrawGeometry(frost,wingLine,badgeBone);
        dc.DrawGeometry(null,wingLine,badgeEtch);
    }

    void DrawSplash(DrawingContext dc,Rect screen,double ms,double clock){
        double alpha=Ease((ms-42)/203)*(1-Ease((ms-(BlackEnd-330))/296));
        if(alpha<=0)return;
        double k=Math.Min(1.14,Math.Min(screen.Width,screen.Height)/820.0);
        k=Math.Max(.54,k);
        dc.PushTransform(new MatrixTransform(k,0,0,k,screen.Width*.5,screen.Height*.5));
        dc.PushOpacity(alpha);
        dc.PushOpacity(Ease((ms-145)/250));
        DrawBadgeWing(dc,true);
        dc.PushTransform(new ScaleTransform(-1,1));
        DrawBadgeWing(dc,false);
        dc.Pop();dc.Pop();
        dc.PushTransform(new MatrixTransform(.219,0,0,.219,-358*.219,-358*.219));
        if(theme==4)markPencil.Trace(dc,blossom);else dc.DrawGeometry(frost,null,blossom);
        dc.Pop();
        dc.PushOpacity(Ease((ms-145)/250));
        for(int i=0;i<2;i++){
            dc.PushTransform(new ScaleTransform(i==0?1:-1,1));

            if(theme==4)hornPencil.Trace(dc,horn);else dc.DrawGeometry(Look.silver,null,horn);
            dc.PushClip(horn);
            if(theme!=4)dc.DrawGeometry(Look.shade,null,hornShade);
            if(theme!=4)dc.DrawGeometry(frost,null,hornLight);
            if(theme==4)etchPencil.Trace(dc,hornRings);else dc.DrawGeometry(null,hornLine,hornRings);
            dc.Pop();
            dc.Pop();
        }
        if(theme==4)etchPencil.Trace(dc,rail);else dc.DrawGeometry(Look.shade,null,rail);
        dc.PushOpacity(.62+.38*Math.Cos((clock-470)*Math.PI/480));
        if(theme==4)hornPencil.Trace(dc,splashJewel);else dc.DrawGeometry(Look.accent,null,splashJewel);
        if(theme!=4)dc.DrawGeometry(Look.silver,null,gemFacet);
        dc.Pop();dc.Pop();dc.Pop();dc.Pop();
    }
    static readonly Geometry gemFacet=PathOf("M0,48 L-5,55 -1,54 Z");

    static double Ease(double t){
        if(t<=0)return 0;if(t>=1)return 1;
        return t*t*(3-2*t);
    }
    static double Shut(double ms,double close,double rest,double lift){
        return Ease(ms/close)*(1-Ease((ms-close-rest)/lift));
    }
    static SolidColorBrush Ink(string hex){
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;
    }
    static Geometry PathOf(string path){
        var g=Geometry.Parse(path);g.Freeze();return g;
    }
    static Point Pt(double x,double y){return new Point(x,y);}
    // Upper and lower lids share the lash line when closed. The pupil stays fixed.
    void Lids(DrawingContext dc,double t,bool rgb){
        if(t<=0)return;
        Brush black=Ink(new[]{"#0A0629","#1C0C32","#081530","#2A144E","#A4ACD8"}[theme]);
        var skin=new LinearGradientBrush(
            ((SolidColorBrush)Ink(new[]{"#B49BC2","#AA8CD0","#7F9ACA","#B4B1CB","#090922"}[theme])).Color,
            ((SolidColorBrush)Ink(new[]{"#C3A4C9","#DCACEE","#A1CADF","#DADEEA","#090922"}[theme])).Color,90);
        var shade=Ink("#522C183E");
        var scan=new Pen(Ink("#120E092D"),2.1);
        var light=new Pen(Ink("#14FFE8F6"),1.8);
        // Individual contours preserve the asymmetrical tilt, bangs and temples.
        for(int k=0;k<2;k++){
            bool left=k==0;
            var patch=PathOf(left?
              "M1073 428 L1086 425 1080 417 Q1117 409 1148 415 Q1186 423 1199 446 L1190 453 Q1165 466 1131 465 L1100 450Z":
              "M1257 412 Q1269 390 1310 372 L1332 365 1372 357 1364 364 1386 360 1370 389 Q1352 425 1280 423 L1259 419Z");
            Point a=left?Pt(1086+8*t,431+8*t):Pt(1266+8*t,412+3*t);
            Point b=left?Pt(1117,409+56*t):Pt(1286,380+47*t);
            Point c=left?Pt(1173,414+49*t):Pt(1342,362+54*t);
            Point z=left?Pt(1193-5*t,445+2*t):Pt(1375-12*t,373+19*t);
            var lid=new PathFigure{StartPoint=a,IsClosed=true};
            lid.Segments.Add(new BezierSegment(b,c,z,true));
            if(left){lid.Segments.Add(new LineSegment(Pt(1210,405),true));lid.Segments.Add(new LineSegment(Pt(1050,400),true));}
            else{lid.Segments.Add(new LineSegment(Pt(1410,340),true));lid.Segments.Add(new LineSegment(Pt(1250,345),true));}
            var mask=new PathGeometry(new[]{lid});
            dc.PushClip(patch);
            dc.PushOpacity(Ease(t*5));
            if(t<.94)dc.PushClip(mask);
            dc.DrawRectangle(skin,null, new Rect(1048,345,365,126));
            if(theme!=4)for(double y=351.5;y<=466;y+=5){
                dc.DrawLine(scan,Pt(1050,y),Pt(1408,y));
                dc.DrawLine(light,Pt(1050,y+2.5),Pt(1408,y+2.5));
            }
            if(t<.94)dc.Pop();
            dc.Pop();dc.Pop();
            dc.PushOpacity(Ease(t*5));
            var cushion=new RadialGradientBrush{RadiusX=.51,RadiusY=.53,Center=Pt(.5,.5),GradientOrigin=Pt(.5,.5)};
            cushion.GradientStops.Add(Alpha(.48,1));cushion.GradientStops.Add(Alpha(1,0));
            dc.PushOpacityMask(cushion);
            if(left){
                dc.PushClip(new RectangleGeometry(new Rect(1060,398,57,58)));
                dc.DrawRectangle(skin,null,new Rect(1080,402,39,54));
                dc.DrawGeometry(Ink(new[]{"#675B9F","#624F8D","#48679C","#A39DC0","#090922"}[theme]),null,
                    PathOf("M1055 398 H1082 Q1086 423 1096 439 L1094 459 L1055 452Z"));
                dc.DrawGeometry(Ink(new[]{"#A08DB9","#A388C2","#95ACCD","#CAC9DE","#090922"}[theme]),null,
                    PathOf("M1079 397 L1086 396 Q1091 418 1108 435 Q1093 428 1082 409Z"));
                dc.DrawGeometry(null,new Pen(theme==3?snowInk:Ink("#1C1542"),2),PathOf("M1071 405 Q1068 428 1093 456 M1086 396 Q1091 418 1108 435"));
                dc.DrawGeometry(null,new Pen(theme==3?snowInk:Ink("#38305A"),1.25),PathOf("M1078 396 Q1083 419 1108 435"));
                dc.Pop();
            }else{
                dc.PushClip(new RectangleGeometry(new Rect(1354,340,55,61)));
                dc.DrawRectangle(skin,null,new Rect(1354,335,55,70));
                dc.DrawGeometry(Ink(new[]{"#B8A2CA","#B49BD5","#8FA5CD","#D1D1E1","#090922"}[theme]),null,
                    PathOf("M1373 339 Q1381 365 1371 402 H1407 V339Z"));
                dc.DrawGeometry(null,new Pen(theme==3?snowInk:Ink("#22183E"),1.95),PathOf("M1373 339 Q1382 364 1371 402"));
                dc.Pop();
            }
            if(theme!=4)for(double y=341.5;y<456;y+=5){
                double x=left?1060:1364;
                if(left?y<398:y>401)continue;
                dc.DrawLine(scan,Pt(x,y),Pt(x+(left?57:43),y));
                dc.DrawLine(light,Pt(x,y+2.5),Pt(x+(left?57:43),y+2.5));
            }
            dc.Pop();dc.Pop();
            var lash=new PathFigure{StartPoint=a,IsClosed=true};
            lash.Segments.Add(new BezierSegment(b,c,z,true));
            double thick=13-6*t;
            lash.Segments.Add(new BezierSegment(Pt(c.X,c.Y+thick),Pt(b.X,b.Y+thick),a,true));
            var line=new PathGeometry(new[]{lash});
            if(t<.86){
                double tip=1-t;
                var wing=new PathFigure{StartPoint=left?a:z,IsClosed=true};
                double xx=wing.StartPoint.X,yy=wing.StartPoint.Y,side=left?1:-1;
                wing.Segments.Add(new LineSegment(Pt(xx-21*side*tip,yy-(left?2:10)*tip),true));
                wing.Segments.Add(new QuadraticBezierSegment(Pt(xx+3*side,yy+6*tip),Pt(xx+10*side,yy+(left?1:5)),true));
                line.Figures.Add(wing);
            }
            double dir=left?1:-1;
            if(rgb){
                dc.PushOpacity(.57*Separation/100);
                dc.PushTransform(new TranslateTransform(-4,0));dc.DrawGeometry(Look.accent,null,line);dc.Pop();
                dc.PushTransform(new TranslateTransform(4,0));dc.DrawGeometry(Look.fringe,null,line);dc.Pop();
                dc.Pop();
            }
            dc.DrawGeometry(black,new Pen(black,1.2),line);
            for(int i=0;i<3;i++){
                double u=left?.11+i*.106:.89-i*.106, v=1-u;
                var p=Pt(a.X*v*v*v+3*b.X*v*v*u+3*c.X*v*u*u+z.X*u*u*u,a.Y*v*v*v+3*b.Y*v*v*u+3*c.Y*v*u*u+z.Y*u*u*u+2);
                var tip=Pt(p.X-dir*(10-i*2),p.Y-4+t*(10-i));
                var flick=new PathFigure{StartPoint=p,IsClosed=true};
                flick.Segments.Add(new LineSegment(tip,true));
                flick.Segments.Add(new LineSegment(Pt(p.X+dir*3.5,p.Y-1),true));
                dc.DrawGeometry(black,null,new PathGeometry(new[]{flick}));
            }
            if(t>.45){
                dc.PushOpacity(Ease((t-.45)*2));
                dc.DrawGeometry(null,new Pen(shade,1.7),PathOf(left?"M1101 428 Q1142 420 1176 437":"M1284 399 Q1317 374 1354 377"));
                dc.Pop();
            }
        }
    }
    static DrawingImage Picture(Action<DrawingContext> draw){
        var g=new DrawingGroup();
        using(var dc=g.Open())draw(dc);
        var image=new DrawingImage(g);image.Freeze();return image;
    }
    static readonly Rect full=new Rect(0,0,1586,992);
    // Remove the old eye contours instead of covering them with painted skin.
    static readonly Geometry inkWindows=PathOf("F0 "+
        "M1068 416 Q1146 380 1202 444 L1192 462 Q1121 476 1089 444Z "+
        "M1257 411 Q1301 351 1398 348 L1368 391 Q1342 435 1261 423Z");
    static readonly Geometry inkFace=Geometry.Combine(new RectangleGeometry(full),inkWindows,GeometryCombineMode.Exclude,null);
    ImageSource ClosedFrame(ImageSource art,double t,bool rgb){
        if(t<=.005)return art;
        if(theme==4)return Picture(delegate(DrawingContext dc){
            dc.PushClip(inkFace);dc.DrawImage(art,full);dc.Pop();
            double weight=Ease(t*6);
            if(weight<1){
                dc.PushClip(inkWindows);dc.PushOpacity(1-weight);dc.DrawImage(art,full);dc.Pop();dc.Pop();
            }
            DrawEyesAt(dc,t,weight,0,0);
        });
        return Picture(delegate(DrawingContext dc){
            dc.DrawImage(art,full);
            Lids(dc,t,rgb);
        });
    }
    static void Slice(DrawingContext dc,ImageSource art,int top,int height,double dx,bool whole=false){
        dc.PushClip(new RectangleGeometry(new Rect(765,top,821,height)));
        dc.DrawImage(art,new Rect(dx,0,1586,whole?1586:992));dc.Pop();
    }
    ImageSource BrokenFrame(ImageSource art,double amount){
        return Picture(delegate(DrawingContext dc){
            dc.DrawImage(art,full);
            Slice(dc,art,bandY,bandH,amount);
            Slice(dc,art,bandY+bandH+4,3,-amount*.7);
            Slice(dc,art,bandY-29,2,-amount*.45);
        });
    }
    ImageSource DressTear(double amount){
        return Picture(delegate(DrawingContext dc){
            dc.DrawImage(dressBase,openingRect);
            Slice(dc,dressBase,bodyY,bandH+4,-amount*.80,true);
            Slice(dc,dressBase,bodyY+bandH+9,3,amount*.42,true);
            Slice(dc,dressBase,waistY,Math.Max(5,bandH-3),amount*.52,true);
        });
    }
    void SetFrame(ImageSource art,double shut=0){
        ClipIrisLight(shut);
        scene.Source=jewel.Source=eyes[0].Source=eyes[1].Source=art;
    }
    void ClearBeat(){
        if(stillFrame!=null){SetFrame(ActiveArt());dress.Source=dressBase;stillFrame=null;}
        irisLight.Visibility=highlight?Visibility.Visible:Visibility.Hidden;
    }
    int Gap(){return chance.Next(6000,7001);}
    void PlanTear(){
        bandY=new[]{130,227,336,412,463,551,630,714}[chance.Next(8)]+chance.Next(-18,19);
        bool accent=Math.Abs(bandOffset)<=3;
        bandH=accent?chance.Next(13,19):chance.Next(6,10);
        bodyY=chance.Next(850,1150);waistY=chance.Next(1190,1450);
        bandOffset=(chance.Next(2)==0?-1:1)*(accent?chance.Next(8,11):chance.Next(2,4));
    }
    void Schedule(int ms){
        cue.Stop();cue.Interval=TimeSpan.FromMilliseconds(Math.Max(1,ms));cue.Start();
    }
    bool CanMove(){return !nativeOff&&!reading&&!manual&&!paused&&!disposed&&SystemParameters.ClientAreaAnimation;}
    void Ambient(){
        bool enabled=!previewClear&&!inOpening&&CanMove()&&!tracking&&Opacity>0&&(blinkOn||tearOn)&&win!=IntPtr.Zero&&probe==IntPtr.Zero;
        if(idleRunning==enabled)return;
        idleRunning=enabled;
        if(!enabled){cue.Stop();ClearBeat();return;}
        long now=elapsed.ElapsedMilliseconds;
        nextBlink=now+chance.Next(3200,5260);nextTear=now+Gap();PlanTear();
        Schedule(100);
    }
    void Beat(){
        cue.Stop();
        if(disposed||!idleRunning)return;
        if(!CanMove()||Opacity<=0){Ambient();return;}
        long now=elapsed.ElapsedMilliseconds;
        if(now>=nextTear+152){nextTear=Math.Max(now+5500,nextTear+Gap());PlanTear();}
        if(now>=nextBlink+256)nextBlink=now+chance.Next(4850,9250);
        if(blinkOn&&tearOn&&Math.Abs(nextBlink-nextTear)<540)nextBlink=nextTear+chance.Next(610,1450);
        if(blinkOn&&now>=nextBlink){
            if(stillFrame==null)stillFrame=ActiveArt();
            irisLight.Visibility=Visibility.Hidden;
            double shut=Shut(now-nextBlink,87,42,127);
            SetFrame(ClosedFrame(stillFrame,shut,Separation>0),shut);
            Schedule(15);return;
        }
        if(tearOn&&now>=nextTear){
            if(stillFrame==null)stillFrame=ActiveArt();
            long t=now-nextTear;
            double amount=(t<53?1:t<100?-.56:.27)*bandOffset;
            amount*=Math.Min(1,5*1586.0/Math.Max(1,picture.ActualWidth));
            SetFrame(BrokenFrame(stillFrame,amount));
            if(dressBase!=null)dress.Source=DressTear(amount);
            Schedule((int)((t<53?53:t<100?100:152)-t));return;
        }
        ClearBeat();
        long next=blinkOn&&tearOn?Math.Min(nextBlink,nextTear):blinkOn?nextBlink:nextTear;
        Schedule((int)Math.Max(1,next-now));
    }
    ImageSource cinemaArt,portraitArt;
    internal const int PullStart=Wake+1110, PullEnd=PullStart+2550, FadeChat=Settle;
    static double ChatCover(double ms){return 1-Ease((ms-FadeChat)/(IntroLength-FadeChat));}
    internal const int BlinkStart=Wake+420, BlinkClose=142, BlinkHold=122, BlinkLift=191;
    static double LidPosition(double ms){
        return ms<BlinkStart ? 1-Ease((ms-BlackEnd)/244) : Shut(ms-BlinkStart,BlinkClose,BlinkHold,BlinkLift);
    }
    // Keep the reveal tied to camera progress as the pullback slows.
    static double RevealTime(double ms){return (ms-PullStart)*1950/(PullEnd-PullStart);}
    static double EyePower(double ms){return Ease((ms-BlackEnd)/190)*(1-Ease((RevealTime(ms)-300)/900));}
    static double FaceLight(double ms){return .83*Ease((RevealTime(ms)-20)/1110);}
    static double DressLight(double ms){return .81*Ease((RevealTime(ms)-560)/1170);}
    static readonly SolidColorBrush Night=Ink("#070519");
    internal const int Hit=PullEnd+100, Settle=Hit+1650;
    // Every cut holds three distinct exposures. No tweening: a dropped
    // frame jumps straight to the current exposure on the camera clock.
    struct Band {
        internal readonly int top,bottom,inset,first,second,third;
        internal Band(int y,int end,int edge,int a,int b,int c){
            top=y;bottom=end;inset=edge;first=a;second=b;third=c;
        }
        internal int Offset(int pose){return pose==0?first:pose==1?second:third;}
    }
    sealed class Cut {
        internal readonly int start,turn,release,end;
        internal readonly Band[] bands;
        internal Cut(int start,int a,int b,int duration,params Band[] bands){
            this.start=start;turn=start+a;release=start+b;end=start+duration;
            this.bands=bands;
        }
        internal int Pose(double ms){return ms<turn?0:ms<release?1:2;}
    }
    static readonly Cut[] cuts={
        // The first close-up leaves the moving eyelash artwork undisturbed.
        new Cut(PullStart+960,34,78,112,
            new Band(173,262, 118,  54,-116,  28),
            new Band(303,355, 370, -84,  41,   0),
            new Band(468,519,  83,  99, -65, -21),
            new Band(592,703, 268, -32,  75,   0)),
        new Cut(PullStart+1920,47,96,138,
            new Band( 66,251,  90, 335,-125,  81),
            new Band(283,363, 384,-164, 457,-210),
            new Band(447,553, 175,  86,-201,   0),
            new Band(613,822, 466,-304, 168, 132),
            new Band(886,1052,148, 163,-235, -48)),
        // Pickup on the clean image, then a hard switch to the chat palette.
        new Cut(Hit,45,100,136,
            new Band(130,229, 180,  48, -35,  0),
            new Band(465,485,  82, -31,  46,-14),
            new Band(630,745, 264,  56, -44, 23),
            new Band(912,1016, 60, -37,  29,  0),
            new Band(1164,1250,218, 26, -18, -9)),
        new Cut(Hit+660,54,126,180,
            new Band( 66,245, 107,  983,-720,  474),
            new Band(268,365, 532, -604, 801,    0),
            new Band(465,485, 286, -738, 916, -244),
            new Band(558,774,  51, 1110,-818,  318),
            new Band(823,979, 456, -621, 784,    0),
            new Band(1032,1195,160, 448,-596, -193),
            new Band(1270,1392,335,-307, 235,   98)),
        // In the centre exposure almost the entire silhouette breaks up,
        // each contiguous slab moving independently of the camera and UI.
        new Cut(Settle-200,55,138,200,
            new Band( 28,232,  49, -613, 1174,-338),
            new Band(232,368, 416,  826, -681,   0),
            new Band(368,469, 211,    0,  158,   0),
            new Band(469,645, 327, -715, -399, 585),
            new Band(645,896,  17,  953, 1320,-477),
            new Band(896,1094,570, -532, -718,   0),
            new Band(1094,1289,122, 343,  562, 296),
            new Band(1289,1494,287,-164, -338,-107))
    };
    readonly int[] beatGain={100,100,100};
    void PlanArrival(){
        beatGain[0]=chance.Next(72,101);
        beatGain[1]=chance.Next(88,96);
        beatGain[2]=chance.Next(96,101);
    }
    internal static int CutAt(double ms){
        for(int i=0;i<cuts.Length;i++)if(ms>=cuts[i].start&&ms<cuts[i].end)return i;
        return -1;
    }
    sealed class SignalBreak {
        const int W=PortraitSide;
        internal readonly BitmapSource original;
        readonly byte[] raw,scan;
        BitmapSource held;
        int lastCut=-1,lastPose=-1,lastGain=-1;
        readonly int palette,fringePower;
        readonly Color rim,echo;
        internal SignalBreak(BitmapSource art,int theme,int split){
            palette=theme;fringePower=split;rim=looks[theme].accent.Color;echo=looks[theme].fringe.Color;
            original=art;raw=Pixels(art);scan=new byte[raw.Length];
        }
        static int Wrap(int x){return x<0?x+W:x>=W?x-W:x;}
        void Row(int y,int edge,int dx,int dy){
            int row=(y+dy)*W*4,dest=(y*W+edge)*4;
            int src=Wrap(edge+dx),width=W-edge,first=Math.Min(width,W-src);
            Buffer.BlockCopy(raw,row+src*4,scan,dest,first*4);
            if(first<width)Buffer.BlockCopy(raw,row,scan,dest+first*4,(width-first)*4);
            int fringe=dx*fringePower/4800;
            if(fringe==0)return;
            int red=Wrap(edge+dx-fringe),blue=Wrap(edge+dx+fringe);
            for(int x=edge;x<W;x++,dest+=4,red++,blue++){
                if(red>=W)red=0;
                if(blue>=W)blue=0;
                if(palette!=0){
                    // The cached frame is already graded. Add a pair of themed
                    // echoes at contrast edges without pulling apart its RGB channels.
                    int a=row+4*red,b=row+4*blue;
                    if(palette==4){
                        scan[dest+3]=Math.Max(scan[dest+3],(byte)(raw[b+3]/2));
                    }else{
                        int delta=raw[a+1]-raw[b+1];
                        var color=delta<0?echo:rim;
                        int weight=Math.Abs(delta)*3/4,keep=256-weight;
                        scan[dest]=(byte)((scan[dest]*keep+color.B*weight+128)>>8);
                        scan[dest+1]=(byte)((scan[dest+1]*keep+color.G*weight+128)>>8);
                        scan[dest+2]=(byte)((scan[dest+2]*keep+color.R*weight+128)>>8);
                    }
                    continue;
                }
                scan[dest]=raw[row+4*blue];
                scan[dest+2]=raw[row+4*red+2];
            }
        }
        internal BitmapSource Frame(int index,double ms,int gain){
            var cut=cuts[index];
            int pose=cut.Pose(ms);
            if(lastCut==index&&lastPose==pose&&lastGain==gain)return held;
            Buffer.BlockCopy(raw,0,scan,0,raw.Length);
            for(int i=0;i<cut.bands.Length;i++){
                var band=cut.bands[i];
                int dx=(int)Math.Round(band.Offset(pose)*gain/10000.0);
                if(dx==0)continue;
                int dy=Clamp(((i+index)%2==0?1:-1)*dx/44,-band.top,W-band.bottom);
                int edge=band.inset;
                // Only the strong cuts wrap around. Keep long continuous
                // bands with a single asymmetric step along the leading edge.
                if(index<3&&dx<0)edge=Math.Max(edge,-dx+Math.Abs(dx/48));
                int step=band.top+(band.bottom-band.top)*(2+(i+pose)%5)/9;
                int notch=75+(i*57+pose*111)%225;
                for(int y=band.top;y<band.bottom;y++){
                    int from=edge+(((i+pose)%2==0)==(y<step)?notch:0);
                    Row(y,from,dx,dy);
                }
            }
            held=BitmapSource.Create(W,W,96,96,PixelFormats.Bgra32,null,scan,W*4);
            held.Freeze();lastCut=index;lastPose=pose;lastGain=gain;
            return held;
        }
    }
    SignalBreak brokenSignal;
    bool AnimateArrival(){return tearOn&&!reading&&!manual;}
    void DrawArrival(DrawingContext dc,double ms){
        var clean=FullPortrait((BitmapSource)(portraitArt??CleanArt()),false);
        if(!AnimateArrival()){
            if(ms<Settle)dc.DrawImage(clean,openingRect);
            if(ms>Hit){
                dc.PushOpacity(Ease((ms-Hit)/(Settle-Hit)));
                dc.DrawImage(FullPortrait((BitmapSource)(cinemaArt??ActiveArt()),true),openingRect);
                dc.Pop();
            }
            return;
        }
        var art=ms<cuts[3].turn?clean:FullPortrait((BitmapSource)(cinemaArt??ActiveArt()),true);
        int index=CutAt(ms);
        if(index<0){dc.DrawImage(art,openingRect);return;}
        if(brokenSignal==null||brokenSignal.original!=art)brokenSignal=new SignalBreak(art,theme,Separation);
        int gain=100*(index<2?100:beatGain[index-2]);
        dc.DrawImage(brokenSignal.Frame(index,ms,gain),openingRect);
    }
    // Absolute, artwork-space masks keep a smooth reveal independent of window ratio.
    static LinearGradientBrush ScreenMask(Point a,Point b){
        return new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=a,EndPoint=b};
    }
    // Composite the two fixed gradients in artwork space once. The only
    // part of the lighting that changes during the move is the reveal.
    static BitmapSource LitPortrait(BitmapSource art){
        const int w=PortraitSide;
        var data=Pixels(art);


        var bg=Night.Color;
        for(int y=0;y<w;y++){
            double v=y+.5;
            double level=v<144?201.0*v/144:v<486?201+11*(v-144)/342:
                v<675?212-5*(v-486)/189:v<1330?207-11*(v-675)/655:196*(w-v)/(w-1330);
            int light=(int)Math.Round(level*256/255);
            for(int x=0,i=y*w*4;x<w;x++,i+=4){
                int a=(light*256*data[i+3]+32640)/65280;
                data[i]=(byte)(bg.B+(((data[i]-bg.B)*a+128)>>8));
                data[i+1]=(byte)(bg.G+(((data[i+1]-bg.G)*a+128)>>8));
                data[i+2]=(byte)(bg.R+(((data[i+2]-bg.R)*a+128)>>8));
                data[i+3]=255;
            }
        }
        var result=BitmapSource.Create(w,w,96,96,PixelFormats.Pbgra32,null,data,w*4);
        result.Freeze();return result;
    }
    static Color Shade(double level){
        var color=Night.Color;
        color.A=(byte)Math.Round(255*(1-Math.Max(0,Math.Min(1,level))));
        return color;
    }
    // Frozen bitmaps are safe to hand from the worker to the WPF dispatcher.
    // Drop the whole cache when the zoom ends, or if the host goes away.
    sealed class MoveCache {
        internal readonly BitmapSource source;
        internal readonly int palette,separation;
        internal volatile bool cancelled,ready;
        readonly BitmapSource[] images=new BitmapSource[7];
        internal MoveCache(BitmapSource clean,int theme,int mix){source=clean;palette=theme;separation=mix;}
        internal void Prepare(){
            try{
                images[0]=LitPortrait(source);
                if(separation<0||cancelled)return;
                var signal=new SignalBreak(source,palette,separation);
                for(int i=0;i<2;i++){
                    var cut=cuts[i];
                    foreach(int ms in new[]{cut.start,cut.turn,cut.release}){
                        if(cancelled)return;
                        images[1+3*i+cut.Pose(ms)]=LitPortrait(signal.Frame(i,ms,10000));
                    }
                }
            }catch(Exception){cancelled=true;} // Original vector drawing remains available.
        }
        internal BitmapSource Image(double ms){
            int cut=separation<0?-1:CutAt(ms);
            if(cut>=2)return null;
            return images[cut<0?0:1+cut*3+cuts[cut].Pose(ms)];
        }
    }
    MoveCache moveCache;
    void PrepareMove(BitmapSource clean){
        var cache=new MoveCache(clean,theme,AnimateArrival()?Separation:-1);
        moveCache=cache;
        System.Threading.ThreadPool.QueueUserWorkItem(delegate{
            cache.Prepare();
            cache.ready=!cache.cancelled;
        });
    }
    void ReleaseMove(){
        if(moveCache!=null)moveCache.cancelled=true;
        moveCache=null;
    }
    bool PaintMove(DrawingContext dc,double ms,double head,double dress){
        var cache=moveCache;
        if(cache==null||!cache.ready||cache.palette!=theme||cache.separation!=(AnimateArrival()?Separation:-1))return false;
        var image=cache.Image(ms);
        if(image==null)return false;
        dc.DrawImage(image,openingRect);
        if(head<.83||dress<.81){
            var fade=ScreenMask(Pt(0,486),Pt(0,675));
            fade.GradientStops.Add(new GradientStop(Shade(head/.83),0));
            fade.GradientStops.Add(new GradientStop(Shade(dress/.81),1));
            dc.DrawRectangle(fade,null,openingRect);
        }
        return true;
    }

    // Keep the complete illustration in the opening. Chat's left fade
    // takes over with the existing crossfade at the end of the shot.
    static readonly LinearGradientBrush introEdge=OpeningEdge();
    static LinearGradientBrush OpeningEdge(){
        var edge=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
        edge.GradientStops.Add(Alpha(0,0));
        edge.GradientStops.Add(Alpha(.38,1));
        edge.Freeze();return edge;
    }
    static readonly GuidelineSet tipJoin=WingJoin();
    static GuidelineSet WingJoin(){
        var guide=new GuidelineSet();
        guide.GuidelinesX.Add(0);guide.Freeze();return guide;
    }
    void PaintNight(DrawingContext dc,double ms){
        double head=FaceLight(ms),dress=DressLight(ms);
        if(head>0){
            bool cached=ms<PullEnd&&PaintMove(dc,ms,head,dress);
            if(!cached){
                dc.PushGuidelineSet(tipJoin);
                var profile=ScreenMask(Pt(0,0),Pt(0,PortraitSide));
                profile.GradientStops.Add(Alpha(0,0));
                profile.GradientStops.Add(Alpha(144.0/PortraitSide,head*.95));
                profile.GradientStops.Add(Alpha(486.0/PortraitSide,head));
                profile.GradientStops.Add(Alpha(675.0/PortraitSide,dress));
                profile.GradientStops.Add(Alpha(1330.0/PortraitSide,dress*.95));
                profile.GradientStops.Add(Alpha(1,0));
                dc.PushOpacityMask(profile);
                DrawArrival(dc,ms);
            }
            if(!manual){
                var tip=WingTip(ms<cuts[3].turn?0:Separation);
                if(cached)dc.PushOpacity(dress);
                dc.PushOpacityMask(introEdge);
                dc.DrawImage(tip,new Rect(-tipWidth,0,tipWidth,tip.Height));
                dc.Pop();
                if(cached)dc.Pop();
            }
            if(!cached){dc.Pop();dc.Pop();}
        }
        DrawOpeningEyes(dc,ms,tearOn);
    }
    // Resolve the same integer device-pixel rectangle as the live overlay.
    // Convert to WPF units only after clipping and rounding have been applied.
    internal static Matrix Camera(double ms,int width,int height,double dpi,int size,int placement){
        var b=Bounds(width,height,size,placement);
        double w=width/dpi,h=height/dpi;
        double sx=b[2]/(.52*1586.0*dpi),sy=b[3]/(992.0*dpi);
        double tx=(b[0]+b[2])/dpi-1586*sx,ty=b[1]/dpi;
        if(ms>=PullEnd)return new Matrix(sx,0,0,sy,tx,ty);
        double z=Ease((ms-PullStart)/(PullEnd-PullStart));
        double start=Math.Min(w/435.0,h/186.0);
        double scaleX=sx*Math.Pow(start/sx,1-z),scaleY=sy*Math.Pow(start/sy,1-z);
        double cx=w*.5+(tx+1233*sx-w*.5)*z,cy=h*.5+(ty+416*sy-h*.5)*z;
        return new Matrix(scaleX,0,0,scaleY,cx-1233*scaleX,cy-416*scaleY);
    }
    ImageSource IntroFrame(double ms,double w,double h){
        return RenderShot(ms,(int)w,(int)h,1);
    }
    ImageSource RenderShot(double ms,int width,int height,double dpi){
        var camera=Camera(ms,width,height,dpi,size,placement);
        return Picture(delegate(DrawingContext dc){
            Rect screen=new Rect(0,0,width/dpi,height/dpi);
            if(ms<BlackEnd+230){
                dc.DrawRectangle(Brushes.Black,null,screen);
                if(ms<=BlackEnd){DrawSplash(dc,screen,ms,film.IsRunning?film.Elapsed.TotalMilliseconds:ms);return;}
                dc.PushOpacity(Ease((ms-BlackEnd)/230));
                dc.DrawRectangle(Night,null,screen);dc.Pop();
            }else dc.DrawRectangle(Night,null,screen);
            dc.PushClip(new RectangleGeometry(screen));
            dc.PushTransform(new MatrixTransform(camera));
            PaintNight(dc,ms);
            dc.Pop();dc.Pop();
            if(scanShade!=null)dc.DrawRectangle(scanShade,null,screen);
        });
    }
    void SetStage(){
        var stage=new Grid{ClipToBounds=true};
        scanHost.Children.Add(plane);stage.Children.Add(scanHost);Content=stage;
        RenderOptions.SetBitmapScalingMode(curtain,BitmapScalingMode.HighQuality);
        cue.Tick+=delegate{Beat();};
        // Keep the no-activate overlay hit-testable only during playback.
        // Swallow clicks here so they neither seek the film nor reach the chat.
        curtain.PreviewMouseDown+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){
            if(inOpening)e.Handled=true;
        };
        curtain.PreviewMouseUp+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){
            if(inOpening)e.Handled=true;
        };
    }
    // Keep the live portrait in its normal window for the entire shot.
    // Only the temporary curtain spans the client. Fading it to zero reveals
    // an already rendered background without resizing a layered HWND.
    Window cover;
    IntPtr coverHandle;
    int filmX,filmY,filmWidth,filmHeight;
    double filmDpi;
    ImageSource fadeStill;
    bool lightsPrimed;
    bool OpenCover(IntPtr host){
        RectI rect;var origin=new PointI();
        if(!GetClientRect(host,out rect)||!ClientToScreen(host,ref origin))return false;
        double dpi=Math.Max(1,GetDpiForWindow(host)/96.0);
        try{
            cover=new Window{
                Owner=this,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                AllowsTransparency=true,Background=Brushes.Transparent,
                ShowInTaskbar=false,ShowActivated=false,Focusable=false,
                WindowStartupLocation=WindowStartupLocation.Manual,
                Left=origin.x/dpi,Top=origin.y/dpi,Width=rect.r/dpi,Height=rect.b/dpi,
                Content=curtain
            };
            coverHandle=new System.Windows.Interop.WindowInteropHelper(cover).EnsureHandle();
            SetWindowLong(coverHandle,-20,GetWindowLong(coverHandle,-20)|0x80|0x08000000);
            System.Windows.Interop.HwndSource.FromHwnd(coverHandle).AddHook(ProjectorMessage);
            cover.Show();
            if(PositionCover(origin,rect,dpi))return true;
        }catch(Exception){ /* Keep the normal background usable on failure. */ }
        CloseCover();return false;
    }
    bool PositionCover(PointI p,RectI rect,double dpi){
        if(coverHandle==IntPtr.Zero)return false;
        if(filmX==p.x&&filmY==p.y&&filmWidth==rect.r&&filmHeight==rect.b&&filmDpi==dpi)return true;
        if(!SetWindowPos(coverHandle,IntPtr.Zero,p.x,p.y,rect.r,rect.b,0x14))return false;
        if(projectorHandle!=IntPtr.Zero&&!SetWindowPos(projectorHandle,IntPtr.Zero,p.x,p.y,rect.r,rect.b,0x14))
            CloseProjector();
        filmX=p.x;filmY=p.y;filmWidth=rect.r;filmHeight=rect.b;filmDpi=dpi;
        fadeStill=null;
        return true;
    }
    void CloseCover(){
        Window old=cover;cover=null;coverHandle=IntPtr.Zero;
        filmWidth=filmHeight=0;fadeStill=null;
        if(old==null)return;
        old.Content=null;
        old.Close();
    }

    void StartOpening(IntPtr current){
        openingPending=false;
        // A missing optional asset must never cover or disable the conversation.
        automaticShot=!replaying;
        if(automaticShot){launchGate.Started();OpeningStatus("starting");}
        try{portraitArt=CleanArt();cinemaArt=ActiveArt();}
        catch(Exception){if(automaticShot)OpeningStatus("art unavailable");replaying=false;portraitArt=null;cinemaArt=null;return;}
        if(!OpenCover(current)){
            if(automaticShot)OpeningStatus("cover unavailable");
            portraitArt=cinemaArt=null;replaying=false;return;
        }
        triedProjector=false;PlanArrival();inOpening=true;openingHost=current;
        Ambient();ToggleLights(false);
        curtain.Visibility=Visibility.Visible;curtain.Opacity=1;
        splash=new SplashClock();splash.Begin(current,replaying);replaying=false;
        film.Reset();
        // Prepare the square image during the black lead-in, before the zoom.
        Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
            if(!inOpening)return;
            try{
                PrepareMove(FullPortrait((BitmapSource)portraitArt,false));
                FullPortrait((BitmapSource)cinemaArt,true);
                WingTip(0);WingTip(Separation);
            }
            catch(Exception){if(automaticShot)OpeningStatus("preparation failed");FinishOpening();Update();}
        }));
        CompositionTarget.Rendering+=NextShot;
    }
    void NextShot(object sender,EventArgs e){
        if(!inOpening)return;
        if(!film.IsRunning)film.Start();
        if(GetForegroundWindow()!=openingHost||!CanMove()||tracking){
            InterruptOpening("focus or move");Update();return;
        }
        double ms=splash.FrameTime(film.Elapsed.TotalMilliseconds);
        if(ms>=IntroLength){
            if(automaticShot)OpeningStatus("completed");
            FinishOpening();Update();return;
        }
        PresentShot(ms);
    }
    // Transparency is required only for the background and the final fade.
    // During camera travel render to a non-activating, opaque owned surface.
    Window projector;
    Image screenImage;
    IntPtr projectorHandle;
    bool triedProjector;
    // Eat the activation click without changing the foreground host.
    static IntPtr ProjectorMessage(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled){
        if(message==0x21){handled=true;return new IntPtr(4);} // WM_MOUSEACTIVATE, MA_NOACTIVATEANDEAT
        return IntPtr.Zero;
    }
    void OpenProjector(){
        triedProjector=true;
        try{
            screenImage=new Image{Stretch=Stretch.Fill,ClipToBounds=true};
            RenderOptions.SetBitmapScalingMode(screenImage,BitmapScalingMode.Linear);
            projector=new Window{
                Owner=cover??this,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                ShowInTaskbar=false,ShowActivated=false,Focusable=false,
                Background=Brushes.Black,Content=screenImage,WindowStartupLocation=WindowStartupLocation.Manual,
                Left=(cover??this).Left,Top=(cover??this).Top,Width=(cover??this).Width,Height=(cover??this).Height
            };
            projectorHandle=new System.Windows.Interop.WindowInteropHelper(projector).EnsureHandle();
            SetWindowLong(projectorHandle,-20,GetWindowLong(projectorHandle,-20)|0x80|0x08000000);
            System.Windows.Interop.HwndSource.FromHwnd(projectorHandle).AddHook(ProjectorMessage);
            projector.Show();
            if(cover!=null&&!SetWindowPos(projectorHandle,IntPtr.Zero,filmX,filmY,filmWidth,filmHeight,0x14))
                CloseProjector();
        }catch(Exception){CloseProjector();}
    }
    void CloseProjector(){
        var old=projector;projector=null;screenImage=null;projectorHandle=IntPtr.Zero;
        if(old!=null)old.Close();
    }
    void PresentShot(double ms){
        if(filmWidth<1||filmHeight<1)return;
        // Start the live highlights behind the opaque shot, between cuts.
        // Blink and tear timers stay paused until the chat is visible.
        if(!lightsPrimed&&ms>=Hit+380){lightsPrimed=true;SyncLights();}
        if(!triedProjector&&ms<PullEnd)OpenProjector();
        // After the last cut only opacity changes. Reuse the frozen drawing
        // until the curtain is removed, or the host size/DPI changes.
        if(ms>=FadeChat&&fadeStill!=null){
            curtain.Opacity=ChatCover(ms);return;
        }
        var shot=RenderShot(ms,filmWidth,filmHeight,filmDpi);
        if(ms>=FadeChat)fadeStill=shot;
        if(projector!=null){
            if(ms<PullEnd+48)screenImage.Source=shot;
            else CloseProjector();
        }
        // The portrait is still for 100 ms. Paint the same pose underneath
        // before removing the opaque window, so there is no blank frame.
        if(projector==null||ms>=PullEnd){
            curtain.Source=shot;curtain.Opacity=ChatCover(ms);
            if(ms>=PullEnd)ReleaseMove();
        }
    }

    void FinishOpening(){
        if(!inOpening)return;
        CompositionTarget.Rendering-=NextShot;film.Stop();inOpening=false;lightsPrimed=false;
        ReleaseMove();CloseProjector();if(splash!=null){splash.closed=true;splash=null;}
        curtain.Visibility=Visibility.Collapsed;curtain.Source=null;brokenSignal=null;ReleasePortrait();cinemaArt=null;portraitArt=null;
        CloseCover();
        openingHost=IntPtr.Zero;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr h);
    void Replay(bool fromPanel=false){
        if(!CanMove()||inOpening)return;
        var card=panel;
        if(fromPanel&&card!=null){
            // The dock's Closed handler clears dockHost. Hand off activation
            // while the requesting panel still owns the foreground.
            IntPtr host=docked?dockHost:lifetime.Current;
            if(host!=IntPtr.Zero&&GetForegroundWindow()==new System.Windows.Interop.WindowInteropHelper(card).Handle
               &&Displayed(host)&&Client(host))
                SetForegroundWindow(host);
        }
        if(card!=null)card.Close();
        replaying=true;openingPending=true;
        // Let WPF complete the click and window teardown. A foreground
        // change can precede the Closed event and the request itself.
        if(fromPanel)Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(Update));
        else Update();
    }
}
