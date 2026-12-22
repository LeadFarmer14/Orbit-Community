using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

partial class Orbit {
    const string BundledFps="@bundled";
    const string EmbeddedFpsResource="Orbit.PresentMon.exe";
    const string EmbeddedSensorsResource="Orbit.SensorPack";
    static bool HasResource(string name){return Assembly.GetExecutingAssembly().GetManifestResourceInfo(name)!=null;}
    string ProviderRoot(){return Path.Combine(Path.GetDirectoryName(FpsSettingsFile),"providers");}
    static void CreateProviderDirectory(string path){
        Directory.CreateDirectory(path);
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Provider folder redirected.");
    }
    string BundledPresentMon(){
        string root=ProviderRoot();CreateProviderDirectory(root);
        string folder=Path.Combine(root,"presentmon-2.6.1-"+PresentMonDigest.Substring(0,12));CreateProviderDirectory(folder);
        string path=Path.Combine(folder,PresentMonAsset);
        using(var resource=Assembly.GetExecutingAssembly().GetManifestResourceStream(EmbeddedFpsResource)){
            if(resource==null||resource.Length!=PresentMonAssetSize||
                !string.Equals(ProviderDigest(resource),PresentMonDigest,StringComparison.OrdinalIgnoreCase))throw new IOException("Bundled FPS resource missing or invalid.");
            if(!File.Exists(path)){
                resource.Position=0;
                using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))resource.CopyTo(output);
            }
        }
        using(var file=OpenProvider(path)){
            if(!string.Equals(ProviderDigest(file),PresentMonDigest,StringComparison.OrdinalIgnoreCase))throw new IOException("Bundled FPS cache was altered.");
        }
        return path;
    }
    readonly object sensorProcessLock=new object();
    Process sensorProcess;
    string sensorDiagnostic="";
    string sensorFolder;
    static string ReadProviderLine(StreamReader reader){
        var result=new StringBuilder();
        int max=((AdvancedResponseLimit+2)/3)*4;
        while(true){
            int c=reader.Read();
            if(c<0)throw new IOException("Sensor provider exited.");
            if(c=='\n')return result.ToString().TrimEnd('\r');
            if(result.Length>=max)throw new IOException("Sensor response exceeded limit.");
            result.Append((char)c);
        }
    }
    void StopSensorProcess(){
        if(sensorProcess!=null){
            try{sensorProcess.StandardInput.Close();if(!sensorProcess.WaitForExit(700))sensorProcess.Kill();}catch(Exception){}
            sensorProcess.Dispose();sensorProcess=null;
        }
        if(sensorFolder!=null){
            // Folder contains only flat files extracted by this instance. Never recurse.
            try{foreach(var f in Directory.GetFiles(sensorFolder))File.Delete(f);Directory.Delete(sensorFolder,false);}catch(Exception){}
            sensorFolder=null;
        }
    }
    void StartSensorProcess(bool protocolCheck=false){
        string root=ProviderRoot();CreateProviderDirectory(root);
        sensorFolder=Path.Combine(root,"sensor-"+Guid.NewGuid().ToString("N"));
        CreateProviderDirectory(sensorFolder);
        using(var resource=Assembly.GetExecutingAssembly().GetManifestResourceStream(EmbeddedSensorsResource)){
            if(resource==null||resource.Length>16*1024*1024)throw new IOException("Sensor pack missing or invalid.");
            using(var zip=new ZipArchive(resource,ZipArchiveMode.Read)){
                long expanded=0;
                foreach(var entry in zip.Entries){
                    string name=entry.FullName;
                    if(name!=Path.GetFileName(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
                        string.IsNullOrEmpty(name)||entry.Length<=0||(expanded+=entry.Length)>32*1024*1024)
                        throw new IOException("Invalid sensor pack member.");
                    using(var input=entry.Open())
                    using(var output=new FileStream(Path.Combine(sensorFolder,name),FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(output);
                }
            }
        }
        string exe=Path.Combine(sensorFolder,"Orbit.SensorHost.exe");
        sensorProcess=new Process{StartInfo=new ProcessStartInfo(exe,protocolCheck?"--protocol-check":""){
            WorkingDirectory=sensorFolder,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
        }};
        if(!sensorProcess.Start())throw new IOException("Sensor provider did not start.");
        sensorDiagnostic="";
        sensorProcess.ErrorDataReceived+=(s,e)=>{if(e.Data!=null&&e.Data.StartsWith("Provider failed: ",StringComparison.Ordinal))sensorDiagnostic=e.Data;};
        sensorProcess.BeginErrorReadLine();
    }
    LhmSnapshot ReadBundledSensors(bool protocolCheck=false){
        lock(sensorProcessLock){
            try{
                if(sensorProcess==null||sensorProcess.HasExited){StopSensorProcess();StartSensorProcess(protocolCheck);}
                // The protocol is ASCII/UTF-8, independent of the host console code page.
                var request=Encoding.ASCII.GetBytes("read\n");
                sensorProcess.StandardInput.BaseStream.Write(request,0,request.Length);
                sensorProcess.StandardInput.BaseStream.Flush();
                var process=sensorProcess;
                var response=Task.Factory.StartNew(()=>ReadProviderLine(process.StandardOutput));
                if(!response.Wait(8000))throw new IOException("Sensor request timed out.");
                return ParseAdvancedSnapshot(Convert.FromBase64String(response.Result));
            }catch(Exception ex){
                if(sensorDiagnostic==""){
                    var failure=ex.GetBaseException();
                    sensorDiagnostic=failure.GetType().FullName+": "+failure.Message;
                    try{if(sensorProcess!=null&&sensorProcess.HasExited)sensorDiagnostic+="; exit "+sensorProcess.ExitCode;}catch{}
                }
                StopSensorProcess();
                return new LhmSnapshot(new LhmSensor[0],"Hardware readings unavailable on this PC. Unsupported sensors remain N/A.");
            }
        }
    }
    void ReleaseBundledSensors(){
        // Never wait for a potentially slow hardware probe on the UI thread.
        Task.Factory.StartNew(()=>{lock(sensorProcessLock){if(!advancedDemand)StopSensorProcess();}});
    }
}
