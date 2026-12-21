using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Orbit {
    SpoonerReturnWindow spoonerReturn;

    void ShowSpoonerReturn(Process started,bool reportLaunchFailure=false) {
        SpoonerReturnWindow next=null;
        try {
            if(spoonerReturn!=null)spoonerReturn.Close();
            next=new SpoonerReturnWindow(this,started,reportLaunchFailure);
            spoonerReturn=next;
            next.Disposed+=(s,e)=>{if(spoonerReturn==next)spoonerReturn=null;};
            if(next.WatchCompanion())return;
            next.Dispose();
        } catch(Win32Exception) {
            if(next!=null)next.Dispose();
            else started.Dispose();
        } catch(InvalidOperationException) {
            if(next!=null)next.Dispose();
            else started.Dispose();
        }
        MessageBox.Show(this,"Spooner Systems opened, but the return button could not be shown. Use Alt+Tab to switch back to Orbit.",
            SpoonerAction,MessageBoxButtons.OK,MessageBoxIcon.Information);
    }

    static Rectangle SpoonerReturnBounds(Rectangle area,Size desired) {
        int width=Math.Min(desired.Width,Math.Max(1,area.Width));
        int height=Math.Min(desired.Height,Math.Max(1,area.Height));
        return new Rectangle(area.Left+(area.Width-width)/2,area.Bottom-height,width,height);
    }

    // Native event subscriptions only while a companion session is tracked.
    // No injection, monitor thread, or interval timer.
    sealed class SpoonerReturnWindow : Form {
        const uint ForegroundEvent=3, LocationEvent=0x800B, MoveEndEvent=0x000B;
        const int ExNoActivate=0x08000000, WmMouseActivate=0x0021, MaNoActivate=3;
        readonly Orbit orbit;
        readonly int companionPid;
        readonly bool reportLaunchFailure;
        readonly Size preferred;
        readonly Font buttonFont;
        readonly WinEventProc callback;
        readonly Stopwatch sessionAge=Stopwatch.StartNew();
        Process companion;
        IntPtr foregroundHook,locationHook,moveEndHook,trackedWindow;
        bool hadWindow,closingControl;

        public SpoonerReturnWindow(Orbit owner,Process started,bool reportLaunchFailure) {
            orbit=owner;
            companion=started;
            companionPid=started.Id;
            this.reportLaunchFailure=reportLaunchFailure;
            callback=OnWindowEvent;
            Owner=owner;
            Text="Orbit Community companion controls";
            AccessibleName=Text;
            StartPosition=FormStartPosition.Manual;
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;
            TopMost=true;
            AutoScaleMode=AutoScaleMode.None;
            BackColor=owner.gold;
            float scale;
            using(var dc=owner.CreateGraphics())scale=dc.DpiX/96f;
            Padding=new Padding(Math.Max(1,(int)Math.Round(scale)));
            preferred=new Size((int)Math.Round(184*scale),(int)Math.Round(34*scale));
            ClientSize=preferred;
            buttonFont=new Font("Segoe UI",9f,FontStyle.Bold);
            var back=new Button {
                Name="SpoonerReturnButton",Text="‹  Return to ORBIT",
                AccessibleName="Return to Orbit",
                AccessibleDescription="Switches to Orbit without closing Spooner Systems.",
                Dock=DockStyle.Fill,Font=buttonFont,BackColor=owner.panel,ForeColor=owner.gold,
                UseVisualStyleBackColor=false,FlatStyle=FlatStyle.Flat,TabIndex=0
            };
            back.FlatAppearance.BorderSize=0;
            back.Click+=(s,e)=>{
                if(orbit.IsDisposed)return;
                if(!orbit.Visible)orbit.Show();
                if(orbit.WindowState==FormWindowState.Minimized)orbit.WindowState=FormWindowState.Normal;
                orbit.Activate();
                SetForegroundWindow(orbit.Handle);
                SyncForeground();
            };
            var dismiss=new Button {
                Name="SpoonerDismissButton",Text="×",AccessibleName="Dismiss the return button",
                Dock=DockStyle.Right,Width=Math.Max(1,(int)Math.Round(32*scale)),
                Font=buttonFont,BackColor=owner.panel,ForeColor=owner.ink,UseVisualStyleBackColor=false,
                FlatStyle=FlatStyle.Flat,TabIndex=1
            };
            dismiss.FlatAppearance.BorderSize=0;
            dismiss.Click+=(s,e)=>Close();
            Controls.Add(back);
            Controls.Add(dismiss);
            AcceptButton=back;
            CancelButton=dismiss;
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get { var p=base.CreateParams;p.ExStyle|=ExNoActivate;return p; }
        }
        protected override void WndProc(ref Message m) {
            if(m.Msg==WmMouseActivate){m.Result=(IntPtr)MaNoActivate;return;}
            base.WndProc(ref m);
        }

        public bool WatchCompanion() {
            // Create the handle without showing: process exit may be reported
            // before Spooner takes focus or creates its first visible window.
            var handle=Handle;
            foregroundHook=SetWinEventHook(ForegroundEvent,ForegroundEvent,IntPtr.Zero,callback,0,0,0);
            locationHook=SetWinEventHook(LocationEvent,LocationEvent,IntPtr.Zero,callback,(uint)companionPid,0,0);
            moveEndHook=SetWinEventHook(MoveEndEvent,MoveEndEvent,IntPtr.Zero,callback,(uint)companionPid,0,0);
            if(foregroundHook==IntPtr.Zero)return false;
            companion.EnableRaisingEvents=true;
            companion.Exited+=OnCompanionExit;
            if(companion.HasExited)OnCompanionExit(companion,EventArgs.Empty);
            else SyncForeground();
            return true;
        }

        void OnWindowEvent(IntPtr hook,uint kind,IntPtr hwnd,int objectId,int childId,uint threadId,uint time) {
            if(closingControl||IsDisposed)return;
            try {
                if(kind==ForegroundEvent || (hwnd!=IntPtr.Zero && hwnd==trackedWindow && objectId==0 && childId==0))
                    SyncForeground();
            } catch(Win32Exception) { Hide(); }
              catch(InvalidOperationException) { }
        }

        void SyncForeground() {
            if(closingControl||IsDisposed)return;
            IntPtr hwnd=GetForegroundWindow();
            uint pid;
            GetWindowThreadProcessId(hwnd,out pid);
            if(hwnd==IntPtr.Zero||pid!=(uint)companionPid||IsIconic(hwnd)||!IsWindowVisible(hwnd)){
                trackedWindow=IntPtr.Zero;
                if(Visible)Hide();
                return;
            }
            hadWindow=true;
            trackedWindow=hwnd;
            NativeRect rect;
            if(DwmGetWindowAttribute(hwnd,9,out rect,Marshal.SizeOf(typeof(NativeRect)))!=0 &&
                !GetWindowRect(hwnd,out rect)){if(Visible)Hide();return;}
            var bounds=Rectangle.Intersect(rect.ToRectangle(),Screen.FromHandle(hwnd).Bounds);
            if(bounds.Width<=0||bounds.Height<=0){if(Visible)Hide();return;}
            var next=SpoonerReturnBounds(bounds,preferred);
            if(next!=Bounds)Bounds=next;
            if(!Visible)Show();
        }

        void OnCompanionExit(object sender,EventArgs e) {
            try {
                BeginInvoke((MethodInvoker)(()=>{
                    if(closingControl||IsDisposed)return;
                    bool failed=false;
                    if(reportLaunchFailure&&!hadWindow&&sessionAge.ElapsedMilliseconds<15000) {
                        try{failed=companion.ExitCode!=0;}catch(InvalidOperationException){}
                    }
                    Close();
                    if(failed&&!orbit.IsDisposed)
                        orbit.RecoverSpoonerLaunch("Spooner Systems exited before opening its window.");
                }));
            } catch(InvalidOperationException) { }
        }

        protected override void Dispose(bool disposing) {
            if(disposing&&!closingControl) {
                closingControl=true;
                if(foregroundHook!=IntPtr.Zero)UnhookWinEvent(foregroundHook);
                if(locationHook!=IntPtr.Zero)UnhookWinEvent(locationHook);
                if(moveEndHook!=IntPtr.Zero)UnhookWinEvent(moveEndHook);
                if(companion!=null){
                    companion.Exited-=OnCompanionExit;
                    companion.Dispose();
                    companion=null;
                }
                base.Dispose(disposing);
                if(buttonFont!=null)buttonFont.Dispose();
                return;
            }
            base.Dispose(disposing);
        }

        public static IntPtr ForegroundWindow(){return GetForegroundWindow();}
        public static void ActivateCompanion(IntPtr window) {
            if(IsIconic(window))ShowWindowAsync(window,9);
            SetForegroundWindow(window);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect {
            public int Left,Top,Right,Bottom;
            public Rectangle ToRectangle(){return Rectangle.FromLTRB(Left,Top,Right,Bottom);}
        }
        delegate void WinEventProc(IntPtr hook,uint kind,IntPtr hwnd,int objectId,int childId,uint threadId,uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEventProc proc,uint processId,uint threadId,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint processId);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rect);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int command);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out NativeRect rect,int bytes);
    }
}
