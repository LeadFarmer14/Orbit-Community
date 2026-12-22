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
            case OrbitVersionState.Outdated:return "Latest available: "+(orbitUpdate==null?"unknown":orbitUpdate.Tag)+". Select to update.";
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

    void InitializeVersionBadge(){
        versionBadge=new VersionStatusControl(this);
        versionBadge.Click+=(s,e)=>InvokeVersionBadge(OfferOrbitUpdate);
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

    void DrawVersionBadge(Graphics graphics,Rectangle r,bool focused,bool hovered){
        bool compact=r.Width<118;
        bool actionable=VersionBadgeActionable;
        Color signal=VersionBadgeState==OrbitVersionState.Outdated?versionRed:
            VersionBadgeState==OrbitVersionState.Current?versionGreen:dim;
        using(var fill=new SolidBrush(hovered&&actionable?line:panel))
        using(var rule=new SolidBrush(actionable?signal:Color.FromArgb(110,gold)))
        using(var dot=new SolidBrush(signal)){
            graphics.FillRectangle(fill,r);
            graphics.FillRectangle(rule,r.X,r.Y,r.Width,1);
            int y=r.Top+(r.Height-34)/2;
            graphics.FillEllipse(dot,r.X+10,y+21,7,7);
            var opts=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|
                TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.PreserveGraphicsClipping;
            TextRenderer.DrawText(graphics,installedVersionLabel,VersionBadgeFont(compact?13:15),
                new Rectangle(r.X+10,y,r.Width-20,17),ink,opts);
            TextRenderer.DrawText(graphics,VersionBadgeText(),VersionBadgeFont(compact?10:11),
                new Rectangle(r.X+22,y+17,r.Width-27,15),signal,opts);
        }
        if(focused&&actionable)ControlPaint.DrawFocusRectangle(graphics,Rectangle.Inflate(r,-3,-3));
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
