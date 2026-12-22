using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class OrbitTouchPreview {
    [STAThread] static void Main(){Orbit.RunTouchPreview();}
}

partial class Orbit {
    [StructLayout(LayoutKind.Sequential)]
    struct TouchPoint {
        internal int X,Y;
        internal TouchPoint(Point point){X=point.X;Y=point.Y;}
    }
    [StructLayout(LayoutKind.Sequential)]
    struct TouchRect {
        internal int Left,Top,Right,Bottom;
        internal TouchRect(Point point){
            Left=point.X-2;Top=point.Y-2;Right=point.X+2;Bottom=point.Y+2;
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct NativePointerInfo {
        internal uint Type,Id,Frame,Flags;
        internal IntPtr Source,Target;
        internal TouchPoint Pixel,Himetric,PixelRaw,HimetricRaw;
        internal uint Time,History;
        internal int InputData;
        internal uint Keys;
        internal ulong Performance;
        internal uint ButtonChange;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct NativeTouchInfo {
        internal NativePointerInfo Pointer;
        internal uint Flags,Mask;
        internal TouchRect Contact,RawContact;
        internal uint Orientation,Pressure;
    }

    [DllImport("user32.dll",SetLastError=true)]
    static extern bool InitializeTouchInjection(uint maxContacts,uint feedbackMode);
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool InjectTouchInput(uint contactCount,[In] NativeTouchInfo[] contacts);
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool GetPointerType(uint pointerId,out uint pointerType);

    const uint NativeTouch=2,TouchDown=0x10006,TouchUpdate=0x20006,TouchUp=0x40000;

    sealed class NativeTouchTrace : NativeWindow,IDisposable {
        internal int Downs,Updates,Ups;
        internal NativeTouchTrace(Control control){AssignHandle(control.Handle);}
        protected override void WndProc(ref Message message){
            uint type;
            if((message.Msg==0x245||message.Msg==0x246||message.Msg==0x247)&&
                GetPointerType((uint)(message.WParam.ToInt64()&0xffff),out type)&&type==NativeTouch){
                if(message.Msg==0x246)Downs++;
                else if(message.Msg==0x245)Updates++;
                else Ups++;
            }
            base.WndProc(ref message);
        }
        public void Dispose(){ReleaseHandle();}
    }

    static void TouchRequire(bool condition,string message){
        if(!condition)throw new InvalidOperationException(message);
    }

    static void PumpTouch(int ms){
        var watch=Stopwatch.StartNew();
        do{Application.DoEvents();Thread.Sleep(5);}while(watch.ElapsedMilliseconds<ms);
    }

    static void NativeContact(Point point,uint flags){
        var input=new NativeTouchInfo{
            Pointer=new NativePointerInfo{Type=NativeTouch,Id=1,Flags=flags,Pixel=new TouchPoint(point)},
            Mask=7,Contact=new TouchRect(point),Orientation=90,Pressure=512
        };
        for(int i=0;i<3;i++){
            if(InjectTouchInput(1,new[]{input}))return;
            int error=Marshal.GetLastWin32Error();
            if(error!=21||i==2)throw new System.ComponentModel.Win32Exception(error,"InjectTouchInput Win32 "+error+" flag "+flags+" at "+point+"; structure sizes "+Marshal.SizeOf(typeof(NativePointerInfo))+"/"+Marshal.SizeOf(typeof(NativeTouchInfo)));
            Thread.Sleep(4);
        }
    }

    static Point ScreenCenter(Control ctl,Rectangle client){
        var p=ctl.PointToScreen(new Point(client.Left+client.Width/2,client.Top+client.Height/2));
        TouchRequire(SystemInformation.VirtualScreen.Contains(p),"Touch coordinate was outside the simulated desktop.");
        return p;
    }
    static void NativeTap(Control ctl,Rectangle client){
        Point p=ScreenCenter(ctl,client);
        NativeContact(p,TouchDown);PumpTouch(50);
        NativeContact(p,TouchUpdate);PumpTouch(30);
        NativeContact(p,TouchUp);PumpTouch(70);
    }
    static void NativeDrag(Control ctl,Rectangle from,Rectangle to){
        Point a=ScreenCenter(ctl,from),b=ScreenCenter(ctl,to);
        NativeContact(a,TouchDown);PumpTouch(55);
        for(int i=1;i<=6;i++){
            Point p=new Point(a.X+(b.X-a.X)*i/6,a.Y+(b.Y-a.Y)*i/6);
            NativeContact(p,TouchUpdate);PumpTouch(35);
        }
        NativeContact(b,TouchUp);PumpTouch(100);
    }

    public static void RunTouchPreview(){
        SetProcessDPIAware();
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        TouchRequire(SystemInformation.UserInteractive,"Windows runner does not expose an interactive desktop.");
        if(!InitializeTouchInjection(1,3))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"InitializeTouchInjection");
        string temp=Path.Combine(Path.GetTempPath(),"OrbitNativeTouch-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try{
            using(var form=new Orbit()){
                form.config=Path.Combine(temp,"deck-pages-v3.txt");
                form.checkOrbitUpdates=false;form.gpuMode=3;form.routerPing=false;
                form.drives=new string[0];
                form.profiles=new[]{"Home","Studio"};
                form.tiles=EmptyPage().Concat(EmptyPage()).ToArray();
                var first=new Tile("Clock","First"){alignment=TileAlignment.Center,subtitle="Sample",fontSize=20};
                var second=new Tile("CPU load","Second");
                form.tiles[0]=first;form.tiles[1]=second;
                string hit=Path.Combine(temp,"tap.txt");
                string action=Path.Combine(temp,"tap.cmd");
                File.WriteAllText(action,"@echo off\r\necho pass > \""+hit+"\"\r\n");
                form.tiles[4]=new Tile("Run script","Tap test",action);
                var desktop=Screen.PrimaryScreen.WorkingArea;
                TouchRequire(desktop.Width>=760&&desktop.Height>=510,"Windows runner desktop is too small for the native touch test.");
                form.StartPosition=FormStartPosition.Manual;
                form.ClientSize=new Size(Math.Min(1120,desktop.Width-30),Math.Min(640,desktop.Height-30));
                form.Location=new Point(desktop.X+10,desktop.Y+10);form.TopMost=true;
                using(var trace=new NativeTouchTrace(form)){
                    form.Show();form.Activate();PumpTouch(400);
                    using(var graphics=form.CreateGraphics())
                        Console.WriteLine("Interactive Windows desktop: {0}, Orbit {1}, {2} DPI",
                            desktop.Size,form.ClientSize,graphics.DpiX);
                    TouchRequire(GetForegroundWindow()==form.Handle,"The isolated Orbit window did not receive foreground focus.");

                    NativeTap(form,form.HeaderButton(1));
                    TouchRequire(form.deck,"A native touch tap did not open the Deck.");
                    var pages=form.FooterLayout();
                    NativeTap(form,pages.Tabs[1]);
                    TouchRequire(form.bank==1,"A native touch tap did not open the second Deck page.");
                    NativeTap(form,form.FooterLayout().Tabs[0]);
                    TouchRequire(form.bank==0,"A native touch tap did not restore Home.");
                    NativeTap(form,form.Cell(2));
                    TouchRequire(Application.OpenForms.Count==1&&form.tiles[2].kind=="",
                        "A blank Deck slot was not inert in normal mode.");
                    NativeDrag(form,form.Cell(0),form.Cell(1));
                    TouchRequire(form.tiles[0]==first&&form.tiles[1]==second&&!File.Exists(form.config),
                        "A native normal-mode drag reordered the Deck.");

                    NativeTap(form,form.HeaderButton(3));
                    TouchRequire(form.editing,"A native touch tap did not enter Edit.");
                    NativeDrag(form,form.Cell(0),form.Cell(1));
                    TouchRequire(form.tiles[0]==second&&form.tiles[1]==first,
                        "An Edit-mode native touch drag did not swap occupied slots.");
                    NativeDrag(form,form.Cell(1),form.Cell(2));
                    TouchRequire(form.tiles[1].kind==""&&form.tiles[2]==first&&File.Exists(form.config),
                        "An Edit-mode native touch drag did not move the full button into a blank slot.");
                    string snapshot=first.Encode();
                    form.ReadDeckPages(File.ReadAllLines(form.config));
                    TouchRequire(form.tiles[2].Encode()==snapshot,"Touch reordering did not persist the complete styled tile.");
                    NativeTap(form,form.HeaderButton(3));
                    TouchRequire(!form.editing,"A native touch tap did not leave Edit.");
                    NativeTap(form,form.Cell(4));
                    for(int i=0;i<20&&!File.Exists(hit);i++)PumpTouch(50);
                    TouchRequire(File.Exists(hit),"A native touch tap did not execute its isolated test button.");

                    form.Activate();PumpTouch(150);
                    bool observedSettings=false;
                    using(var close=new System.Windows.Forms.Timer{Interval=60}){
                        close.Tick+=(s,e)=>{
                            var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Orbit preferences");
                            if(dialog==null)return;
                            close.Stop();
                            observedSettings=dialog.Controls.OfType<ComboBox>().Any();
                            dialog.Close();
                        };
                        close.Start();NativeTap(form,form.SettingsButton());close.Stop();
                    }
                    TouchRequire(observedSettings,"Native touch did not open the actual Settings dialog.");
                    TouchRequire(trace.Downs>0&&trace.Updates>0&&trace.Ups>0,
                        "Native WM_POINTER touch down/update/up messages were not observed.");
                    Console.WriteLine("Native WM_POINTER touch events: down={0}, update={1}, up={2}",
                        trace.Downs,trace.Updates,trace.Ups);
                    Console.WriteLine("PASS: native taps (Deck, page tabs, normal blank, Edit, launcher, Settings), native drag and v3 persistence.");
                    form.Close();
                }
            }
        }finally{Directory.Delete(temp,true);}
    }
}
