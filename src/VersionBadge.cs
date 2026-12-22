using System;
using System.Drawing;
using System.Windows.Forms;

partial class Orbit {
    VersionStatusControl versionBadge;
    ToolTip versionTip;
    static readonly Color versionGreen=Color.FromArgb(137,214,169);

    OrbitVersionState VersionBadgeState{
        get{
            if(checkedVersion==OrbitVersionState.NotChecked&&!checkOrbitUpdates)return OrbitVersionState.Disabled;
            return checkedVersion;
        }
    }

    string VersionBadgeText(){
        switch(VersionBadgeState){
            case OrbitVersionState.Current:return "CURRENT";
            case OrbitVersionState.Outdated:return "OUTDATED";
            case OrbitVersionState.Checking:return "CHECKING";
            case OrbitVersionState.Unavailable:return "UNAVAILABLE";
            case OrbitVersionState.Ahead:return "AHEAD";
            case OrbitVersionState.Disabled:return "CHECKS OFF";
            default:return "NOT CHECKED";
        }
    }

    string VersionBadgeDescription(){
        switch(VersionBadgeState){
            case OrbitVersionState.Current:return "Installed version matches the public release.";
            case OrbitVersionState.Outdated:return "Latest available: "+(orbitUpdate==null?"unknown":orbitUpdate.Tag)+". Use the update wrench beside the clock to update.";
            case OrbitVersionState.Checking:return "Checking GitHub for releases.";
            case OrbitVersionState.Unavailable:return "No verified release result. Try Settings → Check now.";
            case OrbitVersionState.Ahead:return "Installed version is newer than the release on this channel.";
            case OrbitVersionState.Disabled:return "Automatic checks are off. Use Settings → Check now.";
            default:return "No release check has finished yet.";
        }
    }

    bool VersionBadgeActionable {get{return VersionBadgeState==OrbitVersionState.Outdated&&orbitUpdate!=null;}}

    void InvokeVersionBadge(Action offer){
        if(VersionBadgeActionable)RunOrbitDialog(offer);
    }

    VersionStatusControl CreateVersionBadge(Action offer){
        var control=new VersionStatusControl(this);
        control.Click+=(s,e)=>InvokeVersionBadge(offer);
        return control;
    }

    void InitializeVersionBadge(){
        versionBadge=CreateVersionBadge(OfferOrbitUpdate);
        versionTip=new ToolTip();
        Controls.Add(versionBadge);
        Resize+=(s,e)=>LayoutVersionBadge();
        Disposed+=(s,e)=>versionTip.Dispose();
        LayoutVersionBadge();
        UpdateVersionBadge();
    }

    void LayoutVersionBadge(){
        if(versionBadge!=null)versionBadge.Bounds=UpdateButton();
    }

    void UpdateVersionBadge(){
        if(versionBadge==null||versionBadge.IsDisposed)return;
        versionBadge.AccessibleRole=VersionBadgeActionable?AccessibleRole.PushButton:AccessibleRole.StaticText;
        versionBadge.AccessibleName="ORBIT "+installedVersionLabel+" · "+VersionBadgeText()+". "+VersionBadgeDescription();
        versionBadge.TabStop=VersionBadgeActionable;
        versionBadge.Cursor=VersionBadgeActionable?Cursors.Hand:Cursors.Default;
        versionTip.SetToolTip(versionBadge,versionBadge.AccessibleName);
        versionBadge.Invalidate();
        Invalidate(UpdateButton());
    }

    Font VersionBadgeFont(int pixels){
        string key=pixels+"_True";
        Font font;
        if(!fonts.TryGetValue(key,out font)){
            font=new Font("Segoe UI",pixels,FontStyle.Bold,GraphicsUnit.Pixel);
            fonts.Add(key,font);
        }
        return font;
    }

    static Rectangle VersionStatusDot(Rectangle r){
        return r.Width>=170?new Rectangle(r.Left+122,r.Top+(r.Height-8)/2,8,8):
            new Rectangle(r.Left+6,r.Top+(r.Height-32)/2+20,7,7);
    }
    static Rectangle VersionStatusVersionArea(Rectangle r){
        return r.Width>=170?new Rectangle(r.Left+7,r.Top,108,r.Height):
            new Rectangle(r.Left+6,r.Top+(r.Height-35)/2,r.Width-12,20);
    }
    static Rectangle VersionStatusTextArea(Rectangle r){
        var dot=VersionStatusDot(r);
        return new Rectangle(dot.Right+6,r.Width>=170?r.Top:dot.Top-3,
            r.Right-dot.Right-9,r.Width>=170?r.Height:19);
    }
    static int VersionStatusVersionSize(Rectangle r){return r.Width>=170?18:r.Width>=118?16:13;}
    static int VersionStatusTextSize(Rectangle r){return r.Width>=170?15:r.Width>=118?13:11;}

    static Rectangle VersionUpdateActionArea(Rectangle r){
        if(r.Width>=170)return new Rectangle(r.Left+119,r.Top+(r.Height-36)/2,r.Width-122,36);
        int top=VersionStatusVersionArea(r).Bottom;
        return new Rectangle(r.Left+3,top,r.Width-6,Math.Max(0,r.Bottom-top-2));
    }

    string VersionBadgeDisplayText(Rectangle r){
        return VersionBadgeActionable?(r.Width>=170?"UPDATE AVAILABLE":"UPDATE"):VersionBadgeText();
    }

    void DrawVersionBadge(Graphics graphics,Rectangle r,bool focused,bool hovered){
        bool actionable=VersionBadgeActionable;
        using(var fill=new SolidBrush(BackColor))graphics.FillRectangle(fill,r);
        var opts=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|
            TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.PreserveGraphicsClipping;
        TextRenderer.DrawText(graphics,installedVersionLabel,VersionBadgeFont(VersionStatusVersionSize(r)),
            VersionStatusVersionArea(r),ink,opts);
        if(actionable){
            var action=VersionUpdateActionArea(r);
            bool wide=r.Width>=170;
            using(var fill=new SolidBrush(hovered?OrbitPalette.Blend(gold,AccentInk,12):gold))graphics.FillRectangle(fill,action);
            int mark=wide?15:12;
            DrawVersionWrench(graphics,action.X+7,action.Top+(action.Height-mark)/2,mark);
            int left=action.X+mark+14;
            int textWidth=Math.Max(0,action.Right-left-5);
            if(wide){
                TextRenderer.DrawText(graphics,"UPDATE",VersionBadgeFont(14),
                    new Rectangle(left,action.Top+2,textWidth,17),AccentInk,opts);
                TextRenderer.DrawText(graphics,"AVAILABLE",VersionBadgeFont(13),
                    new Rectangle(left,action.Top+17,textWidth,17),AccentInk,opts);
            }else{
                TextRenderer.DrawText(graphics,VersionBadgeDisplayText(r),VersionBadgeFont(11),
                    new Rectangle(left,action.Top,textWidth,action.Height),AccentInk,opts);
            }
            if(focused)ControlPaint.DrawFocusRectangle(graphics,Rectangle.Inflate(action,-2,-2),BackColor,gold);
        }else{
            Color signal=VersionBadgeState==OrbitVersionState.Current?CurrentSignal:dim;
            using(var dot=new SolidBrush(signal))graphics.FillEllipse(dot,VersionStatusDot(r));
            TextRenderer.DrawText(graphics,VersionBadgeDisplayText(r),VersionBadgeFont(VersionStatusTextSize(r)),
                VersionStatusTextArea(r),signal,opts);
        }
    }

    void DrawVersionWrench(Graphics graphics,int x,int y,int size){
        float scale=size/18f;
        using(var pen=new Pen(AccentInk,Math.Max(1.4f,2*scale))){
            pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
            pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
            graphics.DrawLines(pen,new[]{
                new PointF(x+1*scale,y+15*scale),new PointF(x+8*scale,y+8*scale),
                new PointF(x+8*scale,y+4*scale),new PointF(x+11*scale,y+1*scale),
                new PointF(x+15*scale,y+1*scale),new PointF(x+12*scale,y+4*scale),
                new PointF(x+14*scale,y+6*scale),new PointF(x+17*scale,y+3*scale),
                new PointF(x+17*scale,y+7*scale),new PointF(x+14*scale,y+10*scale),
                new PointF(x+10*scale,y+10*scale),new PointF(x+3*scale,y+17*scale),
                new PointF(x+1*scale,y+15*scale)
            });
        }
    }

    sealed class VersionStatusControl : Button {
        readonly Orbit orbit;
        bool hovered;
        public VersionStatusControl(Orbit owner){
            orbit=owner;
            FlatStyle=FlatStyle.Flat;
            FlatAppearance.BorderSize=0;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        }
        protected override void OnPaint(PaintEventArgs e){orbit.DrawVersionBadge(e.Graphics,ClientRectangle,Focused,hovered);}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovered=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=false;Invalidate();}
    }
}
