using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Only installed on ORBIT-owned dialogs. Never apply to native security prompts,
// FileDialog, FolderBrowserDialog, ColorDialog, or any other application's window.
static class OrbitChrome {
    internal const string HeaderName="OrbitDialogTitleStrip", CloseName="OrbitDialogClose";
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam);
    internal static int TitleHeight(float dpi){return Math.Max(28,(int)Math.Round(32*dpi/96f));}
    static Color Blend(Color a,Color b,int alpha){return Color.FromArgb((a.R*(255-alpha)+b.R*alpha)/255,(a.G*(255-alpha)+b.G*alpha)/255,(a.B*(255-alpha)+b.B*alpha)/255);}
    static DialogResult SafeResult(Form form){
        var button=form.CancelButton as Button;
        return button!=null&&button.DialogResult!=DialogResult.None?button.DialogResult:DialogResult.Cancel;
    }
    internal static void CloseSafely(Form form,DialogResult result){
        if(form.IsDisposed)return;
        form.DialogResult=result;
        form.Close();
    }
    internal static Panel AddHeader(Form form,Color background,Color ink,Color accent,float dpi,DialogResult safe){
        bool high=SystemInformation.HighContrast;
        Color bg=high?SystemColors.Window:background;
        Color fg=high?SystemColors.WindowText:ink;
        Color focus=high?SystemColors.Highlight:accent;
        form.FormBorderStyle=FormBorderStyle.None;
        form.MaximizeBox=false;form.MinimizeBox=false;
        // Keep the actual window title for Alt-Tab, accessibility and owner discovery.
        form.AccessibleName=form.Text;form.AccessibleRole=AccessibleRole.Dialog;
        var strip=new Panel{Name=HeaderName,BackColor=bg,ForeColor=fg,TabStop=false,Tag=focus};
        var label=new Label{Text=form.Text.StartsWith("ORBIT",StringComparison.OrdinalIgnoreCase)?form.Text:"ORBIT  /  "+form.Text,AccessibleName=form.Text,AutoEllipsis=true,UseMnemonic=false,
            TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Segoe UI",10,FontStyle.Bold),ForeColor=fg,BackColor=bg};
        var close=new Button{Name=CloseName,Text="×",AccessibleName="Close dialog",
            AccessibleRole=AccessibleRole.PushButton,TabStop=true,TabIndex=10000,Font=new Font("Segoe UI",15),
            ForeColor=fg,BackColor=bg,UseVisualStyleBackColor=false,FlatStyle=FlatStyle.Flat};
        close.FlatAppearance.BorderSize=0;close.FlatAppearance.MouseOverBackColor=high?SystemColors.ControlLight:Blend(bg,focus,45);
        close.FlatAppearance.MouseDownBackColor=high?SystemColors.ControlDark:Blend(bg,focus,80);
        close.GotFocus+=(s,e)=>{close.FlatAppearance.BorderSize=2;close.FlatAppearance.BorderColor=(Color)strip.Tag;};
        close.LostFocus+=(s,e)=>close.FlatAppearance.BorderSize=0;
        close.Click+=(s,e)=>CloseSafely(form,safe);
        close.AccessibleDescription="Closes the ORBIT dialog without accepting pending changes.";
        Action layout=()=>{
            int h=strip.Height,buttonWidth=Math.Max(h+8,40);
            close.SetBounds(Math.Max(0,strip.Width-buttonWidth),0,buttonWidth,h);
            label.SetBounds(12,0,Math.Max(0,close.Left-20),h);
        };
        strip.Resize+=(s,e)=>layout();
        // Standard WM_NCLBUTTONDOWN/HTCAPTION dragging for this real form only.
        MouseEventHandler drag=(s,e)=>{
            if(e.Button!=MouseButtons.Left||!form.Visible||!form.IsHandleCreated)return;
            Point screen=Cursor.Position;
            int position=(screen.X&0xffff)|((screen.Y&0xffff)<<16);
            ReleaseCapture();SendMessage(form.Handle,0x00A1,new IntPtr(2),new IntPtr(position));
        };
        strip.MouseDown+=drag;label.MouseDown+=drag;
        strip.Paint+=(s,e)=>{using(var pen=new Pen((Color)strip.Tag))e.Graphics.DrawLine(pen,0,strip.Height-1,strip.Width,strip.Height-1);};
        Font labelFont=label.Font,closeFont=close.Font;
        strip.Disposed+=(s,e)=>{labelFont.Dispose();closeFont.Dispose();};
        strip.Controls.AddRange(new Control[]{label,close});
        form.Controls.Add(strip);strip.BringToFront();
        strip.SetBounds(0,0,form.ClientSize.Width,TitleHeight(dpi));strip.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        layout();
        // The native close command and Alt+F4 still arrive as FormClosing.
        // Never let dismissal accept a destructive confirmation.
        form.FormClosing+=(s,e)=>{if(form.DialogResult==DialogResult.None||form.DialogResult==DialogResult.Cancel)form.DialogResult=safe;};
        return strip;
    }
    internal static void RecolorHeader(Control strip,Color background,Color ink,Color accent){
        if(SystemInformation.HighContrast)return;
        strip.BackColor=background;strip.ForeColor=ink;strip.Tag=accent;
        foreach(Control child in strip.Controls){
            child.BackColor=background;child.ForeColor=ink;
            var button=child as Button;
            if(button!=null){
                button.FlatAppearance.MouseOverBackColor=Blend(background,accent,45);
                button.FlatAppearance.MouseDownBackColor=Blend(background,accent,80);
                button.FlatAppearance.BorderColor=accent;
            }
        }
        strip.Invalidate(true);
    }
    // Fixed-layout dialogs already constructed their controls in client
    // coordinates. Preserve each bound exactly and reserve a strip above.
    // Leave unusually small screens on native chrome rather than clipping.
    internal static bool Apply(Form form,Form owner,Color background,Color ink,Color accent,float dpi=0){
        if(form.Controls.Find(HeaderName,false).Length!=0)return true;
        if(dpi<=0)using(var g=form.CreateGraphics())dpi=g.DpiX;
        var work=owner==null?Screen.FromControl(form).WorkingArea:Screen.FromControl(owner).WorkingArea;
        int header=TitleHeight(dpi);
        Size body=form.ClientSize;
        if(body.Width>work.Width||body.Height+header>work.Height)return false;
        var controls=form.Controls.Cast<Control>().ToArray();
        var bounds=controls.Select(c=>c.Bounds).ToArray();
        form.SuspendLayout();
        try{
            form.FormBorderStyle=FormBorderStyle.None;
            form.ClientSize=new Size(body.Width,body.Height+header);
            for(int i=0;i<controls.Length;i++)controls[i].Bounds=new Rectangle(bounds[i].X,bounds[i].Y+header,bounds[i].Width,bounds[i].Height);
            AddHeader(form,background,ink,accent,dpi,SafeResult(form));
        }finally{form.ResumeLayout(false);}
        return true;
    }
}
