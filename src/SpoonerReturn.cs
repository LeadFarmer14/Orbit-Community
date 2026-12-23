using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Orbit {
    SpoonerReturnWindow spoonerReturn;

    void ShowSpoonerReturn(Process started,bool reportLaunchFailure=false,IntPtr existingWindow=default(IntPtr),bool passive=false) {
        SpoonerReturnWindow next=null;
        try {
            if(spoonerReturn!=null)spoonerReturn.Close();
            next=new SpoonerReturnWindow(this,started,reportLaunchFailure,existingWindow,passive);
            spoonerReturn=next;
            next.Disposed+=(s,e)=>{if(spoonerReturn==next){spoonerReturn=null;RefreshWork();}};
            if(next.WatchCompanion())return;
            next.Dispose();
        } catch(Win32Exception) {
            if(next!=null)next.Dispose();
            else started.Dispose();
        } catch(InvalidOperationException) {
            if(next!=null)next.Dispose();
            else started.Dispose();
        }
        if(passive){Notify("Spooner Return unavailable. Use Alt+Tab.");return;}
        OrbitDialog.Show(this,"Spooner Systems opened, but the return button could not be shown. Use Alt+Tab to switch back to Orbit.",
            SpoonerAction,MessageBoxButtons.OK,MessageBoxIcon.Information);
    }

    // Conservative reference slot measured on the wide Spooner header:
    // edit controls end at 62%, the optional update bar starts at 72.4%.
    // Always reserve that update area, even when it is not visible.
    // Unknown aspect ratios may reflow the header: do not cover those controls.
    const double SpoonerHeaderLeft=0.620, SpoonerHeaderRight=0.724;
    static Rectangle SpoonerReturnBounds(Rectangle area,Size desired) {
        if(area.Width<=0||area.Height<=0||desired.Width<=0||desired.Height<=0)return Rectangle.Empty;
        double aspect=(double)area.Width/area.Height;
        if(aspect<3.2||aspect>3.9)return Rectangle.Empty;
        double scale=desired.Width/220.0;
        int margin=Math.Max(2,(int)Math.Ceiling(10*scale));
        int left=area.Left+(int)Math.Ceiling(area.Width*SpoonerHeaderLeft)+margin;
        int right=area.Left+(int)Math.Floor(area.Width*SpoonerHeaderRight)-margin;
        int width=Math.Min(desired.Width,right-left);
        // A compact label still needs a usable touch target. If even that
        // cannot fit, restore normal task switching instead of covering Spooner.
        if(width<(int)Math.Ceiling(66*scale))return Rectangle.Empty;
        int rowHeight=(int)Math.Floor(area.Height*0.078);
        int height=Math.Min(desired.Height,rowHeight-2*Math.Max(1,(int)Math.Round(3*scale)));
        if(height<(int)Math.Ceiling(28*scale))return Rectangle.Empty;
        return new Rectangle(left+(right-left-width)/2,area.Top+(rowHeight-height)/2,width,height);
    }

    internal static bool CompactSpoonerReturn(Rectangle placement,Size preferred){
        return placement.Width<preferred.Width||placement.Height<preferred.Height;
    }
    internal static bool SpoonerReturnFits(Rectangle screen,Rectangle placement){
        return !placement.IsEmpty&&screen.Contains(placement);
    }

    internal static bool OwnsTaskSwitchPresentation(bool ownerVisible,bool companionVisible,bool sameDisplay){
        return ownerVisible&&companionVisible&&sameDisplay;
    }

    internal static bool ShouldFinishPresentation(bool presented,bool foregroundChanged,bool ownerIsForeground){
        return presented&&foregroundChanged&&ownerIsForeground;
    }

    // Do not change ShowInTaskbar (WinForms can recreate the handle), hide the
    // owner, or use keyboard hooks. Only the two task-switch style bits change.
    internal sealed class TaskSwitchPresentation {
        const int ExStyle=-20,ExToolWindow=0x80,ExAppWindow=0x40000;
        const int SwitchBits=ExToolWindow|ExAppWindow;
        readonly Form owner;
        IntPtr window;
        int priorBits;

        internal TaskSwitchPresentation(Form owner){this.owner=owner;}
        internal static int SwitchStyle(int existing,bool exclude,int originalBits){
            return (existing&~SwitchBits)|(exclude?ExToolWindow:originalBits&SwitchBits);
        }
        internal static int ReadStyle(IntPtr hwnd){return GetWindowLong(hwnd,ExStyle);}

        internal bool SetPresented(bool exclude){
            bool changed=false;
            var handle=owner.IsHandleCreated?owner.Handle:IntPtr.Zero;
            if(window!=IntPtr.Zero&&(window!=handle||!exclude)){
                if(window==handle){
                    WriteStyle(window,SwitchStyle(ReadStyle(window),false,priorBits));
                    changed=true;
                }
                window=IntPtr.Zero;
            }
            if(!exclude||handle==IntPtr.Zero||handle==window)return changed;
            int style=ReadStyle(handle);
            priorBits=style&SwitchBits;
            WriteStyle(handle,SwitchStyle(style,true,priorBits));
            window=handle;
            return true;
        }

        static void WriteStyle(IntPtr hwnd,int style){
            if(ReadStyle(hwnd)==style)return;
            SetWindowLong(hwnd,ExStyle,style);
            const uint NoSize=1,NoMove=2,NoZOrder=4,NoActivate=0x10,FrameChanged=0x20,NoOwnerZOrder=0x200;
            SetWindowPos(hwnd,IntPtr.Zero,0,0,0,0,NoSize|NoMove|NoZOrder|NoActivate|FrameChanged|NoOwnerZOrder);
        }
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetWindowLong(IntPtr hwnd,int index,int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    }

    // Native event subscriptions only while a companion session is tracked.
    // No injection, monitor thread, or interval timer.
    sealed class SpoonerReturnWindow : Form {
        const uint ForegroundEvent=3, LocationEvent=0x800B, MoveEndEvent=0x000B, ShowEvent=0x8002, HideEvent=0x8003;
        const int ExNoActivate=0x08000000, WmMouseActivate=0x0021, MaNoActivate=3;
        readonly Orbit orbit;
        readonly int companionPid;
        readonly bool reportLaunchFailure,passiveStart;
        Size preferred;
        Font buttonFont;
        readonly Button back,dismiss;
        float uiScale;
        bool compact;
        readonly WinEventProc callback;
        readonly Stopwatch sessionAge=Stopwatch.StartNew();
        readonly TaskSwitchPresentation taskSwitch;
        bool presented;
        readonly Timer startupTimer;
        readonly IntPtr explicitWindow;
        IntPtr lastForeground;
        Process companion;
        IntPtr foregroundHook,locationHook,moveEndHook,visibilityHook,trackedWindow;
        bool permitPassive=true;
        bool hadWindow,closingControl,fallbackNoted;

        public SpoonerReturnWindow(Orbit owner,Process started,bool reportLaunchFailure,IntPtr existingWindow,bool passive) {
            orbit=owner;
            taskSwitch=new TaskSwitchPresentation(owner);
            companion=started;
            companionPid=started.Id;
            this.reportLaunchFailure=reportLaunchFailure;
            passiveStart=passive;
            callback=OnWindowEvent;
            lastForeground=GetForegroundWindow();
            explicitWindow=existingWindow;
            startupTimer=new Timer{Interval=100};
            startupTimer.Tick+=(s,e)=>{
                if(permitPassive&&!Visible){
                    if(explicitWindow!=IntPtr.Zero&&sessionAge.ElapsedMilliseconds<1800)
                        ActivateCompanion(explicitWindow,companionPid,passiveStart);
                    else if(passiveStart&&explicitWindow==IntPtr.Zero&&sessionAge.ElapsedMilliseconds<8000){
                        var first=FindCompanionWindow(companionPid,true);
                        if(first!=IntPtr.Zero)ActivateCompanion(first,companionPid,true);
                    }
                }
                SyncForeground();
                if(Visible||!permitPassive||(explicitWindow!=IntPtr.Zero?sessionAge.ElapsedMilliseconds>=1800:
                    trackedWindow!=IntPtr.Zero||sessionAge.ElapsedMilliseconds>=8000))startupTimer.Stop();
            };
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
            uiScale=scale;
            Padding=new Padding(Math.Max(1,(int)Math.Round(scale)));
            preferred=PreferredReturnSize(scale);
            ClientSize=preferred;
            buttonFont=ReturnFont(scale,false);
            back=new Button {
                Name="SpoonerReturnButton",Text="‹  RETURN TO ORBIT",
                AccessibleName="Return to Orbit",
                AccessibleDescription="Switches to Orbit without closing Spooner Systems.",
                Dock=DockStyle.Fill,Font=buttonFont,BackColor=Color.FromArgb(213,177,79),ForeColor=Color.FromArgb(13,18,25),
                UseVisualStyleBackColor=false,FlatStyle=FlatStyle.Flat,TabIndex=0
            };
            back.FlatAppearance.BorderSize=0;
            back.FlatAppearance.MouseOverBackColor=Color.FromArgb(239,204,111);
            back.FlatAppearance.MouseDownBackColor=Color.FromArgb(186,149,56);
            back.Click+=(s,e)=>ReturnToOrbit(true);
            dismiss=new Button {
                Name="SpoonerDismissButton",Text="×",AccessibleName="Dismiss the return button",
                Dock=DockStyle.Right,Width=Math.Max(1,(int)Math.Round(30*scale)),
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

        static Size PreferredReturnSize(float scale){
            return new Size((int)Math.Round(220*scale),(int)Math.Round(42*scale));
        }
        static Font ReturnFont(float scale,bool small){
            return new Font("Segoe UI",(small?13f:16f)*scale,FontStyle.Bold,GraphicsUnit.Pixel);
        }
        float CompanionScale(IntPtr window){
            try {
                uint dpi=GetDpiForWindow(window);
                if(dpi>=96&&dpi<=384)return dpi/96f;
            }catch(EntryPointNotFoundException){}
            return uiScale;
        }
        internal void UpdateReturnAppearance(float scale,Rectangle placement){
            var desired=PreferredReturnSize(scale);
            bool small=CompactSpoonerReturn(placement,desired);
            if(uiScale==scale&&compact==small)return;
            var prior=buttonFont;
            uiScale=scale;compact=small;preferred=desired;
            buttonFont=ReturnFont(scale,small);
            back.Font=dismiss.Font=buttonFont;
            back.Text=small?"‹ ORBIT":"‹  RETURN TO ORBIT";
            dismiss.Width=Math.Max(1,(int)Math.Round(30*scale));
            dismiss.Visible=!small;
            Padding=new Padding(Math.Max(1,(int)Math.Round(scale)));
            prior.Dispose();
        }

        public bool IsPresented {get{return presented;}}
        public void ReturnWithoutActivation(){
            if(!orbit.IsDisposed&&orbit.Visible&&orbit.WindowState!=FormWindowState.Minimized)ReturnToOrbit(false);
        }

        void ReturnToOrbit(bool activate){
            if(orbit.IsDisposed)return;
            permitPassive=false;
            presented=false;
            startupTimer.Stop();
            Hide();
            taskSwitch.SetPresented(false);
            // Explicit Return (or explicit Orbit activation) ends this view,
            // but keeps the companion process running.
            if(OwnsWindow(trackedWindow,companionPid))ShowWindowAsync(trackedWindow,7); // SW_SHOWMINNOACTIVE
            if(!orbit.Visible)orbit.Show();
            if(orbit.WindowState==FormWindowState.Minimized)orbit.WindowState=FormWindowState.Normal;
            orbit.RestoreSelectedDisplay();
            orbit.SyncFullscreenTaskbar(true);
            if(activate){
                orbit.Activate();
                SetForegroundWindow(orbit.Handle);
            }
            Close();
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
            visibilityHook=SetWinEventHook(ShowEvent,HideEvent,IntPtr.Zero,callback,(uint)companionPid,0,0);
            if(foregroundHook==IntPtr.Zero)return false;
            companion.EnableRaisingEvents=true;
            companion.Exited+=OnCompanionExit;
            if(companion.HasExited)OnCompanionExit(companion,EventArgs.Empty);
            else {
                if(explicitWindow!=IntPtr.Zero)ActivateCompanion(explicitWindow,companionPid,passiveStart);
                SyncForeground();
                if(!Visible&&(explicitWindow!=IntPtr.Zero||trackedWindow==IntPtr.Zero))startupTimer.Start();
            }
            return true;
        }

        void OnWindowEvent(IntPtr hook,uint kind,IntPtr hwnd,int objectId,int childId,uint threadId,uint time) {
            if(closingControl||IsDisposed)return;
            try {
                if(kind==ForegroundEvent){
                    uint pid;
                    GetWindowThreadProcessId(hwnd,out pid);
                    if(ShouldFinishPresentation(presented,hwnd!=lastForeground,
                        orbit.IsHandleCreated&&hwnd==orbit.Handle)){
                        ReturnToOrbit(false);
                        return;
                    }
                    if(pid==(uint)companionPid)permitPassive=true;
                    else if(hwnd!=lastForeground)permitPassive=false;
                    lastForeground=hwnd;
                    SyncForeground();
                }else if(hwnd!=IntPtr.Zero&&objectId==0&&childId==0&&
                    (hwnd==trackedWindow||kind==ShowEvent||trackedWindow==IntPtr.Zero))
                    SyncForeground();
            } catch(Win32Exception) { Hide(); }
              catch(InvalidOperationException) { }
        }

        void SyncForeground() {
            if(closingControl||IsDisposed)return;
            IntPtr hwnd=GetForegroundWindow();
            uint pid;
            GetWindowThreadProcessId(hwnd,out pid);

            var candidate=pid==(uint)companionPid&&IsMainSize(hwnd,false)?hwnd:
                OwnsWindow(explicitWindow,companionPid)&&IsMainSize(explicitWindow,false)?explicitWindow:
                OwnsWindow(trackedWindow,companionPid)&&IsMainSize(trackedWindow,false)?trackedWindow:FindCompanionWindow(companionPid,false);
            trackedWindow=candidate;
            if(candidate!=IntPtr.Zero)hadWindow=true;
            NativeRect rect;
            var screen=candidate==IntPtr.Zero?null:Screen.FromHandle(candidate);
            var bounds=screen!=null&&Frame(candidate,out rect)?
                Rectangle.Intersect(rect.ToRectangle(),screen.Bounds):Rectangle.Empty;
            bool ownerVisible=orbit.Visible&&orbit.WindowState!=FormWindowState.Minimized;
            bool companionVisible=bounds.Width>0&&bounds.Height>0;
            bool sameDisplay=ownerVisible&&companionVisible&&screen.Bounds==Screen.FromHandle(orbit.Handle).Bounds;
            // A different foreground app or transient cover (such as Alt+Tab's
            // picker) does not end the companion session or restore Orbit to Alt+Tab.
            var scale=CompanionScale(candidate);
            Rectangle client;
            var next=companionVisible&&ClientFrame(candidate,out client)?SpoonerReturnBounds(client,PreferredReturnSize(scale)):Rectangle.Empty;
            bool placementAvailable=companionVisible&&SpoonerReturnFits(screen.Bounds,next);
            if(taskSwitch.SetPresented(OwnsTaskSwitchPresentation(ownerVisible,companionVisible&&placementAvailable,sameDisplay)))
                orbit.SyncFullscreenTaskbar(true);
            if(!companionVisible){
                bool hadPresentation=presented;
                presented=false;
                if(Visible)Hide();
                if(hadPresentation)orbit.RefreshWork();
                return;
            }
            if(!placementAvailable){
                // No verified header slot at this size. Keep ORBIT available in
                // Alt+Tab; an explicit switch back still ends presentation.
                if(Visible)Hide();
                if(ownerVisible&&pid==(uint)companionPid){
                    if(!presented){presented=true;orbit.RefreshWork();}
                    if(!fallbackNoted){fallbackNoted=true;orbit.Notify("No clear Spooner header space. Use Alt+Tab to return to Orbit.");}
                }
                return;
            }
            UpdateReturnAppearance(scale,next);
            // Keyboard focus can belong to a game on an entirely different monitor.
            if(!ownerVisible||
                (pid!=(uint)companionPid&&!ReturnAreaVisible(candidate,next,Handle))){
                if(Visible)Hide();
                return;
            }
            if(next!=Bounds)Bounds=next;
            if(!Visible)Show();
            if(!presented){presented=true;orbit.RefreshWork();}
        }

        void OnCompanionExit(object sender,EventArgs e) {
            try {
                BeginInvoke((MethodInvoker)(()=>{
                    if(closingControl||IsDisposed)return;
                    bool failed=false;
                    if((reportLaunchFailure||passiveStart)&&!hadWindow&&sessionAge.ElapsedMilliseconds<15000) {
                        try{failed=companion.ExitCode!=0;}catch(InvalidOperationException){}
                    }
                    Close();
                    if(failed&&!orbit.IsDisposed){
                        if(passiveStart)orbit.Notify("Spooner exited before opening.");
                        else orbit.RecoverSpoonerLaunch("Spooner Systems exited before opening its window.");
                    }
                }));
            } catch(InvalidOperationException) { }
        }

        protected override void Dispose(bool disposing) {
            if(disposing&&!closingControl) {
                closingControl=true;
                if(taskSwitch.SetPresented(false))orbit.SyncFullscreenTaskbar(true);
                if(foregroundHook!=IntPtr.Zero)UnhookWinEvent(foregroundHook);
                if(locationHook!=IntPtr.Zero)UnhookWinEvent(locationHook);
                if(moveEndHook!=IntPtr.Zero)UnhookWinEvent(moveEndHook);
                if(visibilityHook!=IntPtr.Zero)UnhookWinEvent(visibilityHook);
                startupTimer.Dispose();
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

        public static bool ActivateCompanion(IntPtr window,int processId,bool keepForeground=false) {
            if(!OwnsWindow(window,processId))return false;
            bool passive=keepForeground||IsNonActivating(window);
            ShowWindowAsync(window,keepForeground?4:IsIconic(window)?9:8);
            if(passive){
                var wasTopMost=(GetWindowLong(window,-20)&8)!=0;
                uint flags=0x4053; // ASYNCWINDOWPOS | SHOWWINDOW | NOACTIVATE | NOMOVE | NOSIZE
                SetWindowPos(window,new IntPtr(-1),0,0,0,0,flags);
                if(!wasTopMost&&OwnsWindow(window,processId))
                    SetWindowPos(window,new IntPtr(-2),0,0,0,0,flags);
            }else SetForegroundWindow(window);
            return true;
        }
        static bool OwnsWindow(IntPtr hwnd,int processId){
            uint pid;
            return hwnd!=IntPtr.Zero&&GetWindowThreadProcessId(hwnd,out pid)!=0&&pid==(uint)processId;
        }
        static bool Frame(IntPtr hwnd,out NativeRect rect){
            rect=new NativeRect();
            return hwnd!=IntPtr.Zero&&(DwmGetWindowAttribute(hwnd,9,out rect,Marshal.SizeOf(typeof(NativeRect)))==0||
                GetWindowRect(hwnd,out rect));
        }
        static bool ClientFrame(IntPtr hwnd,out Rectangle bounds){
            bounds=Rectangle.Empty;
            NativeRect rect;
            var origin=new Point();
            if(hwnd==IntPtr.Zero||!GetClientRect(hwnd,out rect)||!ClientToScreen(hwnd,ref origin))return false;
            bounds=new Rectangle(origin,rect.ToRectangle().Size);
            return bounds.Width>0&&bounds.Height>0;
        }
        static bool IsNonActivating(IntPtr hwnd){return (GetWindowLong(hwnd,-20)&ExNoActivate)!=0;}
        public void RecheckVisibility(){
            if(closingControl||IsDisposed)return;
            try{SyncForeground();}
            catch(Win32Exception){Hide();}
            catch(InvalidOperationException){}
        }
        internal static bool ReturnAreaVisible(IntPtr candidate,Rectangle area,IntPtr overlay){
            bool found=false;
            // Walk front to back, ignoring our own overlay and click-through windows.
            EnumWindows((h,p)=>{
                if(h==candidate){found=true;return false;}
                if(h==overlay||!IsWindowVisible(h)||IsIconic(h)||(GetWindowLong(h,-20)&0x20)!=0)return true;
                NativeRect rect;
                if(!Frame(h,out rect)||!area.IntersectsWith(rect.ToRectangle()))return true;
                int cloaked;
                return DwmGetWindowAttribute(h,14,out cloaked,sizeof(int))==0&&cloaked!=0;
            },IntPtr.Zero);
            return found;
        }
        static bool IsMainSize(IntPtr hwnd,bool allowMinimized){
            if(hwnd==IntPtr.Zero||(!IsWindowVisible(hwnd)&&(!allowMinimized||!IsNonActivating(hwnd)))||(!allowMinimized&&IsIconic(hwnd)))return false;
            var rect=WindowCandidateBounds(hwnd);
            int cloaked;
            if(!IsIconic(hwnd)&&DwmGetWindowAttribute(hwnd,14,out cloaked,sizeof(int))==0&&cloaked!=0)return false;
            return rect.Width>=360&&rect.Height>=180;
        }
        static Rectangle WindowCandidateBounds(IntPtr hwnd){
            if(IsIconic(hwnd)){
                var placement=new WindowPlacement{Length=Marshal.SizeOf(typeof(WindowPlacement))};
                if(GetWindowPlacement(hwnd,ref placement))return placement.Normal.ToRectangle();
            }
            NativeRect rect;
            return Frame(hwnd,out rect)?rect.ToRectangle():Rectangle.Empty;
        }
        public static IntPtr FindCompanionWindow(int processId,bool allowMinimized){
            IntPtr best=IntPtr.Zero;long bestScore=0;
            EnumWindows((window,p)=>{
                uint pid;GetWindowThreadProcessId(window,out pid);
                if(pid!=(uint)processId||!IsMainSize(window,allowMinimized))return true;
                var frame=WindowCandidateBounds(window);
                long score=(long)frame.Width*frame.Height;
                if(!IsIconic(window))score+=1L<<40;
                if(score>bestScore){best=window;bestScore=score;}
                return true;
            },IntPtr.Zero);
            return best;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct WindowPlacement {
            public int Length,Flags,ShowCommand;
            public Point Minimum,Maximum;
            public NativeRect Normal;
        }
        delegate bool EnumWindowProc(IntPtr hwnd,IntPtr lParam);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowProc proc,IntPtr param);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr hwnd,ref WindowPlacement placement);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out int value,int bytes);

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
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out NativeRect rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd,ref Point point);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int command);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out NativeRect rect,int bytes);
    }
}
