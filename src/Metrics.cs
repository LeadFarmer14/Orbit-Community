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
 Color ink=C("F2F6FF"),dim=C("B8C5D6"),gold=C("EBC452"),line=C("293346"),panel=C("141827");
 Graphics g; Dictionary<string,Font> fonts=new Dictionary<string,Font>();
 class Data {
 public double cpu=-1,gpu=-1,ram=-1,total,vr=-1,vt,heat=-1,power=-1,down=-1,up=-1,ping=-1;
 public string net="Connecting",health="Checking drives",gpuSource="GPU",gpuModel="";
 public string[] driveNames=new string[0];
 public double[] free={-1,-1},size={0,0};
 }
 Data d=new Data(); readonly List<Data> history=new List<Data>(60);
 readonly System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer();
 readonly AutoResetEvent sampleWake=new AutoResetEvent(false);
 volatile bool closing;
 bool runtimeStarted;
 bool resourcesDisposed;
 [Flags] enum Reading {None=0,Cpu=1,Memory=2,Gpu=4,Temperature=8,GpuDetails=16,Network=32,FirstDrive=64,SecondDrive=128,Health=256,Fps=512}
 const Reading Drives=Reading.FirstDrive|Reading.SecondDrive;
 const Reading Dashboard=Reading.Cpu|Reading.Memory|Reading.Gpu|Reading.Temperature|Reading.GpuDetails|Reading.Network|Drives|Reading.Health|Reading.Fps;
 static Reading WidgetReading(string kind){
  switch(kind){
   case "CPU load":return Reading.Cpu;
   case "GPU load":return Reading.Gpu;
   case "GPU temperature":return Reading.Temperature;
   case "Memory used":return Reading.Memory;
   case "Live FPS":return Reading.Fps;
   case "First drive free":return Reading.FirstDrive;
   case "Second drive free":return Reading.SecondDrive;
   case "Download speed":case "Upload speed":return Reading.Network;
   default:return Reading.None;
  }
 }
 Reading NeededReadings(bool visible){
  if(!visible)return Reading.None;
  if(!deck)return DashboardNeededReadings();
  Reading needed=Reading.None;
  for(int i=0;i<24;i++)needed|=WidgetReading(tiles[bank*24+i].kind);
  return needed;
 }
 // Only the chart viewport moves. The history and numeric readings remain real samples.
 readonly System.Windows.Forms.Timer graphTimer=new System.Windows.Forms.Timer{Interval=30};
 readonly Stopwatch graphClock=new Stopwatch();
 Data outgoing;
 int graphDuration;
 float graphPhase=1;
 Rectangle graphStrip;
 void AppendReading(Data sample){
    outgoing=history.Count==60?history[0]:null;
    if(outgoing!=null)history.RemoveAt(0);
    history.Add(sample);
    graphDuration=interval;
    graphPhase=history.Count>1?0:1;
    graphClock.Restart();
    RefreshGraphTimer();
 }
 void RefreshGraphTimer(){
    bool active=RenderingVisible&&!deck&&DashboardStock&&!closing&&orbitModalDepth==0;
    if(!active){graphPhase=1;outgoing=null;}
    graphTimer.Enabled=active&&graphPhase<1;
 }
 void AdvanceGraph(){
    graphPhase=Math.Min(1,graphClock.ElapsedMilliseconds/(float)Math.Max(1,graphDuration));
    if(graphPhase>=1){outgoing=null;graphTimer.Stop();}
    if(!graphStrip.IsEmpty)Invalidate(graphStrip);
 }
 bool RenderingVisible {get{return Visible&&WindowState!=FormWindowState.Minimized;}}
 sealed class ReadPlan {
  internal readonly Reading Mask;
  internal readonly string Adapter;
  internal readonly bool Ping;
  internal readonly int Gpu,Interval;
  internal readonly string[] Disks;
  internal ReadPlan(Reading mask,string adapter,bool ping,int gpu,int interval,string[] disks){
   Mask=mask;Adapter=adapter;Ping=ping;Gpu=gpu;Interval=interval;Disks=disks;
  }
 }
 sealed class SampleResult {
  internal readonly ReadPlan Plan;
  internal readonly Data Data;
  internal SampleResult(ReadPlan plan,Data data){Plan=plan;Data=data;}
 }
 volatile ReadPlan readPlan;
 SampleResult pendingSample;
 static bool Has(Reading mask,Reading bits){return (mask&bits)!=0;}
 void RefreshWork(){
  if(closing)return;
  RefreshDashboardToolbar();
  RefreshAdvancedDemand();
  if(!runtimeStarted)return;
  RefreshTouchProtection();
  SyncOrbitHotkeys();
  bool shown=RenderingVisible;
  RefreshGraphTimer();
  RefreshFestiveTimer();
  RefreshDeckMedia(DeckMediaShown());
  if(shown&&!deck)QueueHardwareDiscovery();
  Reading needed=NeededReadings(shown);
  UpdateFrameVisibility(Has(needed,Reading.Fps));
  Reading mask=needed&~Reading.Fps;
  if(gpuMode==3)mask&=~(Reading.Gpu|Reading.Temperature|Reading.GpuDetails);
  else if(gpuMode==1)mask&=~(Reading.Temperature|Reading.GpuDetails);
  if(drives.Length==0)mask&=~(Drives|Reading.Health);
  else if(drives.Length<2)mask&=~Reading.SecondDrive;
  var old=readPlan;
  if(old==null||old.Mask!=mask||old.Adapter!=networkId||old.Ping!=routerPing||old.Gpu!=gpuMode||old.Interval!=interval||old.Disks!=drives){
   if(old!=null&&((old.Mask&~mask)!=Reading.None||old.Gpu!=gpuMode))d=new Data();
   readPlan=new ReadPlan(mask,networkId,routerPing,gpuMode,interval,drives);
   sampleWake.Set();
  }
  clock.Interval=shown?1000:5000;
 }
 void SamplingTick(){
  RefreshWork();
  if(RenderingVisible){
   var latest=Interlocked.Exchange(ref pendingSample,null);
   var plan=readPlan;
   var previous=d;
   bool sampled=latest!=null&&latest.Plan==plan;
   if(sampled){
    d=latest.Data;
    if(!deck)AppendReading(d);
   }
   string oldFps=fpsText,oldFrameDetail=frameDetail;
   UpdateFrames();
   bool fpsChanged=fpsText!=oldFps||frameDetail!=oldFrameDetail;
   Invalidate(HeaderClockBounds());
   PollAdvancedSensors();
   if(!deck){
    InvalidateDashboardWidgets(previous,sampled,fpsChanged);
    if(DashboardEditing&&note.Length>0&&DateTime.Now>=until){note="";Invalidate(new Rectangle(0,H-FooterHeight,W,FooterHeight));}
    if(fpsChanged)Invalidate(new Rectangle(W/2-130,H-FooterHeight,260,FooterHeight));
   }else{
    for(int i=0;i<24;i++){
     string kind=tiles[bank*24+i].kind;
     Reading reading=WidgetReading(kind);
     if(kind=="Clock"||(reading==Reading.Fps?fpsChanged:sampled&&Value(kind,previous)!=Value(kind,d)))Invalidate(Cell(i));
    }
    if(note.Length>0&&DateTime.Now>=until){
     note="";
     Invalidate(new Rectangle(0,H-FooterHeight,W,FooterHeight));
    }
   }
  }
  CheckForOrbitUpdate();TryApplyOrbitUpdate();
 }
 [DllImport("nvml.dll")] static extern int nvmlShutdown();
 void Sample(){
  bool nvmlInitialized=false,nvmlTried=false;
  IntPtr device=IntPtr.Zero;
  string gpuModel="";
  var vram=new ulong[3];
  var watch=Stopwatch.StartNew();
  long idle=0,total=0,rx=0,tx=0,networkAt=0,nextAdapter=0,nextDisk=0,nextHealth=0,nextPing=0,nextEngine=0;
  bool haveCpu=false,haveNetwork=false;
  string previousAdapter="",health="Checking drives";
  int engine=-1;
  double ping=-1;
  var free=new[]{-1.0,-1.0};var size=new double[2];
  NetworkInterface nic=null;
  ReadPlan previous=null;
  try{
   while(!closing){
    var plan=readPlan;
    if(plan==null||plan.Mask==Reading.None){
     haveCpu=haveNetwork=false;nic=null;nextAdapter=nextPing=0;
     previous=plan;
     sampleWake.WaitOne();
     continue;
    }
    long now=watch.ElapsedMilliseconds;
    Reading mask=plan.Mask;
    if(previous==null||previous.Adapter!=plan.Adapter||!Has(previous.Mask,Reading.Network)){
     nic=null;nextAdapter=nextPing=0;haveNetwork=false;ping=-1;previousAdapter="";
    }
    if(previous==null||previous.Disks!=plan.Disks||((mask&Drives)&~previous.Mask)!=Reading.None)nextDisk=0;
    if(previous==null||previous.Gpu!=plan.Gpu){nextEngine=0;engine=-1;}
    if(!Has(mask,Reading.Cpu))haveCpu=false;
    if(!Has(mask,Reading.Network))haveNetwork=false;
    if(previous==null||previous.Ping!=plan.Ping)nextPing=0;
    previous=plan;
    var n=new Data();
    if(Has(mask,Reading.Cpu)){
     long i,k,u;
     if(GetSystemTimes(out i,out k,out u)){
      long t=k+u;
      if(haveCpu&&t>total)n.cpu=Math.Max(0,Math.Min(100,100.0*(t-total-i+idle)/(t-total)));
      idle=i;total=t;haveCpu=true;
     }
    }
    if(Has(mask,Reading.Memory)){
     var mem=new MemoryStatus{length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};
     if(GlobalMemoryStatusEx(ref mem)){n.total=mem.totalPhysical/GB;n.ram=(mem.totalPhysical-mem.availablePhysical)/GB;}
    }
    if(Has(mask,Reading.Gpu|Reading.Temperature|Reading.GpuDetails)){
     if(!nvmlTried&&(plan.Gpu==0||plan.Gpu==2)){
      nvmlTried=true;
      try{nvmlInitialized=nvmlInit_v2()==0;if(nvmlInitialized&&nvmlDeviceGetHandleByIndex_v2(0,out device)!=0)device=IntPtr.Zero;}
      catch(DllNotFoundException){}catch(EntryPointNotFoundException){}catch(BadImageFormatException){}
      if(device!=IntPtr.Zero)gpuModel=ReadNvmlModel(device);
     }
     if(device!=IntPtr.Zero&&(plan.Gpu==0||plan.Gpu==2)){
      n.gpuSource="GPU • NVIDIA";
      try{
       ulong rates;uint temp,mw;
       if(Has(mask,Reading.Gpu)&&nvmlDeviceGetUtilizationRates(device,out rates)==0){n.gpu=(uint)rates;n.gpuModel=gpuModel;}
       if(Has(mask,Reading.Temperature)&&nvmlDeviceGetTemperature(device,0,out temp)==0)n.heat=temp;
       if(Has(mask,Reading.GpuDetails)){
        if(nvmlDeviceGetPowerUsage(device,out mw)==0)n.power=mw/1000.0;
        if(nvmlDeviceGetMemoryInfo(device,vram)==0){n.vr=vram[2]/GB;n.vt=vram[0]/GB;}
       }
      }catch(EntryPointNotFoundException){}
     }
     if(Has(mask,Reading.Gpu)&&n.gpu<0&&(plan.Gpu==0||plan.Gpu==1)){
      if(now>=nextEngine&&!closing&&readPlan==plan){engine=ReadEngine();nextEngine=watch.ElapsedMilliseconds+(engine<0?30000:5000);}
      n.gpu=engine;n.gpuSource="GPU • WINDOWS";
     }
    }
    if(closing||readPlan!=plan)continue;
    if(Has(mask,Drives)){
     if(now>=nextDisk){
      nextDisk=now+15000;
      for(int j=0;j<2;j++){
       free[j]=-1;size[j]=0;
       var bit=j==0?Reading.FirstDrive:Reading.SecondDrive;
       if(j>=plan.Disks.Length||!Has(mask,bit))continue;
       try{var drive=new DriveInfo(plan.Disks[j]);free[j]=drive.AvailableFreeSpace/GB;size[j]=drive.TotalSize/GB;}catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
      }
     }
     n.driveNames=plan.Disks;Array.Copy(free,n.free,2);Array.Copy(size,n.size,2);
    }
    if(Has(mask,Reading.Health)){
     if(now>=nextHealth){health=ReadHealth();nextHealth=watch.ElapsedMilliseconds+60000;}
     n.health=health;
    }
    if(closing||readPlan!=plan)continue;
    if(Has(mask,Reading.Network)){
     try{
      if(now>=nextAdapter){
       var selected=NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.OperationalStatus==OperationalStatus.Up&&
        (plan.Adapter!=""?x.Id==plan.Adapter:x.GetIPProperties().GatewayAddresses.Any(y=>y.Address.AddressFamily==AddressFamily.InterNetwork)))
        .OrderByDescending(x=>x.Speed).FirstOrDefault();
       string id=selected==null?"":selected.Id;
       if(id!=previousAdapter){haveNetwork=false;nextPing=0;ping=-1;previousAdapter=id;}
       nic=selected;nextAdapter=now+15000;
      }
      if(nic!=null){
       var stats=nic.GetIPStatistics();
       long at=watch.ElapsedMilliseconds;
       n.net=nic.Name;
       if(haveNetwork&&at>networkAt&&stats.BytesReceived>=rx&&stats.BytesSent>=tx){
        n.down=(stats.BytesReceived-rx)*.008/(at-networkAt);n.up=(stats.BytesSent-tx)*.008/(at-networkAt);
       }
       rx=stats.BytesReceived;tx=stats.BytesSent;networkAt=at;haveNetwork=true;
       if(plan.Ping){
        if(now>=nextPing){
         nextPing=now+5000;ping=-1;
         var gateway=nic.GetIPProperties().GatewayAddresses.FirstOrDefault(y=>y.Address.AddressFamily==AddressFamily.InterNetwork);
         if(gateway!=null)using(var p=new Ping()){var reply=p.Send(gateway.Address,300);if(reply.Status==IPStatus.Success)ping=reply.RoundtripTime;}
        }
        n.ping=ping;
       }
      }else n.net="Offline";
     }catch(NetworkInformationException){n.net="Unavailable";nic=null;haveNetwork=false;nextAdapter=now+15000;}
      catch(PingException){ping=-1;}
      catch(InvalidOperationException){n.net="Unavailable";nic=null;haveNetwork=false;nextAdapter=now+15000;}
    }
    if(!closing&&readPlan==plan)Interlocked.Exchange(ref pendingSample,new SampleResult(plan,n));
    sampleWake.WaitOne((int)Math.Max(50,plan.Interval-(watch.ElapsedMilliseconds-now)));
   }
  }finally{
   if(nvmlInitialized)try{nvmlShutdown();}catch(EntryPointNotFoundException){}
   sampleWake.Dispose();
  }
 }
 static string ReadHealth(){
  try{
   int count=0;bool healthy=true;
   using(var q=new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage","SELECT HealthStatus FROM MSFT_PhysicalDisk"))
   using(var rows=q.Get()){
    foreach(ManagementObject disk in rows)using(disk){count++;healthy&=Convert.ToInt32(disk["HealthStatus"])==0;}
   }
   return count==0?"Health unavailable":healthy?count+" drives healthy":"Check drive health";
  }catch{return "Health unavailable";}
 }
 void ReleaseRuntime(){
  if(resourcesDisposed)return;
  resourcesDisposed=true;closing=true;advancedDemand=false;ReleaseBundledSensors();
  fullscreenMark.Clear();
  DisposeDeckTouch();
  clock.Dispose();
  festiveTimer.Dispose();
  if(runtimeStarted){try{sampleWake.Set();}catch(ObjectDisposedException){}}
  else sampleWake.Dispose();
  frameDemand=new FrameDemand("");
  lock(frameLifecycle){StopFrames();}
  foreach(var font in fonts.Values)font.Dispose();
  DisposeDeckMedia();
  if(orbitIcon!=null)orbitIcon.Dispose();
 }
 protected override void Dispose(bool disposing){
  if(disposing)ReleaseRuntime();
  base.Dispose(disposing);
 }
 void Box(int x,int y,int w,int h,Color c){using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);}
 void T(string text,int x,int y,int sz,Color c,bool bold=false,bool right=false,bool center=false){
 string key=sz+"_"+bold;if(!fonts.ContainsKey(key))fonts[key]=new Font("Segoe UI",sz,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
 using(var brush=new SolidBrush(c))using(var sf=new StringFormat()){sf.Alignment=center?StringAlignment.Center:right?StringAlignment.Far:StringAlignment.Near;sf.FormatFlags=StringFormatFlags.NoWrap;g.DrawString(text,fonts[key],brush,new PointF(x,y),sf);}}
}
