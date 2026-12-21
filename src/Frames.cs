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
    static uint OwnPid(){using(var process=Process.GetCurrentProcess())return (uint)process.Id;}
    static readonly uint orbitPid=OwnPid();
    static readonly string[] shellNames={"explorer","dwm","ApplicationFrameHost","ShellExperienceHost","SearchHost"};
    readonly string frameSession="OrbitCommunityFPS"+orbitPid;
    readonly object frameLifecycle=new object();
    readonly object frameSync=new object();
    sealed class FrameDemand{
        internal readonly string Tool;
        internal FrameDemand(string tool){Tool=tool;}
    }
    volatile FrameDemand frameDemand=new FrameDemand("");
    Process monitor;
    string activeFrameTool="";
    FrameDemand activeFrameDemand;
    volatile bool frameRunning;
    int frameWorkerQueued;
    string fpsText="— FPS";
    volatile uint target;
    uint lastForeground,eligibleForeground;

    sealed class Frame{internal double Time;internal string Chain;}
    List<Frame> frames=new List<Frame>();
    List<Frame> frameBatch=new List<Frame>();

    void SetFrameDemand(string tool){
        if(frameDemand.Tool==tool)return;
        frameDemand=new FrameDemand(tool);
        target=0;fpsText="— FPS";
        lock(frameSync){frames.Clear();}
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
                        if(!closing&&handled.Tool.Length!=0)StartFrames(handled);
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
    void StartFrames(FrameDemand demand){
        if(!File.Exists(demand.Tool))return;
        var process=new Process{StartInfo=MonitorInfo(demand.Tool,"--output_stdout --no_console_stats",true)};
        process.OutputDataReceived+=(sender,e)=>ReadFrame(demand,e.Data);
        process.ErrorDataReceived+=(sender,e)=>{};
        process.Exited+=(sender,e)=>{if(frameDemand==demand)frameRunning=false;};
        try{
            if(!process.Start()){process.Dispose();return;}
            monitor=process;activeFrameTool=demand.Tool;activeFrameDemand=demand;
            frameRunning=true;
            process.EnableRaisingEvents=true;
            process.BeginOutputReadLine();process.BeginErrorReadLine();
            if(process.HasExited)frameRunning=false;
        }catch{
            if(monitor==process)StopFrames();else process.Dispose();
        }
    }
    void StopFrames(){
        frameRunning=false;target=0;
        lock(frameSync){frames.Clear();}
        var running=monitor;
        var tool=activeFrameTool;
        monitor=null;activeFrameTool="";activeFrameDemand=null;
        if(running==null)return;
        try{
            if(!running.HasExited){
                try{
                    using(var stop=Process.Start(MonitorInfo(tool,"--terminate_existing_session",false))){
                        if(stop!=null&&!stop.WaitForExit(1500)){
                            try{stop.Kill();stop.WaitForExit(500);}catch(InvalidOperationException){}
                        }
                    }
                }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
                if(!running.WaitForExit(1000)){
                    try{running.Kill();running.WaitForExit(500);}catch(InvalidOperationException){}
                }
            }
        }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
        finally{running.Dispose();}
    }
    void ReadFrame(FrameDemand demand,string line){
        uint id,wanted=target;
        if(line==null||wanted==0||frameDemand!=demand)return;
        int first=line.IndexOf(',');
        int second=first<0?-1:line.IndexOf(',',first+1);
        if(second<0||!uint.TryParse(line.Substring(first+1,second-first-1),out id)||id!=wanted)return;
        var row=line.Split(',');double time;
        if(row.Length<11||!double.TryParse(row[8],NumberStyles.Float,CultureInfo.InvariantCulture,out time)||double.IsNaN(time)||double.IsInfinity(time))return;
        lock(frameSync){
            if(target!=wanted||frameDemand!=demand)return;
            frames.Add(new Frame{Time=time,Chain=row[2]});
            if(frames.Count>=6000)frames.RemoveRange(0,3000);
        }
    }
    void UpdateFrames(){
        uint pid=0;
        GetWindowThreadProcessId(GetForegroundWindow(),out pid);
        if(pid!=lastForeground){
            lastForeground=pid;eligibleForeground=0;
            if(pid!=0&&pid!=orbitPid)try{
                using(var p=Process.GetProcessById((int)pid))
                    if(!shellNames.Contains(p.ProcessName,StringComparer.OrdinalIgnoreCase))eligibleForeground=pid;
            }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        }
        fpsText="— FPS";
        lock(frameSync){
            if(target!=eligibleForeground){target=eligibleForeground;frames.Clear();return;}
            if(frames.Count==0)return;
            var spare=frameBatch;frameBatch=frames;frames=spare;
        }
        try{
            var best=frameBatch.GroupBy(v=>v.Chain).OrderByDescending(x=>x.Count()).First();
            double end=best.Max(f=>f.Time);
            var recent=best.Where(f=>f.Time>=end-1000).ToArray();
            double span=end-recent.Min(f=>f.Time);
            if(span>150&&recent.Length>=3)fpsText=Math.Round((recent.Length-1)*1000/span)+" FPS";
        }finally{frameBatch.Clear();}
    }
}
