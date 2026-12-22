using System;
using System.Drawing;
using System.Windows.Forms;

partial class Orbit {
    VersionStatusControl versionBadge;
    ToolTip versionTip;
    static readonly Color versionGreen=Color.FromArgb(137,214,169);
    static readonly Color versionRed=Color.FromArgb(249,146,144);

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
            case OrbitVersionState.Outdated:return "Latest available: "+(orbitUpdate==null?"unknown":orbitUpdate.Tag)+". Choose Update beside the clock.";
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
        return r.Width>=170?new Rectangle(r.Left+90,r.Top+(r.Height-7)/2,7,7):
            new Rectangle(r.Left+6,r.Top+(r.Height-32)/2+20,7,7);
    }
    static Rectangle VersionStatusVersionArea(Rectangle r){
        return r.Width>=170?new Rectangle(r.Left+6,r.Top,80,r.Height):
            new Rectangle(r.Left+6,r.Top+(r.Height-32)/2,r.Width-12,17);
    }
    static Rectangle VersionStatusTextArea(Rectangle r){
        var dot=VersionStatusDot(r);
        return new Rectangle(dot.Right+6,r.Width>=170?r.Top:dot.Top-4,
            r.Right-dot.Right-9,r.Width>=170?r.Height:15);
    }
    static int VersionStatusVersionSize(Rectangle r){return r.Width>=118?13:12;}
    static int VersionStatusTextSize(Rectangle r){return r.Width>=170?11:10;}

    static Rectangle VersionUpdateActionArea(Rectangle r){
        var dot=VersionStatusDot(r);
        int left=dot.Left-4, height=r.Width>=170?27:18;
        int top=dot.Top+(dot.Height-height)/2;
        if(r.Width<170)top=Math.Max(top,VersionStatusVersionArea(r).Bottom);
        return new Rectangle(left,top,r.Right-left-3,height);
    }

    string VersionBadgeDisplayText(){return VersionBadgeActionable?"UPDATE":VersionBadgeText();}

    void DrawVersionBadge(Graphics graphics,Rectangle r,bool focused,bool hovered){
        bool actionable=VersionBadgeActionable;
        Color signal=VersionBadgeState==OrbitVersionState.Outdated?versionRed:
            VersionBadgeState==OrbitVersionState.Current?versionGreen:dim;
        using(var fill=new SolidBrush(BackColor))graphics.FillRectangle(fill,r);
        var action=VersionUpdateActionArea(r);
        if(actionable){
            // Only a real update gets a visible bounded button. The broader
            // native hit target remains available for touch and keyboard use.
            using(var tint=new SolidBrush(Color.FromArgb(hovered?44:23,versionRed)))
            using(var border=new SolidBrush(versionRed)){
                graphics.FillRectangle(tint,action);
                graphics.FillRectangle(border,action.Left,action.Top,action.Width,1);
                graphics.FillRectangle(border,action.Left,action.Bottom-1,action.Width,1);
                graphics.FillRectangle(border,action.Left,action.Top,1,action.Height);
                graphics.FillRectangle(border,action.Right-1,action.Top,1,action.Height);
            }
        }
        using(var dot=new SolidBrush(signal))graphics.FillEllipse(dot,VersionStatusDot(r));
        var opts=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|
            TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.PreserveGraphicsClipping;
        var status=VersionStatusTextArea(r);
        TextRenderer.DrawText(graphics,installedVersionLabel,VersionBadgeFont(VersionStatusVersionSize(r)),
            VersionStatusVersionArea(r),ink,opts);
        TextRenderer.DrawText(graphics,VersionBadgeDisplayText(),
            VersionBadgeFont(actionable?11:VersionStatusTextSize(r)),status,signal,opts);
        if(actionable&&focused)ControlPaint.DrawFocusRectangle(graphics,Rectangle.Inflate(action,-2,-2));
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
