using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Orbit {
    // Keep the old Christmas preference index so existing profiles automatically get FESTIVE.
    const int FestiveAccent=5;
    const int FestivePhaseCount=48;
    readonly Timer festiveTimer=new Timer{Interval=360};
    int festivePhase;
    bool festiveMotion;
    bool FestiveTheme {get{return theme==FestiveAccent;}}
    static readonly Color[] festiveBulbs={C("FF414D"),C("4AF58B"),C("FFB93D"),C("FF6574"),C("62E7B0"),C("85C6FF")};
    static readonly Color festiveCord=C("43865A");
    static readonly Color hatRed=C("DC293C"),hatShade=C("A9192E"),hatFur=C("FFF9EB");

    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool SystemAnimationParameters(uint action,uint parameter,out int value,uint flags);

    static bool FestiveMotionAllowed(){
        int enabled;
        return !SystemInformation.HighContrast&&SystemAnimationParameters(0x1042,0,out enabled,0)&&enabled!=0;
    }
    void ApplyOrbitPalette(){
        var palette=CurrentPalette();
        BackColor=palette.Background;panel=palette.Surface;line=palette.Border;
        ink=OrbitPalette.Readable(palette.Text,BackColor,panel);
        dim=OrbitPalette.Readable(palette.Muted,BackColor,panel);
        gold=OrbitPalette.Readable(palette.Accent,BackColor,panel);
        RefreshDerivedPalette();
        festiveMotion=FestiveTheme&&FestiveMotionAllowed();
        festivePhase=0;RefreshFestiveTimer();
    }

    Rectangle FestiveStripBounds(){
        // Use the full width under navigation. Reserve room for dangling bulbs
        // while keeping the card labels, navigation and clock readable.
        int top=Math.Max(BrandMarkBounds().Bottom+2,HeaderTop+HeaderHeight+4);
        int width=W-2*UiMargin,height=HeaderBottom-top;
        if(width<150||height<20)return Rectangle.Empty;
        return new Rectangle(UiMargin,top,width,height);
    }
    const float FestiveHatAngle=-18f;
    Matrix FestiveHatTransform(){
        var mark=BrandMarkBounds();
        // Center the brim a little left of the planet's crown, not the old mark.
        // Tilt around the brim so the hat covers only the upper-left hemisphere.
        float width=Math.Max(18,(float)Math.Round(mark.Width*.58)),
            height=Math.Max(12,(float)Math.Round(width*31/45));
        float anchorX=mark.Left+mark.Width*.41f,anchorY=mark.Top+mark.Width*.12f;
        var transform=new Matrix();
        transform.Translate(-24.5f,-22f,MatrixOrder.Append);
        transform.Scale(width/45f,height/31f,MatrixOrder.Append);
        transform.Rotate(FestiveHatAngle,MatrixOrder.Append);
        transform.Translate(anchorX,anchorY,MatrixOrder.Append);
        return transform;
    }
    Rectangle FestiveHatBounds(){
        // Include the rotated silhouette and the antialiased edge for partial repaints.
        using(var transform=FestiveHatTransform()){
            var corners=new[]{new PointF(4,1),new PointF(42,1),new PointF(42,29),new PointF(4,29)};
            transform.TransformPoints(corners);
            float left=corners[0].X,top=corners[0].Y,right=left,bottom=top;
            foreach(var corner in corners){
                left=Math.Min(left,corner.X);top=Math.Min(top,corner.Y);
                right=Math.Max(right,corner.X);bottom=Math.Max(bottom,corner.Y);
            }
            return Rectangle.FromLTRB((int)Math.Floor(left)-1,(int)Math.Floor(top)-1,
                (int)Math.Ceiling(right)+1,(int)Math.Ceiling(bottom)+1);
        }
    }
    static bool ShouldAdvanceFestive(bool festive,bool motion,bool visible){return festive&&motion&&visible;}
    void RefreshFestiveTimer(){
        bool active=runtimeStarted&&!closing&&ShouldAdvanceFestive(FestiveTheme,festiveMotion,RenderingVisible);
        if(festiveTimer.Enabled!=active)festiveTimer.Enabled=active;
    }
    void AdvanceFestiveLights(){
        if(!ShouldAdvanceFestive(FestiveTheme,festiveMotion,RenderingVisible)||closing){festiveTimer.Stop();return;}
        var strip=FestiveStripBounds();
        if(strip.IsEmpty)return;
        festivePhase=(festivePhase+1)%FestivePhaseCount;
        Invalidate(strip);
    }
    static int FestiveBulbAlpha(int bulb,int phase,bool motion){
        if(!motion)return 236;
        int wave=(phase+bulb*3)%8,rise=Math.Min(wave,8-wave);
        // A genuine staggered twinkle: bulbs dim, change hue, then brighten.
        // No full blackout or synchronous full-screen strobe.
        return 90+rise*40;
    }
    static Color FestiveBulbColor(int bulb,int phase,bool motion){
        return festiveBulbs[(bulb+(motion?(phase+bulb*3)/8:0))%festiveBulbs.Length];
    }

    void DrawFestiveDetails(){
        if(!FestiveTheme)return;
        var hat=FestiveHatBounds();
        if(paintClip.IntersectsWith(hat))DrawFestiveHat();
        var strip=FestiveStripBounds();
        if(!strip.IsEmpty&&paintClip.IntersectsWith(strip))DrawFestiveStrip(strip);
    }
    void DrawFestiveHat(){
        var saved=g.Save();
        try{
            using(var transform=FestiveHatTransform())g.MultiplyTransform(transform);
            using(var cloth=new SolidBrush(hatRed))
            using(var shade=new SolidBrush(hatShade))
            using(var fur=new SolidBrush(hatFur))
            using(var shape=new GraphicsPath()){
                // Lean left, with a floppy pom-pom. The tilted brim partly covers the upper-left crown of the ORBIT planet.
                shape.AddBezier(10,20,10,9,17,1,29,5);
                shape.AddBezier(29,5,36,7,38,14,39,21);
                shape.AddLine(39,21,10,20);shape.CloseFigure();
                g.FillPath(cloth,shape);
                g.FillPolygon(shade,new[]{new Point(10,20),new Point(23,10),new Point(16,21)});
                g.FillEllipse(fur,4,6,11,11);
                g.FillEllipse(fur,7,17,35,10);
                g.FillEllipse(fur,10,20,28,9);
            }
        }finally{g.Restore(saved);}
    }
    void DrawFestiveStrip(Rectangle strip){DrawFestiveStripOn(g,strip,false);}
    void DrawFestiveStripOn(Graphics canvas,Rectangle strip,bool miniature){
        if(strip.Width<35||strip.Height<18)return;
        var saved=canvas.Save();
        try{
            canvas.SetClip(strip,CombineMode.Intersect);
            canvas.SmoothingMode=SmoothingMode.AntiAlias;
            float bulbW=miniature?7:W>=1440?15:11,bulbH=miniature?10:W>=1440?20:15;
            float wireY=strip.Top+2.0f,sag=Math.Min(7.0f,Math.Max(2.0f,strip.Height-bulbH-9));
            int strand=miniature?62:W>=1440?135:94;
            float margin=bulbW*.9f;
            float left=strip.Left+margin,right=strip.Right-margin;
            using(var wire=new Pen(festiveCord,miniature?1.2f:2.2f))
            using(var light=new SolidBrush(Color.White)){
                for(float x=left;x<right;x+=strand){
                    float end=Math.Min(right,x+strand),span=end-x;
                    canvas.DrawBezier(wire,x,wireY,x+span/3f,wireY+sag,end-span/3f,wireY+sag,end,wireY);
                }
                int maxCount=miniature?9:60;
                int count=Math.Min(maxCount,Math.Max(2,(int)((right-left)/(miniature?22:W>=1440?49:35))));
                float spacing=(right-left)/(count-1);
                for(int i=0;i<count;i++){
                    float x=left+i*spacing;
                    float baseX=left+(float)Math.Floor((x-left)/strand)*strand;
                    float segment=Math.Min(strand,right-baseX);
                    float part=segment<=0?0:(x-baseX)/segment;
                    float y=wireY+3*sag*part*(1-part);
                    bool motion=festiveMotion&&!miniature;
                    Color hue=FestiveBulbColor(i,festivePhase,motion);
                    int alpha=FestiveBulbAlpha(i,festivePhase,motion);
                    light.Color=Color.FromArgb(alpha/6,hue);
                    canvas.FillEllipse(light,x-bulbW*.95f,y-2,bulbW*1.9f,bulbH+9);
                    light.Color=festiveCord;
                    canvas.FillRectangle(light,x-bulbW*.19f,y,bulbW*.38f,4);
                    light.Color=Color.FromArgb(alpha,hue);
                    canvas.FillEllipse(light,x-bulbW/2,y+3,bulbW,bulbH);
                    light.Color=Color.FromArgb(alpha/2,Color.White);
                    canvas.FillEllipse(light,x-bulbW*.24f,y+5,Math.Max(2,bulbW*.24f),bulbH*.29f);
                }
            }
        }finally{canvas.Restore(saved);}
    }
}
