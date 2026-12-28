using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Orbit {
    SpoonerReturnWindow spoonerReturn;

    void ShowSpoonerReturn(Process started,bool reportLaunchFailure=false,IntPtr existingWindow=default(IntPtr),bool passive=false) {
        SpoonerReturnWindow next=null;
        try {
            // A repeated tab click must reuse the live exact-process watcher,
            // not restore/reapply task-switch styles during the handoff.
            if(spoonerReturn!=null&&spoonerReturn.MatchesCompanion(started.Id)){
                spoonerReturn.RequestHandoff(existingWindow,passive);started.Dispose();return;
            }
            if(spoonerReturn!=null)spoonerReturn.Close();
            next=new SpoonerReturnWindow(this,started,reportLaunchFailure,existingWindow,passive);
            spoonerReturn=next;
            next.Disposed+=(s,e)=>{if(spoonerReturn==next){spoonerReturn=null;if(!IsDisposed&&!closing)RefreshWork();}};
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

    // Starting position on the newer wide companion header. This is only
    // a default; Spooner layouts can change. Users can move and resize it.
    // Unknown aspect ratios may reflow the header: do not cover those controls.
    const double SpoonerHeaderLeft=0.718, SpoonerHeaderRight=0.823;
    static Rectangle SpoonerReturnBounds(Rectangle area,Size desired) {
        if(area.Width<=0||area.Height<=0||desired.Width<=0||desired.Height<=0)return Rectangle.Empty;
        double aspect=(double)area.Width/area.Height;
        if(aspect<3.2||aspect>3.9)return Rectangle.Empty;
        double scale=desired.Width/240.0;
        int margin=Math.Max(2,(int)Math.Ceiling(10*scale));
        int left=area.Left+(int)Math.Ceiling(area.Width*SpoonerHeaderLeft)+margin;
        int right=area.Left+(int)Math.Floor(area.Width*SpoonerHeaderRight)-margin;
        int width=Math.Min(desired.Width,right-left);
        // A compact label still needs a usable touch target. If even that
        // cannot fit, restore normal task switching instead of covering Spooner.
        if(width<(int)Math.Ceiling(176*scale))return Rectangle.Empty;
        int rowHeight=(int)Math.Floor(area.Height*0.078);
        int height=Math.Min(desired.Height,rowHeight-2*Math.Max(1,(int)Math.Round(3*scale)));
        if(height<(int)Math.Ceiling(32*scale))return Rectangle.Empty;
        return new Rectangle(left+(right-left-width)/2,area.Top+(rowHeight-height)/2,width,height);
    }

    // Keep the measured wide-header slot when it fits. A different aspect,
    // DPI or clipped window must still expose a movable compact control in
    // the visible client area rather than hiding the only way to adjust it.
    internal static float SpoonerReturnScale(Rectangle surface,float requested){
        if(float.IsNaN(requested)||float.IsInfinity(requested)||requested<=0)requested=1f;
        if(surface.Width<=0||surface.Height<=0)return requested;
        double limit=Math.Min(surface.Width/176.0,surface.Height/32.0);
        if(requested<=limit)return requested;
        return (float)Math.Max(1,Math.Floor(limit*4)/4);
    }
    internal static Rectangle ResolveSpoonerReturnPlacement(Rectangle client,Rectangle surface,float scale,SpoonerPlacement saved){
        if(surface.Width<=0||surface.Height<=0)return Rectangle.Empty;
        scale=SpoonerReturnScale(surface,scale);
        if(saved!=null){
            var position=saved.Resolve(surface,scale);
            if(SpoonerReturnFits(surface,position))return position;
        }
        var preferred=new Size((int)Math.Round(240*scale),(int)Math.Round(42*scale));
        var header=SpoonerReturnBounds(client,preferred);
        if(SpoonerReturnFits(surface,header))return header;
        // Compact fallback starts at the lower-right edge, rather than on
        // unverified header controls, and can be moved/resized immediately.
        int margin=Math.Max(2,(int)Math.Round(8*scale));
        var proposed=new Rectangle(surface.Right-margin-(int)Math.Round(200*scale),
            surface.Bottom-margin-preferred.Height,(int)Math.Round(200*scale),preferred.Height);
        return ClampSpoonerPlacement(surface,proposed,scale);
    }

    internal static bool CompactSpoonerReturn(Rectangle placement,Size preferred){
        return placement.Width<preferred.Width||placement.Height<preferred.Height;
    }
    internal static bool SpoonerReturnFits(Rectangle screen,Rectangle placement){
        return !placement.IsEmpty&&screen.Contains(placement);
    }

    // The saved rectangle is relative to the visible companion client area,
    // not the desktop origin. Bounds stay finite and usable across DPI/monitor
    // or companion-window changes. Deliberate manual positions are user-owned.
    internal sealed class SpoonerPlacement {
        internal readonly double X,Y,W,H;
        internal SpoonerPlacement(double x,double y,double w,double h){X=x;Y=y;W=w;H=h;}
        static bool Unit(double value){return !double.IsNaN(value)&&!double.IsInfinity(value)&&value>=0&&value<=1;}
        internal bool Valid {get{return Unit(X)&&Unit(Y)&&Unit(W)&&Unit(H)&&W>0&&H>0&&X+W<=1.000001&&Y+H<=1.000001;}}
        internal static SpoonerPlacement Capture(Rectangle area,Rectangle rect){
            if(area.Width<=0||area.Height<=0||rect.Width<=0||rect.Height<=0||!area.Contains(rect))return null;
            return new SpoonerPlacement((double)(rect.Left-area.Left)/area.Width,(double)(rect.Top-area.Top)/area.Height,
                (double)rect.Width/area.Width,(double)rect.Height/area.Height);
        }
        internal Rectangle Resolve(Rectangle area,float scale){
            if(!Valid||area.Width<=0||area.Height<=0)return Rectangle.Empty;
            return ClampSpoonerPlacement(area,new Rectangle(area.Left+(int)Math.Round(X*area.Width),
                area.Top+(int)Math.Round(Y*area.Height),(int)Math.Round(W*area.Width),(int)Math.Round(H*area.Height)),scale);
        }
    }
    internal static Rectangle ClampSpoonerPlacement(Rectangle area,Rectangle proposed,float scale){
        if(area.Width<=0||area.Height<=0||float.IsNaN(scale)||float.IsInfinity(scale)||scale<=0)return Rectangle.Empty;
        int minW=(int)Math.Ceiling(176*scale),minH=(int)Math.Ceiling(32*scale);
        if(area.Width<minW||area.Height<minH)return Rectangle.Empty;
        int maxW=Math.Min(area.Width,(int)Math.Ceiling(640*scale)),maxH=Math.Min(area.Height,(int)Math.Ceiling(160*scale));
        int w=Math.Max(minW,Math.Min(maxW,proposed.Width)),h=Math.Max(minH,Math.Min(maxH,proposed.Height));
        int x=Math.Max(area.Left,Math.Min(area.Right-w,proposed.Left)),y=Math.Max(area.Top,Math.Min(area.Bottom-h,proposed.Top));
        return new Rectangle(x,y,w,h);
    }
    internal static Rectangle SpoonerGestureBounds(Rectangle area,Rectangle initial,Point start,Point current,float scale,bool resize){
        int dx=(int)Math.Max(-1000000,Math.Min(1000000,(long)current.X-start.X));
        int dy=(int)Math.Max(-1000000,Math.Min(1000000,(long)current.Y-start.Y));
        if(!resize)return ClampSpoonerPlacement(area,new Rectangle(initial.Left+dx,initial.Top+dy,initial.Width,initial.Height),scale);
        // Resize is anchored at top-left. Never migrate the origin because a
        // finger moved beyond the available bottom/right boundary.
        int width=Math.Min(area.Right-initial.Left,initial.Width+dx),height=Math.Min(area.Bottom-initial.Top,initial.Height+dy);
        return ClampSpoonerPlacement(area,new Rectangle(initial.Location,new Size(width,height)),scale);
    }
    internal sealed class SpoonerPlacementStore {
        const int MaxEntries=16,MaxBytes=16384;
        readonly string path;
        readonly Dictionary<string,SpoonerPlacement> values=new Dictionary<string,SpoonerPlacement>(StringComparer.Ordinal);
        internal SpoonerPlacementStore(string path){
            this.path=path;
            try{
                if(!File.Exists(path)||new FileInfo(path).Length>MaxBytes)return;
                foreach(var line in File.ReadAllLines(path)){
                    var fields=line.Split('|');
                    if(fields.Length!=5)continue;
                    string key;
                    try{key=Encoding.UTF8.GetString(Convert.FromBase64String(fields[0]));}catch(FormatException){continue;}
                    if(key.Length==0||key.Length>128||values.Count>=MaxEntries&&!values.ContainsKey(key))continue;
                    double x,y,w,h;
                    if(!double.TryParse(fields[1],NumberStyles.Float,CultureInfo.InvariantCulture,out x)||
                       !double.TryParse(fields[2],NumberStyles.Float,CultureInfo.InvariantCulture,out y)||
                       !double.TryParse(fields[3],NumberStyles.Float,CultureInfo.InvariantCulture,out w)||
                       !double.TryParse(fields[4],NumberStyles.Float,CultureInfo.InvariantCulture,out h))continue;
                    var saved=new SpoonerPlacement(x,y,w,h);if(saved.Valid)values[key]=saved;
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        internal SpoonerPlacement Find(string key){SpoonerPlacement value;return key!=null&&values.TryGetValue(key,out value)?value:null;}
        internal bool Set(string key,SpoonerPlacement value){
            if(string.IsNullOrEmpty(key)||key.Length>128)return false;
            if(value==null)values.Remove(key);
            else {
                if(!value.Valid)return false;
                if(values.Count>=MaxEntries&&!values.ContainsKey(key))return false;
                values[key]=value;
            }
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var lines=new List<string>();
                foreach(var item in values){
                    var v=item.Value;
                    lines.Add(Convert.ToBase64String(Encoding.UTF8.GetBytes(item.Key))+"|"+
                        v.X.ToString("R",CultureInfo.InvariantCulture)+"|"+v.Y.ToString("R",CultureInfo.InvariantCulture)+"|"+
                        v.W.ToString("R",CultureInfo.InvariantCulture)+"|"+v.H.ToString("R",CultureInfo.InvariantCulture));
                }
                File.WriteAllLines(temp,lines);
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
                return true;
            }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
            finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
    }

    internal static bool OwnsTaskSwitchPresentation(bool ownerVisible,bool companionVisible,bool sameDisplay){
        return ownerVisible&&companionVisible&&sameDisplay;
    }

    internal static bool ShouldFinishPresentation(bool presented,bool foregroundChanged,bool ownerIsForeground){
        return presented&&foregroundChanged&&ownerIsForeground;
    }

    internal static bool ShouldShowSpoonerReturn(bool placementAvailable,bool sameDisplay,bool orbitForeground,bool areaVisible,bool visualHandoff=false){
        return placementAvailable&&areaVisible&&(!(sameDisplay&&orbitForeground)||visualHandoff);
    }

    // One explicit handoff, bounded to eight seconds. Actual foreground
    // state (not a delayed WinEvent's HWND) controls whether retries are safe.
    internal sealed class SpoonerHandoff {
        internal const int Deadline=8000;
        internal bool Pending {get;private set;}
        internal bool Visual {get;private set;}
        bool expired;
        IntPtr origin;
        long start;
        internal void Begin(IntPtr foreground,long now){origin=foreground;start=now;Pending=true;Visual=true;expired=false;}
        internal bool MayRetry(IntPtr current,bool owner,bool companion,long now){
            if(!Pending)return false;
            if(now-start>=Deadline){expired=true;Cancel();return false;}
            if(current!=origin&&!owner&&!companion){Cancel();return false;}
            return true;
        }
        internal void ObserveForeground(bool changed,bool companion){
            // Once presented, a real return to ORBIT or another app is not a
            // reason to steal focus, even if a companion is still topmost.
            if(!Pending&&changed&&!companion)Visual=false;
        }
        // Deck's nonactivating header can leave a game on another monitor
        // as the initiating foreground. A requested relative visual handoff
        // is safe only while that exact foreground (or our owner) remains.
        internal bool MayPlaceRelative(IntPtr current,bool owner,bool companion,bool otherDisplay,long now){
            return !companion&&MayRetry(current,owner,companion,now)&&(owner||(current==origin&&otherDisplay));
        }
        internal int RetryInterval(long now){return now-start<750?50:250;}
        internal void Complete(){Pending=false;}
        internal void Cancel(){Pending=false;Visual=false;}
        internal bool TakeTimeout(){bool result=expired;expired=false;return result;}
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

    // Only dedicated grips capture a move/resize gesture. The Return button
    // remains a normal click target. Direct touch consumes its pointer sequence
    // so a promoted mouse click cannot start or finish the same drag twice.
    sealed class SpoonerGrip : Label {
        readonly Func<Point,bool> begin;
        readonly Action<Point> update;
        readonly Action<bool> finish;
        bool mouse;
        uint pointer;
        bool directSeen;
        int directTick;
        internal SpoonerGrip(string text,string name,Cursor cursor,Func<Point,bool> start,Action<Point> move,Action<bool> end){
            Text=text;AccessibleName=name;AccessibleDescription=name;AccessibleRole=AccessibleRole.Grip;
            TextAlign=ContentAlignment.MiddleCenter;Cursor=cursor;begin=start;update=move;finish=end;
        }
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button==MouseButtons.Left&&pointer==0&&!mouse&&begin(PointToScreen(e.Location))){mouse=true;Capture=true;}
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e){if(mouse)update(PointToScreen(e.Location));base.OnMouseMove(e);}
        protected override void OnMouseUp(MouseEventArgs e){
            if(mouse&&e.Button==MouseButtons.Left){update(PointToScreen(e.Location));mouse=false;Capture=false;finish(true);}
            base.OnMouseUp(e);
        }
        protected override void OnMouseCaptureChanged(EventArgs e){
            if(mouse&&!Capture){mouse=false;finish(false);}
            base.OnMouseCaptureChanged(e);
        }
        protected override void WndProc(ref Message m){
            int msg=m.Msg;
            if(msg==0x0021||msg==WmPointerActivate){m.Result=(IntPtr)3;return;}
            if(msg==WmPointerDown||msg==WmPointerUpdate||msg==WmPointerUp||msg==WmPointerCaptureChanged){
                uint wp=unchecked((uint)m.WParam.ToInt64()),id=wp&0xffffU,type;
                if((pointer!=0&&pointer==id)||(GetDeckPointerType(id,out type)&&type==PtTouch)){
                    directSeen=true;directTick=Environment.TickCount;m.Result=IntPtr.Zero;
                    Point point=PointerScreenPoint(m.LParam.ToInt64());
                    if(msg==WmPointerDown){if(pointer==0&&!mouse&&begin(point))pointer=id;}
                    else if(id==pointer&&pointer!=0){
                        bool canceled=(wp>>16&PointerCanceled)!=0||msg==WmPointerCaptureChanged;
                        if(msg==WmPointerUpdate&&!canceled)update(point);
                        else {bool commit=msg==WmPointerUp&&!canceled;if(commit)update(point);pointer=0;finish(commit);}
                    }
                    return;
                }
            }
            if((msg==WmLeftDownTouch||msg==WmLeftUpTouch||msg==WmMouseMoveTouch||msg==WmLeftDoubleTouch)&&
                directSeen&&unchecked((uint)(Environment.TickCount-directTick))<400&&TouchPromotedMouse(DeckMouseOrigin().ToInt64())){
                m.Result=IntPtr.Zero;return;
            }
            base.WndProc(ref m);
        }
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
        readonly Button back,dismiss,reset;
        readonly SpoonerGrip moveGrip,resizeGrip;
        readonly ToolTip tips;
        readonly SpoonerPlacementStore placements;
        Rectangle placementArea,gestureInitial;
        string placementKey;
        float placementScale;
        bool gestureActive,gestureResize;
        Point gestureStart;
        IntPtr gestureForeground,gestureWindow;
        int appearanceSize;
        float uiScale;
        bool compact;
        readonly WinEventProc callback;
        readonly Stopwatch sessionAge=Stopwatch.StartNew();
        readonly TaskSwitchPresentation taskSwitch;
        bool presented;
        readonly Timer startupTimer;
        IntPtr explicitWindow;
        IntPtr lastForeground;
        readonly SpoonerHandoff handoff=new SpoonerHandoff();
        bool handoffPassive;
        Process companion;
        IntPtr foregroundHook,locationHook,moveEndHook,visibilityHook,trackedWindow;
        bool hadWindow,closingControl,fallbackNoted;

        public SpoonerReturnWindow(Orbit owner,Process started,bool reportLaunchFailure,IntPtr existingWindow,bool passive) {
            orbit=owner;
            placements=new SpoonerPlacementStore(Path.Combine(Path.GetDirectoryName(owner.config),"spooner-return-placement.txt"));
            tips=new ToolTip();
            taskSwitch=new TaskSwitchPresentation(owner);
            companion=started;
            companionPid=started.Id;
            this.reportLaunchFailure=reportLaunchFailure;
            passiveStart=passive;
            callback=OnWindowEvent;
            lastForeground=GetForegroundWindow();
            explicitWindow=existingWindow;
            handoffPassive=passiveStart;
            startupTimer=new Timer{Interval=50};
            startupTimer.Tick+=(s,e)=>{
                try{AdvanceHandoff();}
                catch(Win32Exception){handoff.Cancel();startupTimer.Stop();RestoreUnavailableControl();}
                catch(InvalidOperationException){handoff.Cancel();startupTimer.Stop();RestoreUnavailableControl();}
            };
            // Windows hides owned tool windows when Orbit is minimized.
            // Keep it independent but scoped to the owner's lifetime.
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
            appearanceSize=(int)Math.Round(14*scale);
            buttonFont=new Font("Segoe UI",appearanceSize,FontStyle.Bold,GraphicsUnit.Pixel);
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
            reset=new Button {Name="SpoonerResetPlacementButton",Text="↺",AccessibleName="Reset return button placement",
                Dock=DockStyle.Right,Font=buttonFont,BackColor=owner.panel,ForeColor=owner.ink,UseVisualStyleBackColor=false,FlatStyle=FlatStyle.Flat};
            reset.FlatAppearance.BorderSize=0;
            reset.Click+=(s,e)=>ResetPlacement();
            moveGrip=new SpoonerGrip("↔","Drag to move return button",Cursors.SizeAll,p=>BeginGesture(p,false),MoveGesture,EndGesture);
            resizeGrip=new SpoonerGrip("↘","Drag to resize return button",Cursors.SizeNWSE,p=>BeginGesture(p,true),MoveGesture,EndGesture);
            moveGrip.Name="SpoonerMoveGrip";resizeGrip.Name="SpoonerResizeGrip";
            moveGrip.Dock=DockStyle.Left;resizeGrip.Dock=DockStyle.Right;
            moveGrip.Font=resizeGrip.Font=buttonFont;moveGrip.BackColor=resizeGrip.BackColor=owner.panel;moveGrip.ForeColor=resizeGrip.ForeColor=owner.ink;
            tips.SetToolTip(moveGrip,"Drag to move");tips.SetToolTip(resizeGrip,"Drag to resize");
            tips.SetToolTip(reset,"Reset placement");tips.SetToolTip(dismiss,"Dismiss until Spooner opens again");
            Controls.Add(back);
            Controls.Add(resizeGrip);Controls.Add(dismiss);Controls.Add(reset);Controls.Add(moveGrip);
            ApplyGripWidths(scale);
            AcceptButton=back;
            CancelButton=dismiss;
            orbit.Disposed+=OnOrbitDisposed;
        }

        static Size PreferredReturnSize(float scale){
            return new Size((int)Math.Round(240*scale),(int)Math.Round(42*scale));
        }
        float CompanionScale(IntPtr window){
            try {
                uint dpi=GetDpiForWindow(window);
                if(dpi>=96&&dpi<=384)return dpi/96f;
            }catch(EntryPointNotFoundException){}
            return uiScale;
        }
        void ApplyGripWidths(float scale){
            moveGrip.Width=resizeGrip.Width=Math.Max(1,(int)Math.Round(27*scale));
            reset.Width=dismiss.Width=Math.Max(1,(int)Math.Round(24*scale));
        }
        internal void UpdateReturnAppearance(float scale,Rectangle placement){
            var desired=PreferredReturnSize(scale);
            bool small=placement.Width<(int)Math.Round(228*scale);
            int fontSize=(int)Math.Max(12*scale,Math.Min(small?15*scale:22*scale,placement.Height*.34));
            if(uiScale==scale&&compact==small&&appearanceSize==fontSize)return;
            var prior=buttonFont;
            uiScale=scale;compact=small;preferred=desired;appearanceSize=fontSize;
            buttonFont=new Font("Segoe UI",fontSize,FontStyle.Bold,GraphicsUnit.Pixel);
            back.Font=dismiss.Font=reset.Font=moveGrip.Font=resizeGrip.Font=buttonFont;
            back.Text=small?"‹ ORBIT":"‹ RETURN TO ORBIT";
            ApplyGripWidths(scale);
            Padding=new Padding(Math.Max(1,(int)Math.Round(scale)));
            prior.Dispose();
        }
        internal bool BeginGesture(Point p,bool resize){
            if(gestureActive||closingControl||!Visible||!placementArea.Contains(Bounds)||string.IsNullOrEmpty(placementKey))return false;
            gestureActive=true;gestureResize=resize;gestureInitial=Bounds;gestureStart=p;
            gestureForeground=GetForegroundWindow();gestureWindow=trackedWindow;
            return true;
        }
        internal void MoveGesture(Point p){
            if(!gestureActive||closingControl)return;
            if(GetForegroundWindow()!=gestureForeground||trackedWindow!=gestureWindow){EndGesture(false);return;}
            var next=SpoonerGestureBounds(placementArea,gestureInitial,gestureStart,p,placementScale,gestureResize);
            if(!next.IsEmpty&&next!=Bounds){UpdateReturnAppearance(placementScale,next);Bounds=next;}
        }
        internal void EndGesture(bool commit){
            if(!gestureActive)return;
            gestureActive=false;
            commit=commit&&GetForegroundWindow()==gestureForeground&&trackedWindow==gestureWindow;
            if(commit&&Bounds!=gestureInitial){
                var value=SpoonerPlacement.Capture(placementArea,Bounds);
                if(value!=null&&!placements.Set(placementKey,value))orbit.Notify("Return placement could not be saved.");
            }else if(!commit&&placementArea.Contains(gestureInitial)){
                UpdateReturnAppearance(placementScale,gestureInitial);Bounds=gestureInitial;
            }
            if(!closingControl)SyncForeground();
        }
        void CancelGesture(){gestureActive=false;}
        void ResetPlacement(){
            CancelGesture();
            if(!string.IsNullOrEmpty(placementKey)&&!placements.Set(placementKey,null))orbit.Notify("Return placement could not be reset on disk.");
            SyncForeground();
        }

        public bool IsPresented {get{return presented;}}
        public void ReturnWithoutActivation(){
            if(!orbit.IsDisposed&&orbit.Visible&&orbit.WindowState!=FormWindowState.Minimized)ReturnToOrbit(false);
        }

        void ReturnToOrbit(bool activate){
            if(orbit.IsDisposed)return;
            handoff.Cancel();
            presented=false;
            startupTimer.Stop();
            Hide();
            taskSwitch.SetPresented(false);
            // Keep a same-display, already-running companion warm behind
            // ORBIT instead of forcing a minimize/restore on every switch.
            // If it still owns keyboard focus or relative positioning is not
            // safe, retain the existing minimize fallback.
            if(!orbit.Visible)orbit.Show();
            if(orbit.WindowState==FormWindowState.Minimized)orbit.WindowState=FormWindowState.Normal;
            orbit.RestoreSelectedDisplay();
            orbit.SyncFullscreenTaskbar(true);
            if(activate){
                orbit.Activate();
                SetForegroundWindow(orbit.Handle);
            }
            if(OwnsWindow(trackedWindow,companionPid)){
                var foreground=GetForegroundWindow();
                bool warm=foreground==orbit.Handle&&
                    Screen.FromHandle(orbit.Handle).Bounds==Screen.FromHandle(trackedWindow).Bounds&&
                    PlaceOwnerInFrontOfCompanion(orbit.Handle,trackedWindow,companionPid);
                if(!warm)ShowWindowAsync(trackedWindow,7); // SW_SHOWMINNOACTIVE
            }
            Close();
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get { var p=base.CreateParams;p.ExStyle|=ExNoActivate|0x80;return p; }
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
            else RequestHandoff(explicitWindow,passiveStart);
            return true;
        }

        internal bool MatchesCompanion(int processId){
            if(closingControl||IsDisposed||companionPid!=processId||companion==null)return false;
            try{return !companion.HasExited;}catch(InvalidOperationException){return false;}
        }
        internal bool TryTrackedHandoff(bool passive){
            if(!MatchesCompanion(companionPid))return false;
            RequestHandoff(OwnsWindow(explicitWindow,companionPid)?explicitWindow:trackedWindow,passive);
            return true;
        }
        internal void RequestHandoff(IntPtr window,bool passive){
            if(closingControl||IsDisposed||orbit.IsDisposed)return;
            explicitWindow=OwnsWindow(window,companionPid)?window:IntPtr.Zero;
            handoffPassive=passive;
            handoff.Begin(GetForegroundWindow(),sessionAge.ElapsedMilliseconds);
            fallbackNoted=false;
            startupTimer.Interval=50;
            AdvanceHandoff();
            if(handoff.Pending)startupTimer.Start();
        }
        void AdvanceHandoff(){
            if(closingControl||IsDisposed||orbit.IsDisposed){startupTimer.Stop();return;}
            SyncForeground();
            IntPtr actual=GetForegroundWindow();
            bool owner=orbit.IsHandleCreated&&actual==orbit.Handle;
            bool target=OwnsWindow(actual,companionPid);
            if(!handoff.MayRetry(actual,owner,target,sessionAge.ElapsedMilliseconds)){
                startupTimer.Stop();
                if(handoff.TakeTimeout()&&!handoffPassive&&!presented)
                    orbit.Notify("Spooner is running but its window did not come forward. Use Alt+Tab, or open its window manually and click the Spooner tab again.");
                return;
            }
            // A minimized/slow starting window is retried only while the
            // initiating foreground or exact companion stays in control.
            var candidate=OwnsWindow(explicitWindow,companionPid)&&IsMainSize(explicitWindow,true)?
                explicitWindow:FindCompanionWindow(companionPid,true);
            if(candidate!=IntPtr.Zero){
                explicitWindow=candidate;
                // A Deck header click deliberately does not activate ORBIT.
                // When its initiating foreground is on another display, do
                // not steal game focus even for an explicit header click.
                var ownerScreen=orbit.IsHandleCreated?Screen.FromHandle(orbit.Handle):null;
                bool preserveOtherDisplay=ownerScreen!=null&&actual!=IntPtr.Zero&&!owner&&!target&&
                    Screen.FromHandle(actual).Bounds!=ownerScreen.Bounds;
                ActivateCompanion(candidate,companionPid,handoffPassive||preserveOtherDisplay);
                // If the nonactivating raise left the candidate underneath
                // ORBIT, only move OUR verified owner below it. Recheck the
                // actual foreground after the native request before changing
                // relative z-order; a new unrelated foreground cancels it.
                var after=GetForegroundWindow();
                bool afterOwner=orbit.IsHandleCreated&&after==orbit.Handle;
                bool afterTarget=OwnsWindow(after,companionPid);
                bool afterOtherDisplay=ownerScreen!=null&&after!=IntPtr.Zero&&!afterOwner&&!afterTarget&&
                    Screen.FromHandle(after).Bounds!=ownerScreen.Bounds;
                if(ownerScreen!=null&&!IsIconic(candidate)&&IsWindowVisible(candidate)&&
                    Screen.FromHandle(candidate).Bounds==ownerScreen.Bounds&&
                    handoff.MayPlaceRelative(after,afterOwner,afterTarget,afterOtherDisplay,sessionAge.ElapsedMilliseconds))
                    PlaceOwnerBehindCompanion(orbit.Handle,candidate,companionPid);
                SyncForeground();
            }
            if(!handoff.Pending)startupTimer.Stop();
            else startupTimer.Interval=handoff.RetryInterval(sessionAge.ElapsedMilliseconds);
        }

        void OnWindowEvent(IntPtr hook,uint kind,IntPtr hwnd,int objectId,int childId,uint threadId,uint time) {
            if(closingControl||IsDisposed)return;
            try {
                if(kind==ForegroundEvent){
                    // Out-of-context WinEvents can arrive after a later
                    // activation. Never act on a stale callback HWND.
                    SyncForeground();
                }else if(hwnd!=IntPtr.Zero&&objectId==0&&childId==0&&
                    (hwnd==trackedWindow||kind==ShowEvent||trackedWindow==IntPtr.Zero))
                    SyncForeground();
            } catch(Win32Exception) { RestoreUnavailableControl(); }
              catch(InvalidOperationException) { RestoreUnavailableControl(); }
        }

        void RestoreUnavailableControl(){
            if(closingControl||IsDisposed)return;
            CancelGesture();if(Visible)Hide();
            if(taskSwitch.SetPresented(false))orbit.SyncFullscreenTaskbar(true);
        }

        void SyncForeground() {
            if(closingControl||IsDisposed||orbit.IsDisposed)return;
            IntPtr hwnd=GetForegroundWindow();
            uint pid;
            GetWindowThreadProcessId(hwnd,out pid);
            bool ownerForeground=orbit.IsHandleCreated&&hwnd==orbit.Handle;
            bool targetForeground=pid==(uint)companionPid;
            handoff.ObserveForeground(hwnd!=lastForeground,targetForeground);
            lastForeground=hwnd;
            // Cancel before any retry or visibility decision if the user
            // switched to a different external app during the handoff.
            if(handoff.Pending)handoff.MayRetry(hwnd,ownerForeground,targetForeground,sessionAge.ElapsedMilliseconds);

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
            // A different foreground app or transient cover does not end
            // the companion session. Restore Alt+Tab while its control is hidden.
            Rectangle client=Rectangle.Empty;
            bool hasClient=companionVisible&&ClientFrame(candidate,out client);
            // If client geometry is temporarily unavailable, the verified
            // native window frame can still support the compact fallback.
            var surface=hasClient?Rectangle.Intersect(client,screen.Bounds):bounds;
            var key=companionVisible?screen.DeviceName:null;
            var scale=SpoonerReturnScale(surface,CompanionScale(candidate));
            if(gestureActive&&(surface!=placementArea||key!=placementKey||scale!=placementScale||candidate!=gestureWindow||hwnd!=gestureForeground))CancelGesture();
            placementArea=surface;placementKey=key;placementScale=scale;
            var saved=placements.Find(key);
            var next=gestureActive?Bounds:ResolveSpoonerReturnPlacement(hasClient?client:Rectangle.Empty,surface,scale,saved);
            bool placementAvailable=companionVisible&&SpoonerReturnFits(surface,next);
            bool orbitForeground=orbit.IsHandleCreated&&hwnd==orbit.Handle;
            // Preserve occlusion checks: never leave controls over another
            // app. While the return control is unavailable, keep ORBIT
            // available to Alt+Tab rather than stranding the user.
            bool overlayAbove=false;
            bool areaVisible=placementAvailable&&ReturnAreaVisible(candidate,next,Handle,out overlayAbove);
            bool showReturn=ShouldShowSpoonerReturn(placementAvailable,sameDisplay,orbitForeground,areaVisible,handoff.Visual);
            // If Windows denied activation yet placed Spooner above ORBIT,
            // z-order (not foreground identity) proves the visual handoff.
            // Keep ORBIT's task-switch style alone while it remains foreground.
            if(taskSwitch.SetPresented(OwnsTaskSwitchPresentation(ownerVisible,showReturn,sameDisplay)&&!orbitForeground))
                orbit.SyncFullscreenTaskbar(true);
            if(companionVisible&&(targetForeground||showReturn)){
                handoff.Complete();
                startupTimer.Stop();
            }
            if(!companionVisible){
                bool hadPresentation=presented;
                presented=false;
                CancelGesture();if(Visible)Hide();
                if(hadPresentation)orbit.RefreshWork();
                return;
            }
            if(!placementAvailable){
                // No verified header slot at this size. Keep ORBIT available in
                // Alt+Tab; an explicit switch back still ends presentation.
                CancelGesture();if(Visible)Hide();
                if(ownerVisible&&pid==(uint)companionPid){
                    if(!presented){presented=true;orbit.RefreshWork();}
                    if(!fallbackNoted){fallbackNoted=true;orbit.Notify("Not enough visible space for the return button. Use Alt+Tab to return to Orbit.");}
                }
                return;
            }
            UpdateReturnAppearance(scale,next);
            if(!showReturn){
                CancelGesture();if(Visible)Hide();
                if(orbitForeground&&presented){presented=false;orbit.RefreshWork();}
                return;
            }
            if(next!=Bounds)Bounds=next;
            if(!Visible)Show();
            else if(!overlayAbove){
                // Some Spooner modes are themselves topmost. A visible
                // WinForms handle can still be behind that companion after
                // an activation. Restore z-order only when it is wrong,
                // without taking focus or covering an unrelated window.
                if(!TryRaiseReturnControl(Handle)){
                    Hide();
                    if(taskSwitch.SetPresented(false))orbit.SyncFullscreenTaskbar(true);
                    return;
                }
            }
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

        void OnOrbitDisposed(object sender,EventArgs e){if(!closingControl&&!IsDisposed)Close();}

        protected override void Dispose(bool disposing) {
            if(disposing&&!closingControl) {
                closingControl=true;CancelGesture();
                orbit.Disposed-=OnOrbitDisposed;
                tips.Dispose();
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
            // SW_RESTORE is asynchronous across processes. Do not activate
            // a still-minimized HWND; the bounded handoff will observe it
            // again after its owner has processed the restore request.
            if(IsIconic(window))return ShowWindowAsync(window,passive?4:9);
            if(!IsWindowVisible(window))return ShowWindowAsync(window,passive?4:8);
            if(!passive&&SetForegroundWindow(window))return true;
            // HWND_TOP raises within the native z-order band. Never toggle
            // TOPMOST/NOTOPMOST, change the companion's permanent style,
            // or attach input threads to bypass Windows focus restrictions.
            const uint BringToFront=0x4253; // ASYNCWINDOWPOS | NOOWNERZORDER | SHOWWINDOW | NOACTIVATE | NOMOVE | NOSIZE
            return OwnsWindow(window,processId)&&SetWindowPos(window,IntPtr.Zero,0,0,0,0,BringToFront);
        }
        internal static bool PlaceOwnerBehindCompanion(IntPtr owner,IntPtr candidate,int processId){
            if(owner==candidate||!OwnsWindow(candidate,processId)||!IsWindowVisible(owner)||
                !IsWindowVisible(candidate)||IsIconic(owner)||IsIconic(candidate))return false;
            uint ownerPid;
            if(GetWindowThreadProcessId(owner,out ownerPid)==0||ownerPid!=GetCurrentProcessId())return false;
            // If already ordered, do not issue any z-order operation.
            int order=CompanionRelativeOrder(owner,candidate);
            if(order==0)return false;
            if(order>0)return true;
            // SetWindowPos can change a window's TOPMOST group if the
            // insertion point is in another group. Preserve both styles.
            if((GetWindowLong(owner,-20)&8)!=(GetWindowLong(candidate,-20)&8))return false;
            const uint PlaceBehind=0x213; // NOOWNERZORDER | NOACTIVATE | NOMOVE | NOSIZE
            return OwnsWindow(candidate,processId)&&SetWindowPos(owner,candidate,0,0,0,0,PlaceBehind);
        }
        internal static bool PlaceOwnerInFrontOfCompanion(IntPtr owner,IntPtr candidate,int processId){
            if(owner==candidate||!OwnsWindow(candidate,processId)||!IsWindowVisible(owner)||
                !IsWindowVisible(candidate)||IsIconic(owner)||IsIconic(candidate))return false;
            uint ownerPid;
            if(GetWindowThreadProcessId(owner,out ownerPid)==0||ownerPid!=GetCurrentProcessId())return false;
            int order=CompanionRelativeOrder(owner,candidate);
            if(order==0)return false;
            if(order<0)return true;
            if((GetWindowLong(owner,-20)&8)!=(GetWindowLong(candidate,-20)&8))return false;
            const uint BringOwnerForward=0x213; // NOOWNERZORDER | NOACTIVATE | NOMOVE | NOSIZE
            return OwnsWindow(candidate,processId)&&SetWindowPos(owner,IntPtr.Zero,0,0,0,0,BringOwnerForward);
        }
        // EnumWindows is ordered from front to back, independent of whether
        // an offscreen synthetic fixture's DWM frame is clipped or cloaked.
        internal static int CompanionRelativeOrder(IntPtr owner,IntPtr candidate){
            int order=0;
            EnumWindows((h,p)=>{
                if(h==candidate){order=1;return false;}
                if(h==owner){order=-1;return false;}
                return true;
            },IntPtr.Zero);
            return order;
        }
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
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
            catch(Win32Exception){RestoreUnavailableControl();}
            catch(InvalidOperationException){RestoreUnavailableControl();}
        }
        internal static bool TryRaiseReturnControl(IntPtr window){
            const uint NoMove=2,NoSize=1,NoActivate=0x10,NoOwnerZOrder=0x200;
            return window!=IntPtr.Zero&&SetWindowPos(window,new IntPtr(-1),0,0,0,0,NoMove|NoSize|NoActivate|NoOwnerZOrder);
        }
        internal static bool ReturnAreaVisible(IntPtr candidate,Rectangle area,IntPtr overlay){
            bool above;
            return ReturnAreaVisible(candidate,area,overlay,out above);
        }
        internal static bool ReturnAreaVisible(IntPtr candidate,Rectangle area,IntPtr overlay,out bool overlayAbove){
            bool found=false,above=false;
            // Walk front to back once, ignoring our own overlay and
            // click-through windows. Also determine whether the return
            // control is behind a verified topmost companion.
            EnumWindows((h,p)=>{
                if(h==candidate){found=true;return false;}
                if(h==overlay){above=IsWindowVisible(h);return true;}
                if(!IsWindowVisible(h)||IsIconic(h)||(GetWindowLong(h,-20)&0x20)!=0)return true;
                NativeRect rect;
                if(!Frame(h,out rect)||!area.IntersectsWith(rect.ToRectangle()))return true;
                int cloaked;
                return DwmGetWindowAttribute(h,14,out cloaked,sizeof(int))==0&&cloaked!=0;
            },IntPtr.Zero);
            overlayAbove=found&&above;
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
