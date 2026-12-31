using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Reflection;

[assembly:AssemblyTitle("夜瞳")]
[assembly:AssemblyVersion("3.3.43.0")]
[assembly:AssemblyFileVersion("3.3.43.0")]

partial class Signal {
    // One immutable palette feeds both clocks, the vector eyes and the panel.
    sealed class Palette {
        internal readonly SolidColorBrush accent,fringe,shade,silver,glint,reflection;
        internal readonly LinearGradientBrush iris;
        internal readonly SolidColorBrush control,selection,border,header;
        static SolidColorBrush Blend(Color a,Color b,int percent){
            var result=new SolidColorBrush(Color.FromRgb(
                (byte)((a.R*(100-percent)+b.R*percent)/100),
                (byte)((a.G*(100-percent)+b.G*percent)/100),
                (byte)((a.B*(100-percent)+b.B*percent)/100)));
            result.Freeze();return result;
        }
        internal Palette(string dark,string bright,string rim,string other,string shadow,string metal,string light,string bottom,string ui){
            iris=Wash(dark,bright);accent=Ink(rim);fringe=Ink(other);
            shade=Ink(shadow);silver=Ink(metal);glint=Ink(light);reflection=Ink(bottom);
            control=Ink(ui);
            var baseColor=Color.FromRgb(18,19,41);
            selection=Blend(baseColor,control.Color,23);
            border=Blend(baseColor,control.Color,55);
            header=Blend(baseColor,control.Color,11);
        }
    }
    static readonly Palette[] looks={
        new Palette("#65061F","#E0344D","#EC163D","#10C3DF","#8277B2","#CDC4EA","#76EE4157","#5090012B","#FF94AD"),
        new Palette("#390C73","#B668FC","#C278FF","#737CFF","#8153B6","#D9BEFC","#809E5CFF","#505110A2","#D2A5FF"),
        new Palette("#073661","#57DEFF","#6CE5FF","#5172FF","#487DA6","#B5E6FF","#8057DFFF","#500D77BD","#86DFFF"),
        // Snow uses its painted eyes directly. The palette supplies the secondary effects.
        new Palette("#9935B6","#B64ED3","#F3E6FF","#BE94EA","#B091C1","#F2E5FF","#48B952D6","#288D30AB","#F3E8FF"),
        new Palette("#303748","#C5D0E1","#BEC8DB","#7B869F","#626C80","#C4CAD6","#75E2E7F5","#50535D73","#C4CFE5")
    };
    Palette Look{get{return looks[theme];}}
    int Separation{get{return shift&&!reading?split:0;}}

    // Screen-space bands stay crisp even on the small panel thumbnail.
    // A single mask spans the head, dress and light layers without touching chat.
    readonly Grid scanHost=new Grid();
    LinearGradientBrush scanMask,scanShade;
    int scanAmount=-1;
    double scanDpi;
    void UpdateScan(double dpi){
        int amount=reading?0:lines;
        if(scanAmount==amount&&scanDpi==dpi)return;
        scanAmount=amount;scanDpi=dpi;
        scanMask=scanShade=null;
        if(amount>0){
            double period=Math.Max(4,Math.Round(4*dpi))/dpi;
            scanMask=BandBrush(period,amount,true);
            scanShade=BandBrush(period,amount,false);
        }
        scanHost.OpacityMask=scanMask;
        if(panel!=null)Find<Image>("Portrait").OpacityMask=scanMask;
    }
    static LinearGradientBrush BandBrush(double period,int amount,bool mask){
        var b=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(0,0),
            EndPoint=new Point(0,period),SpreadMethod=GradientSpreadMethod.Repeat};
        double level=amount/100.0;
        // The opening is opaque, so its matching dark bands use less contrast.
        var clear=mask?Colors.White:Colors.Transparent;
        var ink=mask?Color.FromArgb((byte)Math.Round(255*(1-.93*level)),255,255,255):
                     Color.FromArgb((byte)Math.Round(255*.48*level),7,5,25);
        b.GradientStops.Add(new GradientStop(ink,0));
        b.GradientStops.Add(new GradientStop(ink,.18+.14*level));
        b.GradientStops.Add(new GradientStop(clear,.25+.14*level));
        b.GradientStops.Add(new GradientStop(clear,.96));
        b.GradientStops.Add(new GradientStop(ink,1));
        b.Freeze();return b;
    }
    const int MaxFade=75;
    int theme,split=100,lines=0,fadeWidth=MaxFade,focus=50;
    int anchorX=-1,anchorY=-1;
    bool manual,reading;
    bool dynamicLight=true;
    int readLevel=10;
    BitmapSource imported;
    string importError;
    readonly string[] themes={"绯红","幽紫","霜月","初雪","静默"};
    static readonly string customFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"wallpaper.png");
    string renderKey="";
    BitmapSource rendered;
    static int Clamp(int n,int lo,int hi){return Math.Min(hi,Math.Max(n,lo));}
    static int Setting(string[] parts,int i,int fallback,int lo,int hi){
        int value;
        return parts.Length>i&&int.TryParse(parts[i],out value)&&value>=lo&&value<=hi?value:fallback;
    }
    void RestoreExtra(string[] a){
        theme=Setting(a,7,0,0,4);split=Setting(a,8,100,0,100);lines=Setting(a,9,0,0,100);
        fadeWidth=Setting(a,10,MaxFade,0,MaxFade);focus=Setting(a,11,50,0,100);
        manual=Setting(a,12,0,0,1)==1;reading=Setting(a,13,0,0,1)==1;
        anchorX=Setting(a,14,-1,-1,10000);anchorY=Setting(a,15,-1,-1,10000);
        // Ignore legacy visibility setting at index 16.
        dynamicLight=Setting(a,17,1,0,1)==1;readLevel=Setting(a,18,10,0,20);
        blinkOn=Setting(a,19,1,0,1)==1;tearOn=Setting(a,20,1,0,1)==1;openingOn=Setting(a,21,1,0,1)==1;avoidPreview=Setting(a,22,1,0,1)==1;
        if(manual)try{imported=ReadLocal(customFile);}catch{manual=false;importError="自选图读取失败，已使用内置背景。";}
    }
    void DefaultExtra(){
        theme=lines=0;split=100;fadeWidth=MaxFade;focus=50;anchorX=anchorY=-1;manual=reading=false;dynamicLight=true;readLevel=10;blinkOn=tearOn=openingOn=avoidPreview=true;
    }
    static BitmapSource ReadLocal(string path){
        using(var file=File.OpenRead(path)){
            if(file.Length>32*1024*1024)throw new InvalidDataException("图片不能超过 32 MB。");
            var decoder=BitmapDecoder.Create(file,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            if(!(decoder is PngBitmapDecoder||decoder is JpegBitmapDecoder||decoder is BmpBitmapDecoder))
                throw new InvalidDataException("请选择 PNG、JPEG 或 BMP。");
            int w=decoder.Frames[0].PixelWidth,h=decoder.Frames[0].PixelHeight;
            if(w<1||h<1||(long)w*h>50000000||Math.Max(w,h)>16000)
                throw new InvalidDataException("图片尺寸超出限制，请使用 5000 万像素以内的图片。");
            file.Position=0;
            var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
            image.StreamSource=file;
            if(Math.Max(w,h)>2400){if(w>h)image.DecodePixelWidth=2400;else image.DecodePixelHeight=2400;}
            image.EndInit();image.Freeze();return image;
        }
    }
    static void Commit(string temp,string dest){
        if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);
    }
    void ImportPicture(string file){
        var img=ReadLocal(file);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));
        var tmp=customFile+".new";
        using(var stream=File.Create(tmp))png.Save(stream);
        Commit(tmp,customFile);
        imported=img;focus=50;manual=true;renderKey="";importError=null;
    }
    const int CropWidth=825,CropHeight=992;
    bool HasCrop{
        get{
            if(imported==null)return false;
            double k=Math.Max((double)CropWidth/imported.PixelWidth,(double)CropHeight/imported.PixelHeight);
            return k*imported.PixelWidth-CropWidth>=1 || k*imported.PixelHeight-CropHeight>=1;
        }
    }
    BitmapSource FitCustom(){
        const int W=1586,H=CropHeight,V=CropWidth;
        double k=Math.Max((double)V/imported.PixelWidth,(double)H/imported.PixelHeight);
        double w=k*imported.PixelWidth,h=k*imported.PixelHeight;
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.PushClip(new RectangleGeometry(new Rect(W-V,0,V,H)));
            dc.DrawImage(imported,new Rect(W-V+(V-w)*focus/100.0,(H-h)*focus/100.0,w,h));
            dc.Pop();
        }
        var b=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
        b.Render(visual);b.Freeze();return b;
    }
    static byte[] Pixels(BitmapSource b){
        var result=new byte[b.PixelWidth*b.PixelHeight*4];
        if(b.Format!=PixelFormats.Bgra32)b=new FormatConvertedBitmap(b,PixelFormats.Bgra32,null,0);
        b.CopyPixels(result,b.PixelWidth*4,0);return result;
    }
    // Only recompute the palette on edits. Window motion reuses the frozen source.
    BitmapSource cleanTheme;
    int cleanIndex=-1;
    BitmapSource CleanArt(){

        if(cleanIndex!=theme){
            cleanTheme=TintArt(source,0);
            cleanIndex=theme;
        }
        return cleanTheme;
    }
    BitmapSource ActiveArt(){
        return RenderArt(Separation);
    }
    BitmapSource RenderArt(int mix){
        if(!manual&&mix==0)return CleanArt();

        string key=String.Join(".",theme,manual,focus,mix);
        if(key==renderKey&&rendered!=null)return rendered;
        BitmapSource clean=manual?FitCustom():source;
        rendered=TintArt(clean,mix);
        renderKey=key;return rendered;
    }
    // Use the same transfer function after channel separation on both crops.
    static void Tone(int palette,ref int r,ref int g,ref int blue,bool illustration=true){
        int lum=(r*54+g*183+blue*19)>>8;
        int hot=Math.Max(0,r-g);

        switch(palette){
        case 1:
            r=lum+14+hot/3;g=lum*4/5+4;blue=lum+36+hot;break;
        case 2:
            r=lum*4/5+4;g=lum+8+hot/2;blue=lum+28+hot;break;
        case 3:
            r=111+lum*3/5;g=103+lum*2/3;blue=159+lum*2/5;
            if(hot>40&&!illustration){r=105+hot/2;g=49+lum/3;blue=134+hot/2;}
            else if(hot>40){r=93+hot*7/16;g=68+lum/3;blue=145+hot/2;}
            else if(lum<35){r=76;g=71;blue=114;}
            // Give the ink on light backgrounds a soft violet shadow, preserving whites.
            if(illustration&&hot<=40&&lum<184){
                int shade=(184-lum)/7;
                r-=shade;g-=shade;blue-=shade*2/3;
            }
            break;
        }
    }
    // The two built-in head crops have a five-row CRT pattern. Reject its
    // periodic edges while retaining the real contours and displaced strips.
    static readonly Color graphite=Color.FromRgb(183,193,231);
    static int OutlineEdge(byte[] pixels,int i,int stride,bool stripPattern){
        int c=pixels[i+1];
        int dx=(i%stride+8<stride)?Math.Abs(pixels[i+9]-c):0;
        int dy=i+2*stride<pixels.Length?Math.Abs(pixels[i+1+2*stride]-c):0;
        if(stripPattern&&i>=5*stride&&i+5*stride<pixels.Length){
            int before=Math.Abs(pixels[i+1-5*stride]-c);
            int after=Math.Abs(pixels[i+1+5*stride]-c);
            dy=Math.Min(dy,Math.Max(before,after));
        }
        return dx+dy;
    }
    // Build the matte from the embedded navy plate before Snow lifts its
    // shadows. The cropped head and square dress have different blue levels.
    static byte[] SnowMatte(byte[] bgra,int w,int h){
        var alpha=new byte[w*h];
        int blueFloor=h==992?58:64;
        for(int p=0;p<alpha.Length;p++){
            int i=p*4;
            int contrast=Math.Max(Math.Max(bgra[i+2]-18,bgra[i+1]-18),bgra[i]-blueFloor);
            alpha[p]=(byte)Clamp(contrast*12,0,255);
        }
        // Dark ink bounded by the artwork belongs to the character. Bridge
        // narrow valleys on either axis, leaving exterior pixels untouched.
        for(int y=0;y<h;y++)CloseInk(alpha,y*w,1,w);
        for(int x=0;x<w;x++)CloseInk(alpha,x,w,h);
        // The lashes and the shadows under the chin share the plate hue. Protect
        // the interior down to the collar, away from the loose hair.
        if(h==992)for(int y=180;y<=745;y++){
            int half=247-(int)(149*Ease((y-485)/195.0));
            for(int x=1265-half;x<=1265+half;x++)alpha[y*w+x]=255;
        }
        return alpha;
    }
    static void CloseInk(byte[] mask,int start,int stride,int count){
        int prior=-1;
        for(int j=0,p=start;j<count;j++,p+=stride){
            if(mask[p]<230)continue;
            if(prior>=0&&j-prior<=5){
                for(int k=prior+1;k<j;k++)mask[start+k*stride]=255;
            }
            prior=j;
        }
    }

    // Register the iris against the clean portrait. Keep the RGB displacement
    // in the outer lashes, but don't let a second pupil cover the gaze.
    static double IrisWeight(int x,int y,out double dx,out double dy){
        bool left=x<1220;
        dx=x-(left?1155:1321);dy=y-(left?441:396)-dx*(left?.18:-.22);
        double d=dx*dx/784+dy*dy/441;
        return d>=3.4?0:1-Ease((d-1.05)/2.35);
    }
    static void GradeIris(int palette,double dx,double dy,double weight,byte[] clean,int i,ref int r,ref int g,ref int b){

        int red=clean[i+2],green=clean[i+1],blue=clean[i];
        int lum=(red*54+green*183+blue*19)>>8;
        int hot=red-green;
        int rr=red,gg=green,bb=blue;
        Tone(palette,ref rr,ref gg,ref bb);
        int rimR=palette==3?42:palette==1?23:palette==2?6:15;
        int rimG=palette==3?20:palette==2?22:6;
        int rimB=palette==3?78:palette==1?58:palette==2?52:38;
        if(hot>34&&green<125){
            // Retain the original difference between the two irises. Dark
            // upper rim, violet midtones, then a warmer lower reflection.
            double light=Ease((red-94)/149.0);
            double reflection=Ease((green-12)/82.0);
            double edge=Ease((hot-34)/45.0);
            double dr,dg,db;
            switch(palette){
            case 0: // Crimson to warm ruby
                dr=114+132*light+18*reflection;dg=6+19*light+78*reflection;db=38+40*light+39*reflection;
                break;
            case 1: // Amethyst to lilac
                dr=62+89*light+67*reflection;dg=13+53*light+79*reflection;db=128+122*light+20*reflection;
                break;
            case 2: // Deep blue to ice
                dr=12+31*light+113*reflection;dg=61+134*light+61*reflection;db=132+119*light+18*reflection;
                break;
            default: // Snow keeps the approved rose-violet ramp
                dr=104+128*light+31*reflection;dg=27+20*light+72*reflection;db=162+58*light-41*reflection;
                break;
            }
            rr=(int)Math.Round(rimR+(dr-rimR)*edge);
            gg=(int)Math.Round(rimG+(dg-rimG)*edge);
            bb=(int)Math.Round(rimB+(db-rimB)*edge);
        }else if(lum<35){
            rr=rimR;gg=rimG;bb=rimB;
        }else if(dx< -7&&dx> -27&&Math.Abs(dy)<7&&red>188&&green>140&&red>blue-5){
            rr=253;gg=250;bb=255;
        }
        r=(int)Math.Round(r+(rr-r)*weight);
        g=(int)Math.Round(g+(gg-g)*weight);
        b=(int)Math.Round(b+(bb-b)*weight);
    }

    // Project the transparent wing into the original portrait coordinates.
    // Both crops sample this same layer. The camera, eyes and dress never move.
    // Preserve the square coordinates used by the camera and eye animation.
    // Carry the outer tip in a separate strip. Overscan samples the same
    // membrane across the join during the displaced rows.
    const int tipWidth=368;
    readonly Image tipImage=new Image{Stretch=Stretch.Fill,IsHitTestVisible=false};
    readonly BitmapSource[] tipFrames=new BitmapSource[2];
    int tipTheme=-1,tipMix=-1;
    byte[] gownEdge;
    static void ExtendPlate(byte[] data,byte[] edge,int w,int h){
        for(int y=0;y<h;y++){
            int start=4*y*w;
            Buffer.BlockCopy(edge,4*y,data,start,4);
            for(int n=1;n<w;n*=2)
                Buffer.BlockCopy(data,start,data,start+4*n,4*Math.Min(n,w-n));
        }
    }
    BitmapSource WingTip(int mix){
        int slot=mix==0?0:1;
        if(tipTheme!=theme){
            tipFrames[0]=tipFrames[1]=null;tipTheme=theme;
        }
        if(tipFrames[slot]!=null&&(slot==0||mix==tipMix))return tipFrames[slot];
        PrepareWing();
        const int w=tipWidth+128,h=PortraitSide;
        var data=new byte[w*h*4];
        var edge=new byte[h*4];
        source.CopyPixels(new Int32Rect(0,0,1,992),edge,4,0);
        for(int y=754;y<h;y++){
            double a=Ease((y-754)/94.0);
            for(int c=0;c<4;c++){
                int p=y*4+c;
                int gown=gownEdge!=null?gownEdge[p]:(c==3?255:c==0?49:1);
                edge[p]=(byte)Math.Round(edge[p]*(1-a)+gown*a);
            }
        }
        ExtendPlate(data,edge,w,h);
        AddWing(data,h,false,w);
        if(mix>0){
            var echo=new byte[w*992*4];
            shifted.CopyPixels(new Int32Rect(0,0,1,992),edge,4,0);
            ExtendPlate(echo,edge,w,992);
            AddWing(echo,992,true,w);
            for(int i=wingTop*w*4;i<754*w*4;i++)
                data[i]=(byte)((data[i]*(100-mix)+echo[i]*mix)/100);
        }
        if(theme==3){
            var alpha=SnowMatte(data,w,h);
            for(int p=0;p<alpha.Length;p++)data[4*p+3]=alpha[p];
        }
        if(theme==4){
            for(int i=0;i<data.Length;i+=4){
                int e=OutlineEdge(data,i,4*w,i<754*w*4);
                data[i+3]=(byte)Clamp((e-10)*2,0,240);
            }
        }
        if(mix>0)DressSignal(data,mix,theme,w);
        if(theme!=0)for(int i=0;i<data.Length;i+=4){
            int b=data[i],g=data[i+1],r=data[i+2];
            if(theme==4){b=graphite.B;g=graphite.G;r=graphite.R;}
            else Tone(theme,ref r,ref g,ref b);
            data[i]=(byte)Clamp(b,0,255);data[i+1]=(byte)Clamp(g,0,255);data[i+2]=(byte)Clamp(r,0,255);
        }
        var tip=BitmapSource.Create(tipWidth,h,96,96,PixelFormats.Bgra32,null,data,w*4);
        tip.Freeze();tipFrames[slot]=tip;if(slot==1)tipMix=mix;return tip;
    }

    const int wingTop=288,wingWidth=1040+tipWidth,wingHeight=864;
    byte[] wingLayer;
    void PrepareWing(){
        if(wingLayer!=null)return;
        var art=new BitmapImage();
        using(var stream=typeof(Signal).Assembly.GetManifestResourceStream("Wing.png")){
            art.BeginInit();art.CacheOption=BitmapCacheOption.OnLoad;
            art.StreamSource=stream;art.EndInit();art.Freeze();
        }
        var v=new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);
        using(var dc=v.RenderOpen()){
            dc.PushTransform(new MatrixTransform(.878,.115,-.073,.905,95,175-wingTop));
            dc.DrawImage(art,new Rect(0,0,1536,1024));
            dc.Pop();
        }
        var layer=new RenderTargetBitmap(wingWidth,wingHeight,96,96,PixelFormats.Pbgra32);
        layer.Render(v);wingLayer=Pixels(layer);
    }
    // Occlude the wing with the actual strands of the clean or displaced
    // character. Use the original ungraded pixels for the matte, even in ink.
    void AddWing(byte[] pixels,int height,bool echo,int width=PortraitSide){
        PrepareWing();
        var front=width==PortraitSide?SnowMatte(pixels,width,height):null;
        int end=Math.Min(height,wingTop+wingHeight);
        for(int y=wingTop;y<end;y++){
            int slide=echo&&y>=650&&y<712?88:0;
            int shade=echo&&y%5==0?205:256;
            for(int x=0;x<Math.Min(width,wingWidth-tipWidth);x++){
                int p=y*width+x,src=x+slide+(front==null?0:tipWidth);
                int cover=front==null?0:front[p];if(cover==255)continue;
                for(int c=0;c<3;c++){
                    int u=src+(echo?(c==2?-15:15):0);
                    if(u<0||u>=wingWidth)continue;
                    int j=((y-wingTop)*wingWidth+u)*4;
                    int alpha=wingLayer[j+3]*(255-cover)/255;
                    if(alpha<=2)continue;
                    // Match the bone highlights and lilac shadows of the gown.
                    int value=(wingLayer[j+c]*shade+128)>>8;
                    value=Clamp((value*12+5)/10-(c==0?60:80),0,255);
                    int i=4*p+c;
                    pixels[i]=(byte)((value*alpha+pixels[i]*(255-alpha)+127)/255);
                }
            }
        }
    }

    BitmapSource WingedMaster(BitmapSource body){
        var pixels=Pixels(body);
        if(gownEdge==null){
            gownEdge=new byte[4*PortraitSide];
            for(int y=0;y<PortraitSide;y++)Buffer.BlockCopy(pixels,y*PortraitSide*4,gownEdge,y*4,4);
        }
        AddWing(pixels,PortraitSide,false);
        var b=BitmapSource.Create(PortraitSide,PortraitSide,96,96,PixelFormats.Bgra32,null,pixels,4*PortraitSide);
        b.Freeze();return b;
    }

    byte[] snowHead,snowShift;
    BitmapSource TintArt(BitmapSource clean,int mix){
        int w=clean.PixelWidth,h=clean.PixelHeight;
        var a=Pixels(clean);
        var b=manual?a:(mix>0?Pixels(shifted):a);
        if(!manual&&w==PortraitSide&&h==992){
            AddWing(a,h,false);
            if(mix>0)AddWing(b,h,true);
        }
        bool cutout=theme==3&&!manual;
        if(cutout){
            if(snowHead==null)snowHead=SnowMatte(a,w,h);
            if(mix>0&&snowShift==null)snowShift=SnowMatte(b,w,h);
        }
        byte[] dst=new byte[a.Length];
        for(int y=0;y<h;y++){
            int offset=(y/61%5==2?19:y/39%7==3?-14:5);

            for(int x=0;x<w;x++){
                int i=(y*w+x)*4,ir=i,ib=i;
                if(manual&&mix>0){
                    ir=(y*w+Clamp(x+offset,0,w-1))*4;
                    ib=(y*w+Clamp(x-offset,0,w-1))*4;
                }
                int r=(a[i+2]*(100-mix)+b[ir+2]*mix)/100;
                int g=(a[i+1]*(100-mix)+b[ib+1]*mix)/100;
                int blue=(a[i]*(100-mix)+b[ib]*mix)/100;
                int alpha=a[i+3];
                if(cutout){
                    int p=i/4;
                    alpha=mix==0?snowHead[p]:(snowHead[p]*(100-mix)+snowShift[p]*mix+50)/100;
                }
                double dx=0,dy=0;
                double gaze=!manual&&h==992&&y>=345&&y<=490&&x>=1095&&x<=1380
                    ?IrisWeight(x,y,out dx,out dy):0;
                if(theme!=4){
                    Tone(theme,ref r,ref g,ref blue,!manual);
                    if(gaze>0)GradeIris(theme,dx,dy,gaze,a,i,ref r,ref g,ref blue);
                }else{
                    bool head=!manual&&h==992;
                    int edge=OutlineEdge(a,i,w*4,head),original=edge;
                    if(mix>0){
                        int echo=OutlineEdge(b,manual?ib:i,w*4,head);
                        edge=(edge*(100-mix)+echo*mix)/100;
                    }
                    if(gaze>0){
                        // An etched ring and slit, without a solid iris fill.
                        int inner=Math.Abs(a[i+2]-a[i+6])+Math.Abs(a[i+2]-a[i+4*w+2]);
                        int etched=Math.Max(original,inner);
                        edge+=(int)Math.Round((etched-edge)*gaze);
                        edge+=(int)Math.Round(gaze*Math.Max(0,etched-10)*.4);
                    }
                    r=manual?164:graphite.R;g=manual?172:graphite.G;blue=manual?216:graphite.B;alpha=alpha*Math.Min(240,Math.Max(0,edge-10)*2)/255;
                }
                dst[i]=(byte)(Clamp(blue,0,255));
                dst[i+1]=(byte)(Clamp(g,0,255));
                dst[i+2]=(byte)(Clamp(r,0,255));
                dst[i+3]=(byte)alpha;
            }
        }
        var result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,dst,w*4);result.Freeze();return result;
    }
}
