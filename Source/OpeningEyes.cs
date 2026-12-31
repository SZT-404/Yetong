using System;
using System.Windows;
using System.Windows.Media;


partial class Signal {
    // Trace coordinates are four times the original portrait, measured from (1060,345).
    // WPF keeps these curves in vector form until the final display transform.
    static readonly Point[][] LidsHD={
        new[]{Pt(173,350),Pt(245,308),Pt(427,307),Pt(517,398),Pt(247,471),Pt(353,492)},
        new[]{Pt(835,276),Pt(928,154),Pt(1111,115),Pt(1212,120),Pt(949,309),Pt(1184,300)}
    };
    static Geometry Aperture(int eye,double shut){
        var p=LidsHD[eye];
        var g=new StreamGeometry();
        using(var ctx=g.Open()){
            ctx.BeginFigure(p[0],true,true);
            ctx.BezierTo(p[1]+(p[4]-p[1])*shut,p[2]+(p[5]-p[2])*shut,p[3],true,false);
            ctx.BezierTo(p[5],p[4],p[0],true,false);
        }
        g.Freeze();return g;
    }
    static LinearGradientBrush Wash(string a,string b){
        var wash=new LinearGradientBrush(Ink(a).Color,Ink(b).Color,90);
        wash.Freeze();return wash;
    }
    static readonly Brush snowInk=Ink("#2A144E"),snowRim=Ink("#EE52C1");
    Brush LashInk{get{return theme==3?snowInk:Brushes.Black;}}
    // Sample the approved Snow portrait at different depths in each iris.
    // The opening draws all edges as geometry at the target display scale.
    readonly LinearGradientBrush[] snowIris=new LinearGradientBrush[2];
    LinearGradientBrush SnowIris(bool left){
        int eye=left?0:1;
        if(snowIris[eye]!=null)return snowIris[eye];
        var image=CleanArt();
        var brush=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,
            StartPoint=left?Pt(390,324):Pt(1040,132),
            EndPoint=left?Pt(371,443):Pt(1062,276)};
        int[,] stops=left
            ?new int[,]{{1143,429,0},{1148,435,29},{1154,441,50},{1154,445,69},{1160,448,81},{1154,453,100}}
            :new int[,]{{1327,380,0},{1332,388,32},{1332,395,49},{1332,398,64},{1327,405,82},{1321,410,100}};
        var pixel=new byte[4];
        for(int i=0;i<stops.GetLength(0);i++){
            image.CopyPixels(new Int32Rect(stops[i,0],stops[i,1],1,1),pixel,4,0);
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(pixel[2],pixel[1],pixel[0]),stops[i,2]/100.0));
        }
        brush.Freeze();return snowIris[eye]=brush;
    }

    Drawing EyeDetail(bool left,double pupil){
        bool snow=theme==3;
        var group=new DrawingGroup();
        using(var dc=group.Open()){
            if(theme!=4)dc.DrawRectangle(snow?Wash("#A3A2C4","#DFE4EA"):Wash("#74648f","#b3a2c6"),null,left?new Rect(160,300,380,180):new Rect(820,95,410,220));
            if(theme!=4)dc.DrawGeometry(Ink(snow?"#414C4772":"#87413469"),null,PathOf(left?
                "M160 288 H540 V402 Q354 316 170 390Z":
                "M808 86 H1230 V161 Q1040 143 808 298Z"));
            var iris=PathOf(left?
                "M272 304 C272 376 314 419 371 440 C432 461 498 427 473 332 Z":
                "M943 158 C946 247 1023 307 1086 268 Q1166 220 1134 102 Z");
            if(theme==4)irisPencil.Trace(dc,iris);
            else dc.DrawGeometry(snow?SnowIris(left):Look.iris,new Pen(snow?snowInk:Ink("#100A2A"),12),iris);
            dc.PushClip(iris);
            if(theme!=4)dc.DrawGeometry(snow?Ink("#1EFF8AB8"):Look.glint,null,PathOf(left?
                "M290 398 Q373 363 483 386 L480 471 H298Z":
                "M951 241 Q1044 193 1144 174 L1143 304 H951Z"));
            if(theme!=4)dc.DrawGeometry(snow?Ink("#2681129F"):Look.reflection,null,PathOf(left?
                "M260 299 H490 V377 L387 348 280 383Z":
                "M932 100 H1144 V140 L1061 183 947 207Z"));
            // Dilate across each tilted pupil, keeping its central axis and
            // the painted iris and catchlight in place.
            double slope=left?.224:.18;
            double intercept=left?384-slope*310:1037-slope*131;
            dc.PushTransform(new MatrixTransform(pupil,0,(1-pupil)*slope,1,(1-pupil)*intercept,0));
            var slit=PathOf(left?
                "M370 310 Q370 354 409 411 Q416 369 397 315Z":
                "M1026 131 Q1026 188 1056 236 Q1065 182 1046 127Z");
            if(theme==4)finePencil.Trace(dc,slit);
            else dc.DrawGeometry(snow?snowInk:Ink("#0d0726"),null,slit);
            dc.Pop();
            if(theme==4){
                // Trace the lower reflection and retain the small interrupted lines
                // in the original iris. No wash on the white of the eye.
                dc.PushOpacity(.67);
                hairline.Trace(dc,PathOf(left?
                    "M292 413 Q314 394 335 390 M345 389 L364 386 M412 385 Q446 376 467 399 L471 411 M305 405 Q322 397 344 392 M436 384 Q456 382 465 397 M405 411 L411 428 M317 417 L329 422":
                    "M950 244 Q974 211 1008 210 L1019 214 M1068 200 Q1097 181 1128 177 M962 239 Q969 223 983 222 M995 214 L1011 215 M1055 233 L1060 258 M1070 197 Q1097 182 1106 184 M1115 199 L1117 186"));
                dc.Pop();
                dc.PushOpacity(.33);
                hairline.Trace(dc,PathOf(left?
                    "M298 382 L314 381 M339 376 L359 375 M320 399 L353 398 M371 396 L390 395 M400 394 L432 394 M444 394 L460 393 M331 417 H351 M363 415 L414 416 M424 416 H452 M356 431 L391 433 M417 437 H430":
                    "M959 195 L975 195 M995 196 L1019 195 M1040 195 H1082 M1092 194 H1128 M992 216 H1035 M1040 215 H1060 M1072 216 L1112 215 M968 236 L987 237 M1004 236 H1064 M1075 235 H1094 M1009 255 L1077 256"));
                dc.Pop();
            }
            dc.Pop();
            var spark=PathOf(left?
                "M281 376 Q304 359 335 362 Q321 383 293 382Z":
                "M945 216 Q968 197 989 196 Q979 220 948 220Z");
            if(theme==4)irisPencil.Trace(dc,spark);else dc.DrawGeometry(Ink(snow?"#FDFAFF":"#fff9fa"),null,spark);
            // Subtle bands follow the original scanline spacing, without an outer glow.
            var scan=new Pen(Ink("#12dad0ff"),3);
            if(theme!=4)for(int y=left?330:130;y<(left?465:302);y+=20)
                dc.DrawLine(scan,Pt(left?160:820,y),Pt(left?540:1230,y));
        }
        group.Freeze();return group;
    }
    internal static double PupilWidth(double ms){
        double opening=ms-BlackEnd,reopen=ms-Wake-460;
        return 1+.56*Ease(opening/170)-.72*Ease((opening-174)/238)+.16*Ease((opening-426)/143)
             +.68*Ease((reopen-115)/134)-.91*Ease((reopen-252)/204)+.23*Ease((reopen-465)/144);
    }
    readonly Drawing[,,] eyeDetails=new Drawing[looks.Length,2,65];
    Drawing EyeInk(int eye,double time){
        int k=Clamp((int)Math.Round(PupilWidth(time)*64)-48,0,64);
        return eyeDetails[theme,eye,k]??(eyeDetails[theme,eye,k]=EyeDetail(eye==0,(k+48)/64.0));
    }
    // Offsets are relative to each pupil. The return pulse has the reverse polarity.
    static readonly int[][][] Breaks={
        new[]{new[]{-13,2,-6,4},new[]{-5,7,11,6},new[]{9,2,-7,4}},
        new[]{new[]{-11,2,7,4},new[]{-4,10,-16,9},new[]{7,3,9,5},new[]{14,1,5,3}},
        new[]{new[]{-7,2,-4,2},new[]{0,5,6,4},new[]{10,1,-4,2}},
        new[]{new[]{-10,3,8,4},new[]{-3,5,-9,5},new[]{10,2,5,3}},
        new[]{new[]{-13,2,-8,3},new[]{-8,8,15,8},new[]{3,4,-10,6},new[]{12,2,-4,2}},
        new[]{new[]{-5,3,5,3},new[]{2,4,-4,2}}
    };
    internal static int Pulse(double ms,bool enabled){
        if(!enabled)return 0;
        ms-=Wake;
        if(ms>=142&&ms<382)return ms<210?1:ms<310?2:3;
        if(ms>=892&&ms<1105)return ms<956?4:ms<1041?5:6;
        return 0;
    }
    void EyeStrip(DrawingContext dc,Drawing detail,Geometry aperture,double y,double h,int shift,int fringe){
        if(h<=0)return;
        dc.PushClip(new RectangleGeometry(new Rect(0,y,1400,h)));
        fringe=(int)Math.Round(fringe*Separation*.01);
        if(fringe!=0){
            dc.PushTransform(new TranslateTransform((shift-fringe)*4,0));
            if(theme==4)finePencil.Trace(dc,aperture);else dc.DrawGeometry(Look.fringe,null,aperture);dc.Pop();
            dc.PushTransform(new TranslateTransform((shift+fringe)*4,0));
            if(theme==4)finePencil.Trace(dc,aperture);else dc.DrawGeometry(theme==3?snowRim:Look.accent,null,aperture);dc.Pop();
        }
        dc.PushTransform(new TranslateTransform(shift*4,0));
        dc.PushClip(aperture);dc.DrawDrawing(detail);dc.Pop();dc.Pop();dc.Pop();
    }
    // Direct contour traces of Signal.png at (1056,344), enlarged 3x.
    // Retain the different tips, spacing and thickness of the two eyes.
    static readonly Geometry[] lowerTrace={
        PathOf("F1 M101 268 Q121 281 148 294 Q176 327 227 341 Q286 354 384 312 Q316 349 250 349 Q200 344 149 303 L103 274Z M113 295 Q139 292 161 303 L156 312 Q144 296 113 295 Z M142 315 Q153 303 166 308 L170 316 Q159 309 142 315Z M165 329 Q171 319 187 318 L193 325 Q180 321 165 329Z M191 347 Q192 333 216 335 L219 341 Q198 337 191 347Z M225 358 Q230 348 237 344 L247 345 Q237 355 225 358Z M241 358 L250 346 258 346Z M273 357 L280 346 289 345Z"),
        PathOf("F1 M685 234 C751 217 823 220 866 192 Q903 168 932 114 L951 109 Q911 181 868 201 Q815 225 685 234Z M912 151 Q929 149 937 139 Q934 149 906 158Z M886 180 Q908 162 918 174 Q904 169 886 180Z M871 191 Q884 185 893 198 L868 193Z M846 205 Q856 204 860 214 L844 208Z M816 214 L821 225 810 216Z M767 222 L783 221 774 230Z")
    };
    static readonly Geometry[] upperTrace={
        PathOf("M24 258 Q80 259 106 246 L63 228 Q118 246 147 228 Q124 223 96 228 Q115 211 178 216 C252 206 334 217 397 259 L355 245 Q392 266 419 303 C356 242 209 238 145 267 Q155 294 186 321 Q164 308 103 274 Q59 272 24 258Z"),
        PathOf("M631 217 Q651 183 662 154 L619 178 Q656 137 714 113 L655 139 Q723 94 814 72 L866 40 844 65 Q889 56 931 23 L895 56 Q927 58 953 41 L939 57 Q978 59 1022 36 L966 79 990 80 966 86 Q932 146 897 175 Q920 131 919 96 C840 94 696 134 631 217Z")
    };
    static Geometry Silhouette(Geometry trace){
        Geometry result=Geometry.Empty;
        foreach(var fig in PathGeometry.CreateFromGeometry(trace).Figures)
            result=Geometry.Combine(result,new PathGeometry(new[]{fig}),GeometryCombineMode.Union,null);
        result.Freeze();return result;
    }
    static readonly Geometry[] bottomInk={Silhouette(lowerTrace[0]),Silhouette(lowerTrace[1])};
    static readonly Transform traceTransform=new MatrixTransform(4.0/3,0,0,4.0/3,-16,-4);
    static double CurveCoord(double a,double b,double c,double d,double u){
        double v=1-u;
        return a*v*v*v+3*b*v*v*u+3*c*v*u*u+d*u*u*u;
    }
    // Flatten once. Compute each point's travel from the original two lid
    // contours. Only the upper silhouette moves during the blink.
    sealed class LashContour {
        readonly Point[] rest,closed;
        internal LashContour(int eye){
            var fig=upperTrace[eye].GetFlattenedPathGeometry(.24,ToleranceType.Absolute).Figures[0];
            var path=new System.Collections.Generic.List<Point>{fig.StartPoint};
            foreach(var segment in fig.Segments){
                var poly=segment as PolyLineSegment;
                if(poly!=null)path.AddRange(poly.Points);
                else path.Add(((LineSegment)segment).Point);
            }
            rest=path.ToArray();closed=new Point[rest.Length];
            var p=LidsHD[eye];
            for(int i=0;i<rest.Length;i++){
                var point=rest[i];
                double x=(point.X-12)*4/3,lo=0,hi=1;
                for(int j=0;j<15;j++){
                    double u=(lo+hi)/2;
                    if(CurveCoord(p[0].X,p[1].X,p[2].X,p[3].X,u)<x)lo=u;
                    else hi=u;
                }
                double upper=3+.75*CurveCoord(p[0].Y,p[1].Y,p[2].Y,p[3].Y,lo);
                double lower=3+.75*CurveCoord(p[0].Y,p[4].Y,p[5].Y,p[3].Y,lo);
                double over=x<p[0].X?x-p[0].X:Math.Max(0,x-p[3].X);
                double along=(x-p[0].X)/(p[3].X-p[0].X);
                double wing=eye==0?along:1-along;
                double taper=Ease((1-wing)/.27);
                double dy=(point.Y-upper)*.34;
                if(wing<.23)dy=Math.Min(dy,3+wing*9);
                closed[i]=Pt(point.X-over*.31,lower+dy*taper+.10*Math.Abs(over));
            }
        }
        internal Geometry Pose(double t){
            var shape=new StreamGeometry();
            using(var ctx=shape.Open()){
                for(int i=0;i<rest.Length;i++){
                    var p=rest[i]+(closed[i]-rest[i])*t;
                    if(i==0)ctx.BeginFigure(p,true,true);
                    else ctx.LineTo(p,true,true);
                }
            }
            shape.Freeze();return shape;
        }
    }
    static readonly Lazy<LashContour[]> lashContours=new Lazy<LashContour[]>(
        ()=>new[]{new LashContour(0),new LashContour(1)});
    void OpeningLashes(DrawingContext dc,int eye,double shut){
        dc.PushTransform(traceTransform);
        dc.PushOpacity(1-shut);
        if(theme==4)finePencil.Trace(dc,bottomInk[eye]);else dc.DrawGeometry(LashInk,null,bottomInk[eye]);
        dc.Pop();
        var upper=lashContours.Value[eye].Pose(shut);
        if(theme==4)lashPencil.Trace(dc,upper);else dc.DrawGeometry(LashInk,null,upper);
        dc.Pop();
    }

    void DrawOpeningEyes(DrawingContext dc,double ms,bool signal){
        double shut=LidPosition(ms),power=EyePower(ms);
        if(power<=0)return;
        DrawEyesAt(dc,shut,power,ms,Pulse(ms,signal));
    }
    void DrawEyesAt(DrawingContext dc,double shut,double power,double ms,int pulse){
        dc.PushTransform(new MatrixTransform(.25,0,0,.25,1060,345));
        dc.PushOpacity(power*(1-.32*shut*shut));
        for(int eye=0;eye<2;eye++){

            if(shut>=.9999)continue;
            var aperture=Aperture(eye,shut);
            var detail=EyeInk(eye,ms);
            if(pulse==0){
                dc.PushClip(aperture);dc.DrawDrawing(detail);dc.Pop();
                continue;
            }
            int last=0;
            foreach(var band in Breaks[pulse-1]){
                int y=((eye==0?439:396)-345+band[0])*4;
                EyeStrip(dc,detail,aperture,last,y-last,0,0);
                EyeStrip(dc,detail,aperture,y,band[1]*4,band[2],band[3]);
                last=y+band[1]*4;
            }
            EyeStrip(dc,detail,aperture,last,520-last,0,0);
        }
        for(int eye=0;eye<2;eye++)OpeningLashes(dc,eye,shut);
        dc.Pop();dc.Pop();
    }
}
