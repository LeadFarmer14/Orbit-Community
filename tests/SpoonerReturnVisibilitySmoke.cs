using System;
using System.Drawing;
using System.Windows.Forms;

// Pure geometry/visibility regression suite; no UI or personal preferences.
static class SpoonerReturnVisibilitySmoke {
    [STAThread] static void Main(string[] args){
        Orbit.CheckSpoonerReturnVisibilityRegression();
        if(args.Length>0&&args[0]=="--native-offscreen"){
            Orbit.CheckSpoonerReturnNativeZOrder();
            Orbit.CheckSpoonerFastHeaderNavigation();
        }
    }
}
partial class Orbit {
    static void RequireReturn(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    internal static void CheckSpoonerReturnVisibilityRegression(){
        var wide=new Rectangle(-2560,320,2560,720);
        var preferred=new Size(240,42);
        var expected=SpoonerReturnBounds(wide,preferred);
        RequireReturn(!expected.IsEmpty&&ResolveSpoonerReturnPlacement(wide,wide,1f,null)==expected,
            "Known wide layout must retain its verified header slot.");
        var compact=new Rectangle(-1920,-540,1920,540);
        RequireReturn(ResolveSpoonerReturnPlacement(compact,compact,1f,null)==SpoonerReturnBounds(compact,preferred),
            "Known compact wide layout must retain its header slot.");

        int count=0;
        foreach(var area in new[]{new Rectangle(0,0,1920,1080),new Rectangle(-1600,0,1600,900),
            new Rectangle(0,0,1280,720),new Rectangle(-800,-480,800,480),wide,compact,
            new Rectangle(-100,30,390,220),new Rectangle(0,0,176,32)})
            foreach(float dpi in new[]{1f,1.25f,1.5f,2f,3f,4f}){
                float scale=SpoonerReturnScale(area,dpi);
                var placed=ResolveSpoonerReturnPlacement(area,area,scale,null);
                RequireReturn(SpoonerReturnFits(area,placed),"Overlay vanished at "+area+" / "+dpi);
                RequireReturn(placed.Width>=Math.Ceiling(176*scale)&&placed.Height>=Math.Ceiling(32*scale),
                    "Compact fallback lost its minimum usable target.");
                RequireReturn(scale<=dpi,"Constrained viewport must not increase scale.");
                count++;
            }

        // The old header-only algorithm intentionally returned an empty rectangle
        // for these common layouts, despite ample room for a movable control.
        var ordinary=new Rectangle(0,0,1920,1080);
        RequireReturn(SpoonerReturnBounds(ordinary,preferred).IsEmpty&&
            !ResolveSpoonerReturnPlacement(ordinary,ordinary,1f,null).IsEmpty,
            "Ordinary aspect ratio no longer needs the header-only fallback.");
        RequireReturn(SpoonerReturnBounds(wide,new Size(480,84)).IsEmpty&&
            !ResolveSpoonerReturnPlacement(wide,wide,2f,null).IsEmpty,
            "200% DPI must retain a visible return control.");
        var clipped=new Rectangle(wide.Left,wide.Top,1600,wide.Height);
        var fallback=ResolveSpoonerReturnPlacement(wide,clipped,1f,null);
        RequireReturn(!clipped.Contains(expected)&&SpoonerReturnFits(clipped,fallback)&&
            fallback.Top>clipped.Top+56,"A clipped header must fall back within the visible client.");
        RequireReturn(SpoonerReturnFits(clipped,ResolveSpoonerReturnPlacement(Rectangle.Empty,clipped,1f,null)),
            "A verified visible native frame can recover unavailable client geometry.");
        var moved=SpoonerGestureBounds(clipped,fallback,Point.Empty,new Point(-300,-80),1f,false);
        var resized=SpoonerGestureBounds(clipped,moved,Point.Empty,new Point(50,16),1f,true);
        RequireReturn(clipped.Contains(resized)&&resized!=fallback,"Fallback must remain movable and resizable.");
        var saved=SpoonerPlacement.Capture(clipped,resized);
        RequireReturn(saved!=null&&ResolveSpoonerReturnPlacement(wide,clipped,1f,saved)==resized,
            "A deliberate saved placement must take priority over the fallback.");
        RequireReturn(ResolveSpoonerReturnPlacement(wide,clipped,1f,new SpoonerPlacement(-1,0,1,1))==fallback,
            "Malformed placement must recover to a visible default.");
        RequireReturn(ResolveSpoonerReturnPlacement(wide,clipped,1f,null)==fallback,
            "Reset must restore a usable default.");

        var tiny=new Rectangle(0,0,100,30);
        RequireReturn(ResolveSpoonerReturnPlacement(tiny,tiny,SpoonerReturnScale(tiny,2f),null).IsEmpty&&
            ResolveSpoonerReturnPlacement(Rectangle.Empty,Rectangle.Empty,1f,null).IsEmpty,
            "Truly insufficient space must keep normal task switching available.");
        RequireReturn(ShouldShowSpoonerReturn(true,true,false,true)&&
            !ShouldShowSpoonerReturn(true,true,true,true)&&
            ShouldShowSpoonerReturn(true,false,true,true)&&
            !ShouldShowSpoonerReturn(true,false,false,false)&&
            !ShouldShowSpoonerReturn(false,false,false,true),
            "Occlusion, same-display Orbit activation, or missing geometry must not expose the control.");
        RequireReturn(ShouldShowSpoonerReturn(true,false,false,true)&&
            !OwnsTaskSwitchPresentation(false,true,true)&&
            !OwnsTaskSwitchPresentation(true,false,true),
            "A minimized owner or unavailable control must leave a usable Alt+Tab/Return route.");
        RequireReturn(ShouldFinishPresentation(true,true,true)&&
            ShouldShowSpoonerReturn(true,true,false,true),
            "Paused presentation must allow recovery when Spooner becomes visible again.");
        var handoff=new SpoonerHandoff();
        IntPtr owner=new IntPtr(101),companion=new IntPtr(102),other=new IntPtr(103);
        handoff.Begin(owner,0);
        RequireReturn(handoff.MayRetry(owner,true,false,100)&&handoff.Pending,
            "ORBIT's own foreground during an async restore must not cancel the requested handoff.");
        RequireReturn(handoff.MayRetry(companion,false,true,200)&&handoff.Pending,
            "Companion startup/activation before its usable window must not cancel the handoff.");
        RequireReturn(ShouldShowSpoonerReturn(true,true,true,true,handoff.Visual)&&
            !ShouldShowSpoonerReturn(true,true,true,false,handoff.Visual),
            "An explicit nonactivating handoff must use verified z-order, never cover an unrelated window.");
        handoff.Complete();
        RequireReturn(!handoff.Pending&&!handoff.MayRetry(owner,true,false,500)&&handoff.Visual,
            "A presented companion must stop retrying while visual fallback stays in place.");
        handoff.ObserveForeground(true,false);
        RequireReturn(!handoff.Visual&&!ShouldShowSpoonerReturn(true,true,true,true,handoff.Visual),
            "A genuine later ORBIT activation must pause visual fallback and keep Alt+Tab.");
        handoff.Begin(owner,1000);
        RequireReturn(!handoff.MayRetry(other,false,false,1200)&&!handoff.Pending&&!handoff.Visual&&!handoff.TakeTimeout(),
            "Switching to a different foreground application must stop retries immediately.");
        handoff.Begin(owner,2000);
        RequireReturn(handoff.MayRetry(owner,true,false,9999)&&!handoff.MayRetry(owner,true,false,10000)&&
            handoff.TakeTimeout()&&!handoff.TakeTimeout(),
            "Slow startup must stop after one bounded timeout, not poll or repeatedly notify.");
        handoff.Begin(other,11000);
        RequireReturn(handoff.MayRetry(other,false,false,11100),
            "A passive hotkey may preserve its initiating non-ORBIT foreground app.");
        RequireReturn(handoff.MayPlaceRelative(other,false,false,true,11100)&&
            !handoff.MayPlaceRelative(other,false,false,false,11100),
            "A nonactivating Deck click with game foreground on another monitor must permit only the bounded same-display fallback.");
        RequireReturn(handoff.RetryInterval(11100)==50&&handoff.RetryInterval(11800)==250,
            "A warm restore needs a quick retry, then a bounded slower startup cadence.");
        RequireReturn(handoff.MayPlaceRelative(owner,true,false,false,11120),
            "Normal ORBIT foreground must retain exact relative fallback.");
        RequireReturn(!handoff.MayPlaceRelative(new IntPtr(104),false,false,true,11150)&&!handoff.Pending,
            "An unrelated foreground change after activation must cancel the relative fallback.");
        handoff.Cancel();
        RequireReturn(!handoff.Pending&&!handoff.Visual,"Explicit return must cancel pending handoff.");
        Console.WriteLine("Spooner bounded handoff, visual fallback, later focus and no-retry policies passed.");
        Console.WriteLine("Spooner return visibility: "+count+" display/DPI combinations, clipped/default/custom placement and focus/occlusion policies passed.");
    }
    sealed class PassiveSpoonerRegressionWindow:Form{
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
        internal PassiveSpoonerRegressionWindow(Rectangle placement){
            ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;
            Bounds=placement;
        }
    }
    internal static void CheckSpoonerReturnNativeZOrder(){
        var desktop=SystemInformation.VirtualScreen;
        // Synthetic native windows only: no user interaction, configuration,
        // or activation. Entire 2560x720 fixture is outside all monitors.
        var area=new Rectangle(desktop.Left-3000,desktop.Top-1200,2560,720);
        var position=ResolveSpoonerReturnPlacement(area,area,1f,null);
        using(var companion=new PassiveSpoonerRegressionWindow(area))
        using(var overlay=new PassiveSpoonerRegressionWindow(position))
        using(var cover=new PassiveSpoonerRegressionWindow(position)){
            companion.Show();overlay.Show();
            RequireReturn(SpoonerReturnWindow.TryRaiseReturnControl(overlay.Handle),"Could not set native overlay order.");
            RequireReturn(SpoonerReturnWindow.TryRaiseReturnControl(companion.Handle),"Could not simulate topmost Spooner.");
            bool above;
            RequireReturn(SpoonerReturnWindow.ReturnAreaVisible(companion.Handle,position,overlay.Handle,out above)&&!above,
                "A visible but buried return control must be recognized behind a foreground-style companion.");
            RequireReturn(SpoonerReturnWindow.TryRaiseReturnControl(overlay.Handle),"Could not recover buried return control.");
            RequireReturn(SpoonerReturnWindow.ReturnAreaVisible(companion.Handle,position,overlay.Handle,out above)&&above,
                "Return must recover above the exact synthetic companion.");
            cover.Show();
            RequireReturn(SpoonerReturnWindow.TryRaiseReturnControl(cover.Handle),"Could not simulate unrelated cover.");
            RequireReturn(!SpoonerReturnWindow.ReturnAreaVisible(companion.Handle,position,overlay.Handle,out above),
                "An unrelated topmost window must prevent re-promotion.");
            cover.Hide();
            RequireReturn(SpoonerReturnWindow.ReturnAreaVisible(companion.Handle,position,overlay.Handle,out above),
                "Visible region must recover after the unrelated cover hides.");
        }
        Console.WriteLine("Native offscreen 2560x720 topmost burial, recovery and unrelated-cover checks passed.");
        // Actual non-activating Windows z-order handoff on a manually
        // existing synthetic companion; no process launch or real desktop cover.
        using(var companion=new PassiveSpoonerRegressionWindow(area))
        using(var owner=new PassiveSpoonerRegressionWindow(position)){
            companion.Show();owner.Show();Application.DoEvents();
            int pid=System.Diagnostics.Process.GetCurrentProcess().Id;
            var foreground=SpoonerReturnWindow.ForegroundWindow();
            int topmost=TaskSwitchPresentation.ReadStyle(companion.Handle)&8;
            // SW_SHOWNOACTIVATE does not put the newly shown form above an
            // existing one. Establish the initial order explicitly, then
            // verify the actual candidate can reverse it without activation.
            RequireReturn(SpoonerReturnWindow.PlaceOwnerBehindCompanion(companion.Handle,owner.Handle,pid),"Could not establish fixture owner order.");
            Application.DoEvents();
            RequireReturn(SpoonerReturnWindow.CompanionRelativeOrder(owner.Handle,companion.Handle)<0,
                "Native fixture order must start behind ORBIT's synthetic owner.");
            RequireReturn(!SpoonerReturnWindow.ActivateCompanion(companion.Handle,pid+999999,true),
                "An HWND not owned by the verified PID must never be raised.");
            RequireReturn(SpoonerReturnWindow.ActivateCompanion(companion.Handle,pid,true),
                "Explicit non-activating companion raise failed.");
            RequireReturn(SpoonerReturnWindow.PlaceOwnerBehindCompanion(owner.Handle,companion.Handle,pid),
                "Explicit relative visual fallback was rejected.");
            Application.DoEvents();
            RequireReturn(SpoonerReturnWindow.CompanionRelativeOrder(owner.Handle,companion.Handle)>0&&
                SpoonerReturnWindow.ReturnAreaVisible(companion.Handle,position,IntPtr.Zero)&&
                (TaskSwitchPresentation.ReadStyle(companion.Handle)&8)==topmost&&
                SpoonerReturnWindow.ForegroundWindow()==foreground,
                "Native visual handoff must out-rank ORBIT without stealing focus or changing TOPMOST.");
            companion.WindowState=FormWindowState.Minimized;Application.DoEvents();
            RequireReturn(SpoonerReturnWindow.ActivateCompanion(companion.Handle,pid,true),"Minimized restore was rejected.");
            var clock=System.Diagnostics.Stopwatch.StartNew();
            while(companion.WindowState==FormWindowState.Minimized&&clock.ElapsedMilliseconds<1500){Application.DoEvents();System.Threading.Thread.Sleep(20);}
            RequireReturn(companion.WindowState!=FormWindowState.Minimized,"Passive native restore must recover a minimized companion.");
            RequireReturn(SpoonerReturnWindow.ActivateCompanion(companion.Handle,pid,true),"Restored companion raise failed.");
            RequireReturn(SpoonerReturnWindow.PlaceOwnerBehindCompanion(owner.Handle,companion.Handle,pid),"Restored relative fallback failed.");
            Application.DoEvents();
            RequireReturn(SpoonerReturnWindow.CompanionRelativeOrder(owner.Handle,companion.Handle)>0&&
                SpoonerReturnWindow.ReturnAreaVisible(companion.Handle,position,IntPtr.Zero)&&
                (TaskSwitchPresentation.ReadStyle(companion.Handle)&8)==topmost,
                "Restored companion must recover visual order and retain original style.");
        }
        Console.WriteLine("Native existing/minimized companion handoff, exact PID and preserved z-order band checks passed.");
        // Already-visible native fixtures can repeatedly swap without a
        // minimize/restore cycle, activation or new process.
        using(var companion=new PassiveSpoonerRegressionWindow(area))
        using(var owner=new PassiveSpoonerRegressionWindow(position)){
            companion.Show();owner.Show();Application.DoEvents();
            int pid=System.Diagnostics.Process.GetCurrentProcess().Id;
            int topmost=TaskSwitchPresentation.ReadStyle(companion.Handle)&8;
            var foreground=SpoonerReturnWindow.ForegroundWindow();
            long worst=0;
            for(int i=0;i<16;i++){
                var sw=System.Diagnostics.Stopwatch.StartNew();
                RequireReturn(SpoonerReturnWindow.PlaceOwnerInFrontOfCompanion(owner.Handle,companion.Handle,pid),"Warm return rejected.");
                RequireReturn(SpoonerReturnWindow.CompanionRelativeOrder(owner.Handle,companion.Handle)<0,"Warm return did not reveal owner.");
                RequireReturn(SpoonerReturnWindow.PlaceOwnerBehindCompanion(owner.Handle,companion.Handle,pid),"Warm companion switch rejected.");
                RequireReturn(SpoonerReturnWindow.CompanionRelativeOrder(owner.Handle,companion.Handle)>0,"Warm companion did not come forward.");
                RequireReturn((TaskSwitchPresentation.ReadStyle(owner.Handle)&8)==topmost&&companion.WindowState!=FormWindowState.Minimized&&
                    (TaskSwitchPresentation.ReadStyle(companion.Handle)&8)==topmost&&SpoonerReturnWindow.ForegroundWindow()==foreground,
                    "Warm swap minimized, changed topmost or stole foreground.");
                worst=Math.Max(worst,sw.ElapsedMilliseconds);
            }
            RequireReturn(!SpoonerReturnWindow.PlaceOwnerInFrontOfCompanion(owner.Handle,companion.Handle,pid+999999),"Wrong PID must deny warm return.");
            Console.WriteLine("16 warm native round-trips, worst "+worst+" ms, no activation/minimize.");
        }
    }
    internal static void CheckSpoonerFastHeaderNavigation(){
        // Hidden form with test-only navigation callbacks; no launch,
        // dialogs, taskbar focus, personal settings write or on-screen input.
        using(var form=new Orbit()){
            form.full=false;form.ClientSize=new Size(1280,720);form.editing=false;
            int running=0;
            form.spoonerNavigationOverride=new SpoonerNavigationActions{
                UseRunning=()=>{RequireReturn(form.orbitModalDepth==0,"Running tab entered a modal scope before switching.");running++;return true;},
                FindCopies=()=>{throw new InvalidOperationException("Running switch scanned disk.");},
                Browse=hint=>{throw new InvalidOperationException("Running switch browsed.");},
                Launch=path=>{throw new InvalidOperationException("Running switch launched.");},
                Download=()=>{throw new InvalidOperationException("Running switch downloaded.");}
            };
            var clock=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<48;i++){
                form.deck=(i%2==0);
                var r=form.HeaderButton(2);
                var point=new Point(r.X+r.Width/2,r.Y+r.Height/2);
                var mouse=new MouseEventArgs(MouseButtons.Left,1,point.X,point.Y,0);
                form.DeckPointerDown(mouse);form.DeckPointerUp(mouse);
                RequireReturn(form.orbitModalDepth==0&&form.deck==(i%2==0),"Running switch changed modal or original view state.");
            }
            RequireReturn(running==48,"All Deck/Dashboard header clicks must issue one running handoff.");
            Console.WriteLine("48 actual hidden Deck/Dashboard pointer fast-path clicks in "+clock.ElapsedMilliseconds+" ms; no discovery, modal, launch or persisted changes.");
        }
    }
}
