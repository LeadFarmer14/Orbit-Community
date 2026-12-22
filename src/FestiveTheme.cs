using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Orbit {
    const int ChristmasAccent=5;
    const int FestivePhaseCount=12;
    int festivePhase;
    bool festiveMotion;
    bool ChristmasTheme {get{return theme==ChristmasAccent;}}
    static readonly Color[] festiveBulbs={C("F5CE86"),C("E89082"),C("91C7A3"),C("FFF1C7")};
    static readonly Color festiveCord=C("65795F");

    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool SystemAnimationParameters(uint action,uint parameter,out int value,uint flags);

    static bool FestiveMotionAllowed(){
        // SPI_GETCLIENTAREAANIMATION honors Windows' existing animation preference.
        int enabled;
        return !SystemInformation.HighContrast&&SystemAnimationParameters(0x1042,0,out enabled,0)&&enabled!=0;
    }

    void ApplyOrbitPalette(){
        gold=accents[theme];
        if(ChristmasTheme){
            BackColor=C("0D1716");
            panel=C("16241F");
            line=C("364C42");
            dim=C("C7D7CF");
            ink=C("F5F8ED");
            festiveMotion=FestiveMotionAllowed();
        }else{
            BackColor=C("0C101C");
            panel=C("141827");
            line=C("293346");
            dim=C("B8C5D6");
            ink=C("F2F6FF");
            festiveMotion=false;
        }
        festivePhase=0;
    }

    Rectangle FestiveStripBounds(){
        // Under the navigation, clear of both the brand at left and the content below.
        int left=UiMargin+BrandReserve+7,top=HeaderTop+HeaderHeight+1;
        int width=W-UiMargin-left;
        if(width<150||HeaderBottom-top<7)return Rectangle.Empty;
        return new Rectangle(left,top,width,HeaderBottom-top);
    }

    static bool ShouldAdvanceFestive(bool christmas,bool motion,bool visible){
        return christmas&&motion&&visible;
    }

    void AdvanceFestiveLights(){
        if(!ShouldAdvanceFestive(ChristmasTheme,festiveMotion,RenderingVisible))return;
        var strip=FestiveStripBounds();
        if(strip.IsEmpty)return;
        festivePhase=(festivePhase+1)%FestivePhaseCount;
        Invalidate(strip);
    }

    static int FestiveBulbAlpha(int bulb,int phase,bool motion){
        if(!motion)return 208;
        int wave=(phase+bulb*5)%FestivePhaseCount;
        int rise=Math.Min(wave,FestivePhaseCount-wave);
        // A slow, staggered shimmer. No bulb blinks completely off.
        return 180+12*rise;
    }

    void DrawFestiveDetails(){
        if(!ChristmasTheme)return;
        var strip=FestiveStripBounds();
        if(!strip.IsEmpty&&paintClip.IntersectsWith(strip))DrawFestiveStrip(strip);
        var detail=new Rectangle(2,H-16,Math.Min(11,UiMargin-3),13);
        if(paintClip.IntersectsWith(detail))DrawFestiveParcel(detail);
    }

    void DrawFestiveStrip(Rectangle strip){
        var state=g.Save();
        try{
            g.SetClip(strip,CombineMode.Intersect);
            float centerY=strip.Top+1.3f;
            float sag=Math.Min(2.8f,(strip.Height-5)*.42f);
            const int strand=88;
            using(var wire=new Pen(Color.FromArgb(130,festiveCord),1))
            using(var light=new SolidBrush(Color.White)){
                for(int x=strip.Left+11;x<strip.Right-7;x+=strand){
                    int end=Math.Min(strip.Right-7,x+strand),span=end-x;
                    g.DrawBezier(wire,x,centerY,x+span/3f,centerY+sag,end-span/3f,centerY+sag,end,centerY);
                }
                int count=Math.Min(37,Math.Max(5,(strip.Width-25)/38));
                float spacing=(strip.Width-38)/(float)(count-1);
                for(int i=0;i<count;i++){
                    float x=strip.Left+18+i*spacing;
                    float part=((x-strip.Left-11)%strand)/strand;
                    float y=centerY+3*sag*part*(1-part);
                    Color hue=festiveBulbs[i%festiveBulbs.Length];
                    int alpha=FestiveBulbAlpha(i,festivePhase,festiveMotion);
                    light.Color=Color.FromArgb(alpha/8,hue);
                    g.FillEllipse(light,x-4.1f,y+.25f,8.2f,6f);
                    light.Color=Color.FromArgb(145,festiveCord);
                    g.FillRectangle(light,x-1,y-.35f,2,1.8f);
                    light.Color=Color.FromArgb(alpha,hue);
                    g.FillEllipse(light,x-1.9f,y+1.1f,3.8f,3.8f);
                }
                // A tiny holly sprig hides at the end of the wire.
                float endX=strip.Right-5, endY=strip.Top+3;
                light.Color=Color.FromArgb(151,festiveBulbs[2]);
                g.FillEllipse(light,endX-5,endY-2,5,2.5f);
                g.FillEllipse(light,endX-0.7f,endY-0.6f,3.9f,2.4f);
                light.Color=Color.FromArgb(172,festiveBulbs[1]);
                g.FillEllipse(light,endX-2,endY-0.8f,2.6f,2.6f);
            }
        }finally{g.Restore(state);}
    }

    void DrawFestiveParcel(Rectangle detail){
        if(detail.Width<7)return;
        using(var pine=new Pen(Color.FromArgb(152,festiveBulbs[2]),1))
        using(var ribbon=new Pen(Color.FromArgb(178,festiveBulbs[0]),1)){
            int x=detail.Left+1,y=detail.Top+5,w=detail.Width-2;
            g.DrawRectangle(pine,x,y,w,6);
            g.DrawLine(ribbon,x+w/2,y,x+w/2,y+6);
            g.DrawLine(ribbon,x,y+2,x+w,y+2);
            g.DrawArc(ribbon,x+w/2-3,y-4,3,4,0,300);
            g.DrawArc(ribbon,x+w/2,y-4,3,4,-120,300);
        }
    }
}
