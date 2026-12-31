using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Signal {
    // The whole torso, both sleeves and the hair use one continuous drawing.
    // Only the eyes, hairpin and the existing chat signal need registration.
    const int PortraitSide=1586;
    static readonly Rect openingRect=new Rect(0,0,PortraitSide,PortraitSide);
    BitmapSource master,neutralFrame,shiftFrame,neutralKey,shiftKey;
    byte[] snowGown;
    int masterTheme=-1;
    int cachedSplit=-1;
    // Continue the RGB separation below the original crop, fading toward
    // the hem. Sample the unshifted row, never a previous pass of the effect.
    static void DressSignal(byte[] pixels,int mix,int palette,int w=PortraitSide){
        var row=new byte[w*4];
        for(int y=754;y<pixels.Length/(4*w);y++){
            int start=y*w*4;
            Buffer.BlockCopy(pixels,start,row,0,row.Length);
            double fall=Ease((y-795)/732.0);
            int fringe=palette==4?0:(int)Math.Round(15-9*fall);
            int slide=0;
            if(y>=886&&y<915)slide=82;
            else if(y>=919&&y<922)slide=-33;
            else if(y>=1061&&y<1075)slide=-54;
            else if(y>=1195&&y<1216)slide=62;
            else if(y>=1220&&y<1223)slide=-21;
            else if(y>=1474&&y<1487)slide=-36;
            if(slide!=0&&palette!=4)fringe+=Math.Abs(slide)/5;
            int opacity=(int)Math.Round(256*mix*.01*(1-.33*fall));
            int shade=y%5==0?205:256;
            for(int x=0;x<w;x++){
                int i=start+4*x;
                int src=x+slide;
                if(palette==4){
                    // Only the coverage of the silver contours moves. No RGB fringes.
                    int u=src>=w?2*w-2-src:Math.Abs(src);
                    pixels[i+3]=(byte)((row[4*x+3]*(256-opacity)+row[4*u+3]*opacity+128)>>8);
                    continue;
                }
                if(palette==3){
                    // Move the alpha of each displaced colour with its source.
                    int left=src-fringe,right=src+fringe;
                    left=left>=w?2*w-2-left:Math.Abs(left);
                    right=right>=w?2*w-2-right:Math.Abs(right);
                    int shiftedAlpha=Math.Max(row[4*left+3],row[4*right+3]);
                    pixels[i+3]=(byte)((row[4*x+3]*(256-opacity)+shiftedAlpha*opacity+128)>>8);
                }
                for(int c=0;c<3;c++){
                    int u=src+(c==2?-fringe:fringe);
                    // Carry the picture content through the right edge of
                    // a torn row instead of dragging a single pixel into a bar.
                    if(u>=w)u=2*w-2-u;
                    if(u<0)u=-u;
                    int v=row[4*u+c]*shade;
                    pixels[i+c]=(byte)((pixels[i+c]*(256-opacity)*256+v*opacity+32768)>>16);
                }
            }
        }
    }
    BitmapSource FullPortrait(BitmapSource top,bool shiftedFrame){
        int mix=shiftedFrame&&shift&&!manual&&!reading?split:0;
        // The active dress is already referenced by the live Image. Never
        // decode a master again solely to retrieve this exact same frame.
        if(shiftedFrame&&masterTheme==theme&&shiftKey==top&&cachedSplit==mix&&shiftFrame!=null)return shiftFrame;
        if(master==null||masterTheme!=theme){
            BitmapImage art;
            using(var stream=typeof(Signal).Assembly.GetManifestResourceStream("Opening.png")){
                art=new BitmapImage();
                art.BeginInit();art.CacheOption=BitmapCacheOption.OnLoad;
                art.StreamSource=stream;art.EndInit();art.Freeze();
            }
            var scaled=new TransformedBitmap(art,new ScaleTransform(
                (double)PortraitSide/art.PixelWidth,(double)PortraitSide/art.PixelHeight));
            scaled.Freeze();
            var body=WingedMaster(scaled);
            master=theme==4?TintArt(body,0):body;
            if(masterTheme!=theme){shiftKey=null;shiftFrame=null;}
            masterTheme=theme;neutralKey=null;
        }
        if(!shiftedFrame&&neutralKey==top)return neutralFrame;
        var pixels=Pixels(master);
        if(theme==3){
            if(snowGown==null)snowGown=SnowMatte(pixels,PortraitSide,PortraitSide);
            for(int p=754*PortraitSide;p<snowGown.Length;p++)pixels[4*p+3]=snowGown[p];
        }
        if(mix>0)DressSignal(pixels,mix,theme);
        if(theme>0&&theme<4){
            // The head is already graded. Grade the shifted rows before blending the seam.
            for(int i=754*PortraitSide*4;i<pixels.Length;i+=4){
                int b=pixels[i],g=pixels[i+1],r=pixels[i+2];
                Tone(theme,ref r,ref g,ref b);
                pixels[i]=(byte)Clamp(b,0,255);pixels[i+1]=(byte)Clamp(g,0,255);
                pixels[i+2]=(byte)Clamp(r,0,255);
            }
        }
        var head=Pixels(top);
        const int stride=PortraitSide*4;
        Buffer.BlockCopy(head,0,pixels,0,stride*754);
        for(int y=754;y<848;y++){
            int weight=(int)Math.Round(256*Ease((y-754)/94.0));
            int stop=(y+1)*stride;
            for(int i=y*stride;i<stop;i++)
                pixels[i]=(byte)((head[i]*(256-weight)+pixels[i]*weight+128)>>8);
        }
        var result=BitmapSource.Create(PortraitSide,PortraitSide,96,96,PixelFormats.Bgra32,null,pixels,stride);
        result.Freeze();
        if(shiftedFrame){cachedSplit=mix;shiftKey=top;shiftFrame=result;}
        else{neutralKey=top;neutralFrame=result;}
        return result;
    }
    void ReleasePortrait(){
        master=neutralFrame=neutralKey=null;
        if(shiftFrame!=dressBase){shiftKey=shiftFrame=null;}
    }
}