using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// App-owned prompts only. Native system/security dialogs and file pickers are unchanged.
sealed class OrbitDialog : Form {
    internal const string DialogName="OrbitBrandedDialog";
    internal const string BodyName="OrbitDialogBody";
    readonly DialogResult safeResult;
    readonly Label body;
    readonly Panel scroll;
    readonly Label heading, badge;
    readonly FlowLayoutPanel buttons;
    readonly Panel accent, titleStrip;
    readonly Color background, textColor, muted, highlight;
    readonly Button safeButton;
    readonly Font headingFont, bodyFont, buttonFont, badgeFont;
    internal string MessageText { get { return body.Text; } }

    static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
    static Color ContrastInk(Color c){
        return (299*c.R+587*c.G+114*c.B)>150000?Color.FromArgb(12,16,28):Color.White;
    }
    internal OrbitDialog(string message,string caption,MessageBoxButtons choice,MessageBoxIcon icon,Color brand,OrbitPalette palette=null) {
        // ORBIT uses these four button sets. Reject unsupported calls,
        // rather than silently guessing semantics for an unfamiliar dialog.
        if(choice!=MessageBoxButtons.OK&&choice!=MessageBoxButtons.OKCancel&&choice!=MessageBoxButtons.YesNo&&choice!=MessageBoxButtons.YesNoCancel)
            throw new ArgumentOutOfRangeException("choice");
        bool high=SystemInformation.HighContrast;
        background=high?SystemColors.Window:palette!=null?palette.Surface:C(0x151927);
        textColor=high?SystemColors.WindowText:palette!=null?palette.Text:C(0xF4F6FC);
        muted=high?SystemColors.WindowText:palette!=null?palette.Muted:C(0xBCC6D8);
        highlight=high?SystemColors.Highlight:brand;
        Text=String.IsNullOrWhiteSpace(caption)?"ORBIT":caption;
        Name=DialogName;AccessibleName=Text;AccessibleRole=AccessibleRole.Dialog;
        BackColor=background;ForeColor=textColor;ShowInTaskbar=false;
        FormBorderStyle=FormBorderStyle.None;MinimizeBox=false;MaximizeBox=false;
        StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
        headingFont=new Font("Segoe UI",17,FontStyle.Bold);
        bodyFont=new Font("Segoe UI",11);
        buttonFont=new Font("Segoe UI",11,FontStyle.Bold);
        badgeFont=new Font("Segoe UI",9,FontStyle.Bold);
        string severity=icon==MessageBoxIcon.Error?"ERROR":icon==MessageBoxIcon.Warning?"NOTICE":
            choice==MessageBoxButtons.OK?"INFORMATION":"CONFIRMATION";
        accent=new Panel{BackColor=highlight,TabStop=false,AccessibleRole=AccessibleRole.None};
        badge=new Label{Text="ORBIT  /  "+severity,Font=badgeFont,ForeColor=highlight,BackColor=background,AutoSize=false,UseMnemonic=false};
        heading=new Label{Text=Text,Font=headingFont,ForeColor=textColor,BackColor=background,AutoSize=false,UseMnemonic=false};
        scroll=new Panel{AutoScroll=true,BackColor=background,TabStop=false};
        body=new Label{Name=BodyName,AccessibleName="Message",AccessibleDescription=message,Text=message??"",
            Font=bodyFont,ForeColor=textColor,BackColor=background,AutoSize=false,UseMnemonic=false};
        scroll.Controls.Add(body);
        buttons=new FlowLayoutPanel{BackColor=background,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,TabStop=false};
        Controls.AddRange(new Control[]{accent,badge,heading,scroll,buttons});
        bool yesNo=choice==MessageBoxButtons.YesNo||choice==MessageBoxButtons.YesNoCancel;
        Button primary=AddButton(yesNo?"Yes":"OK",yesNo?DialogResult.Yes:DialogResult.OK,true,high,palette);
        if(choice==MessageBoxButtons.OK)safeButton=primary;
        else if(choice==MessageBoxButtons.YesNo)safeButton=AddButton("No",DialogResult.No,false,high,palette);
        else{
            // For Spooner, No means browse for another executable, whereas Cancel
            // means take no action. Keep these separate, with Cancel as the safe default.
            if(choice==MessageBoxButtons.YesNoCancel)AddButton("No",DialogResult.No,false,high,palette);
            safeButton=AddButton("Cancel",DialogResult.Cancel,false,high,palette);
        }
        // Explicitly affirmative click remains gold, but keyboard default is always safe.
        // This includes update, download, external link and recovery confirmations.
        safeResult=safeButton.DialogResult;
        AcceptButton=safeButton;CancelButton=safeButton;
        titleStrip=OrbitChrome.AddHeader(this,palette==null?C(0x0C101C):palette.Background,textColor,highlight,96f,safeResult);
        Shown+=(s,e)=>{ActiveControl=safeButton;safeButton.Focus();};
    }

    Button AddButton(string title,DialogResult result,bool primary,bool high,OrbitPalette palette){
        var b=new Button{Name="OrbitDialog"+result,Text=title,AccessibleName=title,AccessibleRole=AccessibleRole.PushButton,
            DialogResult=result,Font=buttonFont,UseVisualStyleBackColor=false,FlatStyle=FlatStyle.Flat,
            BackColor=primary?highlight:(high?SystemColors.Control:palette!=null?OrbitPalette.Blend(palette.Surface,palette.Text,8):C(0x273144)),
            ForeColor=primary?(high?SystemColors.HighlightText:OrbitPalette.OnColor(highlight,palette==null?ContrastInk(highlight):palette.Background)):(high?SystemColors.ControlText:textColor),TabStop=true};
        Color normalBorder=primary?highlight:muted;
        b.FlatAppearance.BorderSize=1;b.FlatAppearance.BorderColor=normalBorder;
        b.GotFocus+=(s,e)=>{b.FlatAppearance.BorderSize=3;b.FlatAppearance.BorderColor=primary?b.ForeColor:highlight;};
        b.LostFocus+=(s,e)=>{b.FlatAppearance.BorderSize=1;b.FlatAppearance.BorderColor=normalBorder;};
        b.Click+=(s,e)=>{DialogResult=result;};
        buttons.Controls.Add(b);
        return b;
    }

    internal void FitDialog(Rectangle work,Rectangle ownerBounds,float dpi) {
        Func<int,int> s=n=>Math.Max(1,(int)Math.Round(n*dpi/96f));
        int pad=s(22),gap=s(12),header=OrbitChrome.TitleHeight(dpi);
        int frameW=Width-ClientSize.Width,frameH=Height-ClientSize.Height;
        int availableW=Math.Max(1,work.Width-frameW-s(12)),availableH=Math.Max(1,work.Height-frameH-s(12));
        int width=Math.Min(s(620),availableW);
        int inner=Math.Max(1,width-2*pad);
        var flags=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl;
        int headingHeight=TextRenderer.MeasureText(heading.Text,headingFont,new Size(inner,int.MaxValue),flags).Height+s(6);
        int badgeHeight=s(20),buttonHeight=s(46);
        int bodyWidth=Math.Max(1,inner-SystemInformation.VerticalScrollBarWidth);
        int wantedBody=Math.Max(s(50),TextRenderer.MeasureText(body.Text,bodyFont,new Size(bodyWidth,int.MaxValue),flags).Height+s(12));
        int top=header+pad+badgeHeight+gap+headingHeight+gap;
        int footer=pad+buttonHeight+gap;
        int height=Math.Min(availableH,top+Math.Min(s(330),wantedBody)+footer);
        // For extremely small selected displays keep the actionable bottom row visible.
        int scrollHeight=Math.Max(1,height-top-footer);
        ClientSize=new Size(width,height);
        titleStrip.SetBounds(0,0,width,header);titleStrip.BringToFront();
        accent.SetBounds(0,header,width,s(2));badge.SetBounds(pad,header+pad,inner,badgeHeight);
        heading.SetBounds(pad,header+pad+badgeHeight+gap,inner,headingHeight);
        scroll.SetBounds(pad,top,inner,scrollHeight);
        body.SetBounds(0,0,bodyWidth,wantedBody);
        scroll.AutoScrollMinSize=new Size(0,wantedBody);
        buttons.SetBounds(pad,Math.Max(0,height-pad-buttonHeight),inner,buttonHeight);
        foreach(Button button in buttons.Controls){
            button.Margin=new Padding(gap,0,0,0);
            button.Size=new Size(Math.Min(s(128),Math.Max(1,(inner-gap*buttons.Controls.Count)/buttons.Controls.Count)),buttonHeight);
        }
        int x=ownerBounds.Left+(ownerBounds.Width-Width)/2,y=ownerBounds.Top+(ownerBounds.Height-Height)/2;
        Location=new Point(Math.Max(work.Left,Math.Min(x,work.Right-Width)),Math.Max(work.Top,Math.Min(y,work.Bottom-Height)));
    }

    protected override bool ProcessDialogKey(Keys keyData){
        if(keyData==Keys.Escape){DialogResult=safeResult;return true;}
        return base.ProcessDialogKey(keyData);
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(DialogResult==DialogResult.None||DialogResult==DialogResult.Cancel)DialogResult=safeResult;
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing){
        base.Dispose(disposing);
        if(disposing){headingFont.Dispose();bodyFont.Dispose();buttonFont.Dispose();badgeFont.Dispose();}
    }

    static Orbit RootOrbit(Form form){
        while(form!=null){
            var orbit=form as Orbit;if(orbit!=null)return orbit;
            form=form.Owner;
        }
        return null;
    }
    public static DialogResult Show(string message,string caption="ORBIT",MessageBoxButtons choice=MessageBoxButtons.OK,
        MessageBoxIcon icon=MessageBoxIcon.None,MessageBoxDefaultButton defaultButton=MessageBoxDefaultButton.Button1){
        return Show(Form.ActiveForm,message,caption,choice,icon,defaultButton);
    }
    public static DialogResult Show(IWin32Window owner,string message,string caption="ORBIT",MessageBoxButtons choice=MessageBoxButtons.OK,
        MessageBoxIcon icon=MessageBoxIcon.None,MessageBoxDefaultButton defaultButton=MessageBoxDefaultButton.Button1){
        Form host=owner as Form;
        Orbit orbit=RootOrbit(host);
        using(var dialog=new OrbitDialog(message,caption,choice,icon,orbit!=null?orbit.DialogAccent:C(0xEBC452),orbit==null?null:orbit.DialogPalette)){
            Rectangle work=owner!=null?Screen.FromHandle(owner.Handle).WorkingArea:Screen.FromPoint(Cursor.Position).WorkingArea;
            Rectangle anchor=host!=null?host.Bounds:work;
            using(var g=dialog.CreateGraphics())dialog.FitDialog(work,anchor,g.DpiX);
            Func<DialogResult> display=()=>owner==null?dialog.ShowDialog():dialog.ShowDialog(owner);
            return orbit==null?display():orbit.ShowOwnedOrbitPrompt(display);
        }
    }
}
