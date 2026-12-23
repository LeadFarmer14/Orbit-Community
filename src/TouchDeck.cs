using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Orbit {
    // Windows can promote a touchscreen contact to a mouse click. On a
    // separate Deck display we handle touch pointers directly, without
    // activating the window, and restore a displaced visible cursor once.
    bool protectDeckTouch=true;
    Rectangle touchSurface;
    readonly Timer touchCursorTimer=new Timer{Interval=50};
    readonly TouchCursorState touchCursor=new TouchCursorState();
    readonly HashSet<uint> ownedTouchPointers=new HashSet<uint>();
    uint primaryDeckTouch;
    bool legacyDeckTouch,hasDirectTouch;
    int lastDirectTouchTick;
    Point lastDeckTouchPoint;

    const int WmPointerUpdate=0x0245,WmPointerDown=0x0246,WmPointerUp=0x0247,
        WmPointerEnter=0x0249,WmPointerLeave=0x024A,WmPointerActivate=0x024B,WmPointerCaptureChanged=0x024C;
    const uint PtTouch=2, PointerCanceled=0x8000, CursorShowing=1, CursorSuppressed=2;
    const int WmMouseMoveTouch=0x0200,WmLeftDownTouch=0x0201,WmLeftUpTouch=0x0202,WmLeftDoubleTouch=0x0203;

    [StructLayout(LayoutKind.Sequential)]
    struct TouchCursorInfo {
        public uint Size,Flags;
        public IntPtr CursorHandle;
        public Point ScreenPoint;
    }
    [DllImport("user32.dll",EntryPoint="GetCursorInfo")]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool ReadDeckTouchCursor(ref TouchCursorInfo info);
    [DllImport("user32.dll",EntryPoint="SetCursorPos")]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool RestoreDeckTouchCursor(int x,int y);
    [DllImport("user32.dll",EntryPoint="GetPointerType")]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool GetDeckPointerType(uint pointer,out uint type);
    [DllImport("user32.dll",EntryPoint="GetMessageExtraInfo")]
    static extern IntPtr DeckMouseOrigin();

    static bool TouchPromotedMouse(long extra){
        uint value=unchecked((uint)extra);
        return (value&0xFFFFFF00U)==0xFF515700U&&(value&0x80U)!=0;
    }
    static Point PointerScreenPoint(long lParam){
        return new Point(unchecked((short)(lParam&0xffff)),unchecked((short)((lParam>>16)&0xffff)));
    }
    static bool TouchModeEligible(bool enabled,bool started,bool deckMode,bool edit,bool shown,bool modal,bool secondary){
        return enabled&&started&&deckMode&&!edit&&shown&&!modal&&secondary;
    }
    static bool TouchCursorVisible(uint flags){
        return (flags&CursorShowing)!=0&&(flags&CursorSuppressed)==0;
    }
    static bool GetTouchCursor(out TouchCursorInfo info){
        info=new TouchCursorInfo{Size=(uint)Marshal.SizeOf(typeof(TouchCursorInfo))};
        return ReadDeckTouchCursor(ref info);
    }
    // Pure state machine, exercised without moving the system mouse.
    sealed class TouchCursorState {
        Point lastVisible;
        bool hasVisible;
        int lastTick;
        Point? target;
        IntPtr foreground;
        bool begun;
        Rectangle surface;
        internal void Observe(Point point,bool visible,int tick,Rectangle panel){
            if(!visible)return;
            if(!panel.Contains(point)){
                // If a real mouse moves back off the touch display during
                // contact, the user has taken control: do not warp it back.
                if(begun&&target.HasValue&&point!=target.Value)target=null;
                lastVisible=point;lastTick=tick;hasVisible=true;
            }else if(!begun)hasVisible=false;
        }
        internal void Begin(Point point,bool visible,int tick,Rectangle panel,IntPtr active){
            surface=panel;foreground=active;begun=true;target=null;
            if(visible&&!panel.Contains(point))target=point;
            else if(hasVisible&&unchecked((uint)(tick-lastTick))<=300&&!panel.Contains(lastVisible))
                target=lastVisible;
        }
        internal bool Finish(Point current,Point contact,IntPtr active,out Point restore){
            restore=Point.Empty;
            var saved=target;target=null;
            bool wasBegun=begun;begun=false;
            // Only repair a cursor that was displaced onto the Deck by this
            // touch. Never warp the primary mouse or a new foreground app.
            if(!wasBegun||!saved.HasValue||foreground==IntPtr.Zero||active!=foreground||
                !surface.Contains(current)||surface.Contains(saved.Value)||
                Math.Abs((long)current.X-contact.X)>40||Math.Abs((long)current.Y-contact.Y)>40)return false;
            restore=saved.Value;return restore!=current;
        }
        internal void Reset(){hasVisible=false;target=null;begun=false;}
        internal void Cancel(){target=null;begun=false;}
    }
    void InitDeckTouch(){
        touchCursorTimer.Tick+=(s,e)=>{
            if(!DeckTouchActive){touchCursorTimer.Stop();return;}
            TouchCursorInfo info;
            if(GetTouchCursor(out info))touchCursor.Observe(info.ScreenPoint,TouchCursorVisible(info.Flags),Environment.TickCount,touchSurface);
        };
    }
    bool DeckTouchActive {get{return protectDeckTouch&&runtimeStarted&&!closing&&deck&&!editing&&orbitModalDepth==0&&RenderingVisible&&!touchSurface.IsEmpty;}}
    void RefreshTouchProtection(){
        var previous=touchSurface;
        if(TouchModeEligible(protectDeckTouch,runtimeStarted&&!closing,deck,editing,RenderingVisible,orbitModalDepth!=0,true)){
            var monitor=Screen.FromControl(this);
            touchSurface=monitor.Primary?Rectangle.Empty:monitor.Bounds;
        }else touchSurface=Rectangle.Empty;
        if(previous!=touchSurface){touchCursor.Reset();CancelDeckTouch();}
        if(DeckTouchActive){
            if(!touchCursorTimer.Enabled){
                TouchCursorInfo info;
                if(GetTouchCursor(out info))touchCursor.Observe(info.ScreenPoint,TouchCursorVisible(info.Flags),Environment.TickCount,touchSurface);
                touchCursorTimer.Start();
            }
        }else touchCursorTimer.Stop();
    }
    void DisposeDeckTouch(){
        touchCursorTimer.Stop();touchCursorTimer.Dispose();touchCursor.Reset();ownedTouchPointers.Clear();
    }
    void BeginTouchCursor(Point contact){
        lastDeckTouchPoint=contact;
        TouchCursorInfo info;
        if(GetTouchCursor(out info))touchCursor.Begin(info.ScreenPoint,TouchCursorVisible(info.Flags),Environment.TickCount,touchSurface,GetForegroundWindow());
        else touchCursor.Cancel();
    }
    void EndTouchCursor(Point contact){
        TouchCursorInfo info;Point target;
        if(GetTouchCursor(out info)&&touchCursor.Finish(info.ScreenPoint,contact,GetForegroundWindow(),out target)){
            foreach(var screen in Screen.AllScreens)if(screen.Bounds.Contains(target)&&screen.Bounds!=touchSurface){
                RestoreDeckTouchCursor(target.X,target.Y);break;
            }
        }else touchCursor.Cancel();
    }
    void CancelDeckTouch(){
        if(primaryDeckTouch!=0||legacyDeckTouch)CancelDrag();
        primaryDeckTouch=0;legacyDeckTouch=false;touchCursor.Cancel();
        // Owned pointer IDs survive a mode change until Windows ends the
        // corresponding contacts, ensuring no partially promoted click.
    }
    bool HandleDeckTouchMessage(ref Message m,out bool finishLegacy){
        finishLegacy=false;
        int message=m.Msg;
        if(message==WmPointerActivate){
            uint id=unchecked((uint)m.WParam.ToInt64())&0xffffU,type;
            if(DeckTouchActive&&GetDeckPointerType(id,out type)&&type==PtTouch){m.Result=(IntPtr)3;return true;}
            return false;
        }
        if(message==WmPointerDown||message==WmPointerUpdate||message==WmPointerUp||
            message==WmPointerEnter||message==WmPointerLeave||message==WmPointerCaptureChanged){
            uint wp=unchecked((uint)m.WParam.ToInt64()),id=wp&0xffffU,type;
            bool tracked=ownedTouchPointers.Contains(id);
            bool nativeTouch=GetDeckPointerType(id,out type)&&type==PtTouch;
            if(!tracked&&(!DeckTouchActive||!nativeTouch))return false;
            // Consume the entire touch sequence; DefWindowProc would otherwise
            // generate legacy mouse events for a touch contact.
            m.Result=IntPtr.Zero;
            Point screen=PointerScreenPoint(m.LParam.ToInt64());
            if(message==WmPointerDown){
                ownedTouchPointers.Add(id);hasDirectTouch=true;lastDirectTouchTick=Environment.TickCount;
                if(ownedTouchPointers.Count==1&&DeckTouchActive){
                    primaryDeckTouch=id;BeginTouchCursor(screen);
                    Point client=PointToClient(screen);
                    DeckPointerDown(new MouseEventArgs(MouseButtons.Left,1,client.X,client.Y,0));
                }else if(primaryDeckTouch!=0){
                    EndTouchCursor(lastDeckTouchPoint);CancelDeckTouch();
                }
                return true;
            }
            bool canceled=(wp>>16&PointerCanceled)!=0||message==WmPointerCaptureChanged||(message==WmPointerLeave&&tracked);
            if(primaryDeckTouch==id&&(canceled||!DeckTouchActive)){
                EndTouchCursor(lastDeckTouchPoint);CancelDeckTouch();
            }else if(primaryDeckTouch==id&&message==WmPointerUpdate){
                lastDeckTouchPoint=screen;
                Point client=PointToClient(screen);
                DeckPointerMove(new MouseEventArgs(MouseButtons.Left,0,client.X,client.Y,0));
            }else if(primaryDeckTouch==id&&message==WmPointerUp){
                primaryDeckTouch=0;lastDeckTouchPoint=screen;
                EndTouchCursor(screen);
                Point client=PointToClient(screen);
                DeckPointerUp(new MouseEventArgs(MouseButtons.Left,1,client.X,client.Y,0));
            }
            if(message==WmPointerUp||message==WmPointerCaptureChanged||canceled){
                ownedTouchPointers.Remove(id);hasDirectTouch=true;lastDirectTouchTick=Environment.TickCount;
            }
            return true;
        }
        // Fallback for a display/driver that supplies legacy touch-promoted
        // mouse messages. Physical mouse and pen messages remain untouched.
        if(message==WmMouseMoveTouch||message==WmLeftDownTouch||message==WmLeftUpTouch||message==WmLeftDoubleTouch){
            if((DeckTouchActive||legacyDeckTouch||ownedTouchPointers.Count!=0)&&TouchPromotedMouse(DeckMouseOrigin().ToInt64())){
                if(ownedTouchPointers.Count!=0||(hasDirectTouch&&unchecked((uint)(Environment.TickCount-lastDirectTouchTick))<=150)){
                    m.Result=IntPtr.Zero;return true;
                }
                if(DeckTouchActive&&(message==WmLeftDownTouch||message==WmLeftDoubleTouch)){
                    legacyDeckTouch=true;BeginTouchCursor(PointToScreen(PointerScreenPoint(m.LParam.ToInt64())));
                }else if(legacyDeckTouch&&message==WmMouseMoveTouch){
                    lastDeckTouchPoint=PointToScreen(PointerScreenPoint(m.LParam.ToInt64()));
                }else if(legacyDeckTouch&&message==WmLeftUpTouch){
                    lastDeckTouchPoint=PointToScreen(PointerScreenPoint(m.LParam.ToInt64()));
                    legacyDeckTouch=false;finishLegacy=true;
                }
            }
        }
        return false;
    }
}
