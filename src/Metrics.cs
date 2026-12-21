using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Management;

[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
partial class Orbit : Form {
 [DllImport("user32")] static extern bool SetProcessDPIAware();
 [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 [StructLayout(LayoutKind.Sequential)]
 struct MemoryStatus {
     public uint length, load;
     public ulong totalPhysical, availablePhysical, totalPage, availablePage,
         totalVirtual, availableVirtual, availableExtended;
 }
 [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus data);
 [DllImport("nvml.dll")] static extern int nvmlInit_v2();
 [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr device);
 [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr d,int sensor,out uint temp);
 [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr d,out uint power);
 [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr d,out ulong rates);
 [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(IntPtr d,[Out] ulong[] mem);
 const double GB=1073741824.0;
 static Color C(string s){return ColorTranslator.FromHtml("#"+s);}
 Color ink=C("F2F6FF"),dim=C("B8C5D6"),gold=C("5DE5C2"),line=C("293146"),panel=C("141828");
 Graphics g; Dictionary<string,Font> fonts=new Dictionary<string,Font>();
 class Data {
 public double cpu=-1,gpu=-1,ram=-1,total,vr=-1,vt,heat=-1,power=-1,down=-1,up=-1,ping=-1;
 public string net="Connecting",health="Checking drives",gpuSource="GPU";
 public string[] driveNames=new string[0];
 public double[] free={-1,-1},size={0,0}; public DateTime stamp;
 }
 Data d=new Data(); List<Data> history=new List<Data>();
 IntPtr dev; long idle0,total0,rx,tx; double last;
 volatile bool nvidiaReady;
 Stopwatch watch=Stopwatch.StartNew();
 string adapter="";
 volatile string health="Checking drives";
 System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer();
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 string fpsText="— FPS";
 volatile uint target;
 Process monitor;
 string session="OrbitCommunityFPS"+Process.GetCurrentProcess().Id;
 class Frame {public double t;public string chain;public uint id;}
 List<Frame> frames=new List<Frame>();
 ProcessStartInfo MonitorInfo(string args){return new ProcessStartInfo(frameTool,"--session_name "+session+" "+args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};}
 void StartFrames(){
 if(string.IsNullOrEmpty(frameTool)||!File.Exists(frameTool))return;
 try{
 monitor=new Process{StartInfo=MonitorInfo("--output_stdout --no_console_stats")};
 monitor.OutputDataReceived+=(sender,e)=>{
 if(e.Data==null||target==0)return;
 var row=e.Data.Split(',');uint id;double t;
 if(row.Length<11||!uint.TryParse(row[1],out id)||id!=target||!double.TryParse(row[8],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out t))return;
 lock(frames){frames.Add(new Frame{t=t,id=id,chain=row[2]});if(frames.Count>6000)frames.RemoveRange(0,3000);}
 };
 monitor.Start();monitor.BeginOutputReadLine();monitor.BeginErrorReadLine();
 }catch{monitor=null;}}
 void StopFrames(){
 try{if(monitor!=null&&!monitor.HasExited){using(var stop=Process.Start(MonitorInfo("--terminate_existing_session")))stop.WaitForExit(1500);if(!monitor.WaitForExit(1000))monitor.Kill();}}catch{}}
 void UpdateFrames(){
 uint id=0;
 try{GetWindowThreadProcessId(GetForegroundWindow(),out id);
 using(var p=Process.GetProcessById((int)id)){
 if(id==Process.GetCurrentProcess().Id||new[]{"explorer","dwm","ApplicationFrameHost","ShellExperienceHost","SearchHost"}.Contains(p.ProcessName,StringComparer.OrdinalIgnoreCase))id=0;}
 }catch{id=0;}
 fpsText="— FPS";
 lock(frames){
 if(target!=id){target=id;frames.Clear();return;}
 if(frames.Count==0)return;
 var best=frames.Where(v=>v.id==id).GroupBy(v=>v.chain).OrderByDescending(x=>x.Count()).FirstOrDefault();
 frames.Clear();if(best==null)return;
 double end=best.Max(f=>f.t);var recent=best.Where(f=>f.t>=end-1000).ToArray();
 double span=end-recent.Min(f=>f.t);
 if(span>150&&recent.Length>=3)fpsText=Math.Round((recent.Length-1)*1000/span)+" FPS";
 }}
 void Check(){
 while(true){
 try{using(var q=new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage","SELECT HealthStatus FROM MSFT_PhysicalDisk")){
 var v=q.Get().Cast<ManagementObject>().Select(x=>Convert.ToInt32(x["HealthStatus"])).ToArray();
 health=v.Length==0?"Health unavailable":v.All(x=>x==0)?v.Length+" drives healthy":"Check drive health";}}catch{health="Health unavailable";}
Thread.Sleep(60000);}}
 void Sample(){
 try{if(nvmlInit_v2()==0)nvidiaReady=nvmlDeviceGetHandleByIndex_v2(0,out dev)==0;}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
 while(true){
 double now=watch.Elapsed.TotalSeconds,elapsed=now-last;
 Data n=new Data();n.health=health;
 long i,k,u;if(GetSystemTimes(out i,out k,out u)){long t=k+u;if(total0>0&&t>total0)n.cpu=Math.Max(0,100.0*(t-total0-i+idle0)/(t-total0));idle0=i;total0=t;}
 var mem=new MemoryStatus{length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};
 if(GlobalMemoryStatusEx(ref mem)){n.total=mem.totalPhysical/GB;n.ram=(mem.totalPhysical-mem.availablePhysical)/GB;}
 int source=gpuMode;
 if(nvidiaReady&&(source==0||source==2))try{ulong rates;uint temp,mw;ulong[] v=new ulong[3];
 n.gpuSource="GPU • NVIDIA";
 if(nvmlDeviceGetUtilizationRates(dev,out rates)==0)n.gpu=(uint)rates;
 if(nvmlDeviceGetTemperature(dev,0,out temp)==0)n.heat=temp;
 if(nvmlDeviceGetPowerUsage(dev,out mw)==0)n.power=mw/1000.0;
 if(nvmlDeviceGetMemoryInfo(dev,v)==0){n.vr=v[2]/GB;n.vt=v[0]/GB;}}catch{}
 if(source==1||(source==0&&n.gpu<0)){n.gpu=engine;n.gpuSource="GPU • WINDOWS";n.heat=n.power=n.vr=-1;}
 n.driveNames=drives;
 for(int j=0;j<n.driveNames.Length;j++)try{DriveInfo drive=new DriveInfo(n.driveNames[j]);n.free[j]=drive.AvailableFreeSpace/GB;n.size[j]=drive.TotalSize/GB;}catch{}
 try{
 string network=networkId;
 var nic=NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.OperationalStatus==OperationalStatus.Up&&
     (network!=""?x.Id==network:x.GetIPProperties().GatewayAddresses.Any(y=>y.Address.AddressFamily==AddressFamily.InterNetwork)))
     .OrderByDescending(x=>x.Speed).FirstOrDefault();
 if(nic!=null){var stats=nic.GetIPStatistics();n.net=nic.Name;if(adapter==nic.Id&&elapsed>0){n.down=(stats.BytesReceived-rx)*8e-6/elapsed;n.up=(stats.BytesSent-tx)*8e-6/elapsed;}
 rx=stats.BytesReceived;tx=stats.BytesSent;adapter=nic.Id;
 if(routerPing){
     var gateway=nic.GetIPProperties().GatewayAddresses.FirstOrDefault(y=>y.Address.AddressFamily==AddressFamily.InterNetwork);
     if(gateway!=null)using(var p=new Ping()){var reply=p.Send(gateway.Address,300);if(reply.Status==IPStatus.Success)n.ping=reply.RoundtripTime;}
 }
 }else{n.net="Offline";adapter="";}}catch{n.net="Unavailable";adapter="";}
 last=now;n.stamp=DateTime.Now;
 try{BeginInvoke((Action)(()=>{d=n;history.Add(n);if(history.Count>60)history.RemoveAt(0);}));}catch{return;}
 Thread.Sleep(Math.Max(50,interval-(int)((watch.Elapsed.TotalSeconds-now)*1000)));}}
 void Box(int x,int y,int w,int h,Color c){using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);}
 void T(string text,int x,int y,int sz,Color c,bool bold=false,bool right=false,bool center=false){
 string key=sz+"_"+bold;if(!fonts.ContainsKey(key))fonts[key]=new Font("Segoe UI",sz,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
 using(var brush=new SolidBrush(c))using(var sf=new StringFormat()){sf.Alignment=center?StringAlignment.Center:right?StringAlignment.Far:StringAlignment.Near;sf.FormatFlags=StringFormatFlags.NoWrap;g.DrawString(text,fonts[key],brush,new PointF(x,y),sf);}}
}
