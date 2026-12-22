using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

partial class Orbit {
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowTextLength(IntPtr hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr hwnd,System.Text.StringBuilder title,int length);
    delegate bool WindowVisitor(IntPtr hwnd,IntPtr context);
    [DllImport("user32.dll")]static extern bool EnumWindows(WindowVisitor visitor,IntPtr context);
    static readonly uint orbitPid=OwnPid();
    static readonly string[] shellNames={"explorer.exe","dwm.exe","ApplicationFrameHost.exe","ShellExperienceHost.exe","SearchHost.exe",
        "StartMenuExperienceHost.exe","LockApp.exe","TextInputHost.exe","SystemSettings.exe","ShellHost.exe","Orbit.exe"};
    static uint OwnPid(){using(var process=Process.GetCurrentProcess())return (uint)process.Id;}
    static bool EligibleFrameName(string name){
        return SafeAppName(name).Length!=0&&!shellNames.Contains(name,StringComparer.OrdinalIgnoreCase)&&!IsPresentMonName(name);
    }
    sealed class FrameApp {
        internal readonly uint Pid;
        internal readonly string Name,Title;
        internal readonly IntPtr Window;
        internal FrameApp(uint pid,string name,string title,IntPtr window){Pid=pid;Name=name;Title=title;Window=window;}
        public override string ToString(){return (Title.Length==0?Name:Title+"  ("+Name+")").Replace("\r"," ").Replace("\n"," ");}
    }
    static bool VisibleWindow(IntPtr window){
        return window!=IntPtr.Zero&&IsWindowVisible(window)&&GetWindowTextLength(window)>0;
    }
    static FrameApp DescribeFrameApp(IntPtr window,bool title){
        uint pid;
        if(!VisibleWindow(window)||GetWindowThreadProcessId(window,out pid)==0||pid==0||pid==orbitPid)return null;
        try{
            using(var process=Process.GetProcessById((int)pid)){
                string name=process.ProcessName+".exe";
                if(!EligibleFrameName(name))return null;
                var text=new System.Text.StringBuilder(100);
                if(title)GetWindowText(window,text,text.Capacity);
                return new FrameApp(pid,name,text.ToString(),window);
            }
        }catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}
        catch(System.ComponentModel.Win32Exception){return null;}
    }
    static List<FrameApp> GetFrameApps(bool titles){
        var result=new List<FrameApp>();
        var seen=new HashSet<uint>();
        int examined=0;
        EnumWindows((window,context)=>{
            if(++examined>320)return false;
            uint pid;
            if(!VisibleWindow(window)||GetWindowThreadProcessId(window,out pid)==0||!seen.Add(pid))return true;
            var app=DescribeFrameApp(window,titles);
            if(app!=null)result.Add(app);
            return result.Count<100;
        },IntPtr.Zero);
        return result;
    }
    static FrameApp ChooseFrameApp(FpsConfig config,FrameApp foreground,FrameApp retained,IEnumerable<FrameApp> running){
        if(!config.Enabled)return null;
        if(config.Foreground)return foreground;
        if(foreground!=null&&config.Apps.Contains(foreground.Name,StringComparer.OrdinalIgnoreCase))return foreground;
        if(retained!=null&&config.Apps.Contains(retained.Name,StringComparer.OrdinalIgnoreCase))return retained;
        foreach(string name in config.Apps){
            var app=running.FirstOrDefault(a=>string.Equals(a.Name,name,StringComparison.OrdinalIgnoreCase));
            if(app!=null)return app;
        }
        return null;
    }

    readonly string frameSession="OrbitCommunityFPS"+Guid.NewGuid().ToString("N");
    readonly object frameLifecycle=new object(),frameSync=new object();
    sealed class FrameDemand {
        internal readonly string Tool,Digest;
        internal readonly uint Pid;
        internal FrameDemand(string tool):this(tool,"",0){}
        internal FrameDemand(string tool,string digest,uint pid){Tool=tool;Digest=digest;Pid=pid;}
    }
    volatile FrameDemand frameDemand=new FrameDemand("");
    FrameDemand activeFrameDemand;
    Process monitor;
    FileStream providerLock;
    volatile bool frameRunning,frameExited;
    volatile string frameProblem="";
    enum FrameDiagnostic {None,Permission,UnsupportedOption}
    volatile FrameDiagnostic frameDiagnostic;
    int frameWorkerQueued;
    string fpsText="N/A",frameDetail="FPS is not configured. Open Settings → FPS setup.";
    bool frameVisible;
    IntPtr lastForegroundWindow;
    uint lastForegroundPid;
    FrameApp lastForegroundApp,retainedFrameApp,pendingFrameApp;
    long nextTargetScan,captureStarted;
    static long FrameNow(){return Stopwatch.GetTimestamp();}
    static long FrameAfterSeconds(long seconds){return seconds*Stopwatch.Frequency;}

    sealed class Frame {internal double Time;internal string Chain;}
    readonly List<Frame> frames=new List<Frame>();
    int csvPid=-1,csvChain=-1,csvTime=-1;

    void ResetFpsTarget(){
        lastForegroundWindow=IntPtr.Zero;lastForegroundPid=0;lastForegroundApp=retainedFrameApp=pendingFrameApp=null;
        nextTargetScan=0;
        SetFrameDemand(null);
    }
    void UpdateFrameVisibility(bool visible){
        if(frameVisible!=visible){
            frameVisible=visible;
            if(!visible)ResetFpsTarget();
        }
    }
    void SetFrameDemand(FrameApp app){
        string tool=app==null?"":fpsConfig.Tool;
        uint pid=app==null?0:app.Pid;
        var previous=frameDemand;
        if(previous.Tool==tool&&previous.Pid==pid&&(pid==0||previous.Digest==fpsConfig.Digest))return;
        frameDemand=new FrameDemand(tool,pid==0?"":fpsConfig.Digest,pid);
        fpsText="N/A";frameProblem="";frameDiagnostic=FrameDiagnostic.None;frameExited=false;captureStarted=FrameNow();
        lock(frameSync){frames.Clear();csvPid=csvChain=csvTime=-1;}
        QueueFrameWorker();
    }
    void QueueFrameWorker(){
        if(closing||Interlocked.Exchange(ref frameWorkerQueued,1)!=0)return;
        ThreadPool.QueueUserWorkItem(_=>{
            FrameDemand handled=null;
            try{
                lock(frameLifecycle){
                    if(closing)return;
                    handled=frameDemand;
                    if(activeFrameDemand!=handled){
                        StopFrames();
                        if(!closing&&frameDemand==handled&&handled.Tool.Length!=0&&handled.Pid!=0)StartFrames(handled);
                    }
                }
            }finally{
                Interlocked.Exchange(ref frameWorkerQueued,0);
                if(!closing&&frameDemand!=handled)QueueFrameWorker();
            }
        });
    }
    ProcessStartInfo MonitorInfo(string tool,string args,bool redirect){
        return new ProcessStartInfo(tool,"--session_name "+frameSession+" "+args){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=redirect,RedirectStandardError=redirect
        };
    }
    static string CaptureArguments(uint pid){
        return "--process_id "+pid.ToString(CultureInfo.InvariantCulture)+" --terminate_on_proc_exit --output_stdout --no_console_stats"+
            " --v2_metrics --qpc_time_ms --no_track_gpu --no_track_input --no_track_display";
    }
    static FrameDiagnostic PresentMonDiagnostic(string text){
        if(string.IsNullOrWhiteSpace(text))return FrameDiagnostic.None;
        text=text.Trim();
        if(!text.StartsWith("error:",StringComparison.OrdinalIgnoreCase))return FrameDiagnostic.None;
        text=text.Substring(6).TrimStart();
        if(text.StartsWith("unrecognized option",StringComparison.OrdinalIgnoreCase)||
           text.StartsWith("unknown option",StringComparison.OrdinalIgnoreCase)||
           text.StartsWith("unsupported option",StringComparison.OrdinalIgnoreCase))
            return FrameDiagnostic.UnsupportedOption;
        if(text.IndexOf("access is denied",StringComparison.OrdinalIgnoreCase)>=0||
           text.IndexOf("access denied",StringComparison.OrdinalIgnoreCase)>=0||
           text.IndexOf("permission denied",StringComparison.OrdinalIgnoreCase)>=0||
           text.IndexOf("0x80070005",StringComparison.OrdinalIgnoreCase)>=0)
            return FrameDiagnostic.Permission;
        return FrameDiagnostic.None;
    }
    static string DescribeFrameResult(string name,double fps,string launchProblem,FrameDiagnostic diagnostic,bool exited,bool timedOut){
        // A valid sample is stronger evidence than anything on stderr.
        if(fps>=0)return "Capturing "+name;
        if(!string.IsNullOrEmpty(launchProblem))return launchProblem;
        if(exited||timedOut){
            if(diagnostic==FrameDiagnostic.UnsupportedOption)
                return "PresentMon does not recognize a required capture option. Try the official CLI download.";
            if(diagnostic==FrameDiagnostic.Permission)
                return "Windows denied FPS capture for "+name+". Use a game running under your account.";
        }
        if(exited)return "Capture stopped. Check that the game is still rendering and running under your account.";
        if(timedOut)return "No frames from "+name+". Check that the game is rendering and running under your account.";
        return "Starting FPS capture for "+name+"…";
    }

    void StartFrames(FrameDemand demand){
        activeFrameDemand=demand;
        try{
            providerLock=OpenProvider(demand.Tool==BundledFps?BundledPresentMon():demand.Tool);
            if(!string.Equals(ProviderDigest(providerLock),demand.Digest,StringComparison.OrdinalIgnoreCase)){
                frameProblem="PresentMon changed. Approve the file again in FPS setup.";
                providerLock.Dispose();providerLock=null;return;
            }
        }catch(IOException){frameProblem="PresentMon is missing or unreadable. Open FPS setup.";if(providerLock!=null)providerLock.Dispose();providerLock=null;return;}
        catch(UnauthorizedAccessException){frameProblem="Windows denied access to PresentMon. Check the file in FPS setup.";if(providerLock!=null)providerLock.Dispose();providerLock=null;return;}
        var process=new Process{StartInfo=MonitorInfo(providerLock.Name,CaptureArguments(demand.Pid),true)};
        process.OutputDataReceived+=(sender,e)=>ReadFrame(demand,e.Data);
        process.ErrorDataReceived+=(sender,e)=>{
            FrameDiagnostic diagnostic=PresentMonDiagnostic(e.Data);
            if(diagnostic!=FrameDiagnostic.None&&frameDemand==demand)frameDiagnostic=diagnostic;
        };
        process.Exited+=(sender,e)=>{if(frameDemand==demand){
            frameRunning=false;
            frameExited=true;
        }};
        try{
            if(!process.Start())throw new IOException("PresentMon did not start.");
            monitor=process;frameRunning=true;
            process.EnableRaisingEvents=true;
            process.BeginOutputReadLine();process.BeginErrorReadLine();
            if(process.HasExited&&frameDemand==demand){frameRunning=false;frameExited=true;}
        }catch{
            frameProblem="Could not start PresentMon. Check the CLI and Windows permissions.";
            if(monitor==process)StopFrames();
            else{process.Dispose();if(providerLock!=null)providerLock.Dispose();providerLock=null;}
            activeFrameDemand=demand;
        }
    }
    void StopFrames(){
        frameRunning=false;
        var running=monitor;
        var previous=activeFrameDemand;
        var guard=providerLock;
        monitor=null;activeFrameDemand=null;providerLock=null;
        try{
            if(running!=null&&!running.HasExited){
                try{
                    if(guard!=null&&previous!=null)using(var stop=Process.Start(MonitorInfo(guard.Name,"--terminate_existing_session",false))){
                        if(stop!=null&&!stop.WaitForExit(1000)){stop.Kill();stop.WaitForExit(500);}
                    }
                }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
                if(!running.WaitForExit(1000)){running.Kill();running.WaitForExit(500);}
            }
        }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
        finally{if(running!=null)running.Dispose();if(guard!=null)guard.Dispose();}
    }

    static string[] CsvFrameFields(string line){
        var values=new List<string>();
        int start=0;bool quoted=false;
        for(int i=0;i<line.Length;i++){
            if(line[i]=='"')quoted=!quoted;
            if(line[i]==','&&!quoted){values.Add(line.Substring(start,i-start).Trim('"'));start=i+1;}
        }
        if(quoted)return new string[0];
        values.Add(line.Substring(start).Trim('"'));
        return values.ToArray();
    }
    static bool TryFrameHeader(string[] fields,out int pid,out int chain,out int time){
        pid=Array.IndexOf(fields,"ProcessID");chain=Array.IndexOf(fields,"SwapChainAddress");
        time=Array.IndexOf(fields,"CPUStartQPCTime");
        return pid>=0&&chain>=0&&time>=0;
    }
    static Frame ReadFrameFields(string[] row,int pid,int chain,int time,uint expected){
        uint id;double stamp;
        if(pid<0||chain<0||time<0||row.Length<=Math.Max(pid,Math.Max(chain,time))||
           !uint.TryParse(row[pid],NumberStyles.None,CultureInfo.InvariantCulture,out id)||id!=expected||
           string.IsNullOrEmpty(row[chain])||!double.TryParse(row[time],NumberStyles.Float,CultureInfo.InvariantCulture,out stamp)||
           double.IsNaN(stamp)||double.IsInfinity(stamp)||stamp<0)return null;
        return new Frame{Time=stamp,Chain=row[chain]};
    }
    void ReadFrame(FrameDemand demand,string line){
        if(string.IsNullOrEmpty(line)||line.Length>4096||frameDemand!=demand)return;
        var row=CsvFrameFields(line);
        lock(frameSync){
            if(frameDemand!=demand)return;
            if(csvPid<0){
                int pid,chain,time;
                if(TryFrameHeader(row,out pid,out chain,out time)){csvPid=pid;csvChain=chain;csvTime=time;}
                return;
            }
            var frame=ReadFrameFields(row,csvPid,csvChain,csvTime,demand.Pid);
            if(frame!=null){
                frames.Add(frame);
                if(frames.Count>=4096)frames.RemoveRange(0,1024);
            }
        }
    }
    static double FrameRate(Frame[] batch){
        if(batch.Length<3)return -1;
        var best=batch.GroupBy(v=>v.Chain).OrderByDescending(x=>x.Count()).First();
        double end=best.Max(f=>f.Time);
        var recent=best.Select(f=>f.Time).Where(t=>t>=end-1000).Distinct().ToArray();
        double span=end-recent.Min();
        return span>150&&recent.Length>=3?(recent.Length-1)*1000/span:-1;
    }
    string FpsCaption(){
        if(fpsText!="N/A")return "";
        if(!fpsConfig.Enabled)return fpsConfig.Tool.Length==0?"FPS SETUP · PRESENTMON REQUIRED":"FPS OFF · FPS SETUP";
        if(frameProblem.StartsWith("PresentMon is missing",StringComparison.Ordinal))return "PRESENTMON MISSING · FPS SETUP";
        if(frameProblem.StartsWith("PresentMon changed",StringComparison.Ordinal))return "APPROVE PRESENTMON · FPS SETUP";
        if(frameDetail.StartsWith("Waiting",StringComparison.Ordinal))return fpsConfig.Foreground?"WAITING FOR AN APP":"WAITING FOR SELECTED APP";
        if(frameDetail.StartsWith("No frames",StringComparison.Ordinal))return "NO FRAMES · SEE FPS SETUP";
        if(frameDetail.StartsWith("Capturing",StringComparison.Ordinal))return "WAITING FOR FRAMES";
        if(frameProblem.Length!=0||frameExited||frameDiagnostic!=FrameDiagnostic.None)return "CAPTURE UNAVAILABLE · SEE FPS SETUP";
        return "STARTING CAPTURE";
    }
    void UpdateFrames(){
        fpsText="N/A";
        if(!frameVisible)return;
        if(!fpsConfig.Enabled){
            frameDetail=fpsConfig.Tool.Length==0?"FPS is OFF. Approve PresentMon, enable FPS and save in Settings → FPS setup.":
                "FPS capture is OFF. Enable FPS and save in Settings → FPS setup.";
            return;
        }
        IntPtr hwnd=GetForegroundWindow();uint pid;
        GetWindowThreadProcessId(hwnd,out pid);
        if(hwnd!=lastForegroundWindow||pid!=lastForegroundPid){
            lastForegroundWindow=hwnd;lastForegroundPid=pid;
            lastForegroundApp=DescribeFrameApp(hwnd,false);
        }
        if(retainedFrameApp!=null&&(!VisibleWindow(retainedFrameApp.Window)||
            GetWindowThreadProcessId(retainedFrameApp.Window,out pid)==0||pid!=retainedFrameApp.Pid))retainedFrameApp=null;
        long now=FrameNow();
        FrameApp choice=ChooseFrameApp(fpsConfig,lastForegroundApp,retainedFrameApp,Enumerable.Empty<FrameApp>());
        if(choice==null&&!fpsConfig.Foreground&&now>=nextTargetScan){
            nextTargetScan=now+FrameAfterSeconds(5);
            choice=ChooseFrameApp(fpsConfig,lastForegroundApp,retainedFrameApp,GetFrameApps(false));
        }
        if(choice==null){
            pendingFrameApp=null;SetFrameDemand(null);
            frameDetail=fpsConfig.Foreground?"Waiting for an eligible app in the foreground.":"Waiting for a selected app to open.";
            return;
        }
        if(!fpsConfig.Foreground)retainedFrameApp=choice;
        if(frameDemand.Pid!=choice.Pid){
            if(pendingFrameApp==null||pendingFrameApp.Pid!=choice.Pid){
                pendingFrameApp=choice;SetFrameDemand(null);frameDetail="Waiting for "+choice.Name+" to stay active.";return;
            }
            SetFrameDemand(choice);
        }
        pendingFrameApp=null;
        var batch=Array.Empty<Frame>();
        lock(frameSync){if(frames.Count!=0){batch=frames.ToArray();frames.Clear();}}
        double fps=FrameRate(batch);
        if(fps>=0)fpsText=Math.Round(fps).ToString(CultureInfo.CurrentCulture)+" FPS";
        frameDetail=DescribeFrameResult(choice.Name,fps,frameProblem,frameDiagnostic,frameExited,
            frameRunning&&now-captureStarted>FrameAfterSeconds(4));
    }
}
