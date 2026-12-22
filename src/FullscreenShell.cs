using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Orbit {
    // Tell Explorer which of our own HWNDs is intentionally fullscreen. The
    // Shell owns the taskbar and its z-order; do not hide, move, or resize it.
    // MarkFullscreenWindow is more reliable than the Shell's rectangle heuristic:
    // https://learn.microsoft.com/windows/win32/api/shobjidl_core/nf-shobjidl_core-itaskbarlist2-markfullscreenwindow
    readonly FullscreenShellMark fullscreenMark=new FullscreenShellMark(TryMarkShellFullscreen);
    static readonly uint taskbarCreatedMessage=RegisterWindowMessage("TaskbarCreated");
    static readonly uint taskbarButtonCreatedMessage=RegisterWindowMessage("TaskbarButtonCreated");

    internal static bool FullscreenShellEligible(bool fullscreen,bool visible,bool borderless,bool stopping,
        Rectangle actual,Rectangle selectedMonitor){
        return fullscreen&&visible&&borderless&&!stopping&&selectedMonitor.Width>0&&selectedMonitor.Height>0&&actual==selectedMonitor;
    }

    // Keep a mark only on the current live handle. A failed Shell call is safe
    // and can be retried on a later relevant event, never in the sampling loop.
    internal sealed class FullscreenShellMark {
        readonly Func<IntPtr,bool,bool> report;
        IntPtr hwnd;
        bool marked;
        internal FullscreenShellMark(Func<IntPtr,bool,bool> report){this.report=report;}
        internal void Update(IntPtr current,bool desired,bool refresh){
            if(current!=hwnd){
                // Recreated WinForms handles have lost the old per-HWND mark.
                hwnd=current;marked=false;
            }
            if(hwnd==IntPtr.Zero)return;
            if(desired?marked&&!refresh:!marked)return;
            if(report(hwnd,desired))marked=desired;
        }
        internal void ForgetDestroyedHandle(){hwnd=IntPtr.Zero;marked=false;}
        internal void Clear(){
            if(marked&&hwnd!=IntPtr.Zero)report(hwnd,false);
            ForgetDestroyedHandle();
        }
    }

    void InitializeFullscreenShell(){
        HandleCreated+=(s,e)=>QueueDisplayCheck(true);
        HandleDestroyed+=(s,e)=>{
            fullscreenMark.ForgetDestroyedHandle();
            displayCheckQueued=false;fullscreenRefreshQueued=false;
        };
        FormClosed+=(s,e)=>fullscreenMark.Clear();
    }

    void ObserveFullscreenShellMessage(int message){
        if(message==0x007E||message==0x02E0|| // WM_DISPLAYCHANGE, WM_DPICHANGED
            (taskbarCreatedMessage!=0&&message==taskbarCreatedMessage)||
            (taskbarButtonCreatedMessage!=0&&message==taskbarButtonCreatedMessage))
            QueueDisplayCheck(true);
    }

    void SyncFullscreenTaskbar(bool refresh=false){
        if(!runtimeStarted||!IsHandleCreated||IsDisposed)return;
        var display=SelectedDisplay();
        if(display==null&&savedDisplay=="")display=Screen.FromHandle(Handle);
        bool desired=FullscreenShellEligible(full,RenderingVisible,FormBorderStyle==FormBorderStyle.None,closing,
            Bounds,display==null?Rectangle.Empty:display.Bounds);
        fullscreenMark.Update(Handle,desired,refresh);
    }

    internal static bool TryMarkShellFullscreen(IntPtr hwnd,bool isFullscreen){
        if(hwnd==IntPtr.Zero)return false;
        object shell=null;
        try{
            // CLSID_TaskbarList and ITaskbarList2 from Shobjidl.h. Declare all
            // inherited ITaskbarList methods in order for the native vtable.
            var cls=Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11D0-958A-006097C9A090"));
            if(cls==null)return false;
            shell=Activator.CreateInstance(cls);
            var list=(ITaskbarList2)shell;
            return list.HrInit()>=0&&list.MarkFullscreenWindow(hwnd,isFullscreen)>=0;
        }catch(COMException){return false;}
         catch(InvalidCastException){return false;}
         catch(InvalidOperationException){return false;}
         catch(UnauthorizedAccessException){return false;}
         catch(PlatformNotSupportedException){return false;}
        finally{
            if(shell!=null&&Marshal.IsComObject(shell))Marshal.ReleaseComObject(shell);
        }
    }

    [ComImport,Guid("602D4995-B13A-429B-A66E-1935E44F4317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITaskbarList2 {
        [PreserveSig] int HrInit();
        [PreserveSig] int AddTab(IntPtr hwnd);
        [PreserveSig] int DeleteTab(IntPtr hwnd);
        [PreserveSig] int ActivateTab(IntPtr hwnd);
        [PreserveSig] int SetActiveAlt(IntPtr hwnd);
        [PreserveSig] int MarkFullscreenWindow(IntPtr hwnd,[MarshalAs(UnmanagedType.Bool)] bool fullscreen);
    }

    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
}
