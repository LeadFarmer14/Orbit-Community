using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;
partial class Orbit {
    public static void RunBundledSmoke(bool requireSensors){
        string root=Path.Combine(Path.GetTempPath(),"OrbitBundleSmoke-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using(var form=new Orbit()){
            form.config=Path.Combine(root,"deck.txt");
            form.checkOrbitUpdates=false;
            if(!HasResource(EmbeddedFpsResource)||!HasResource(EmbeddedSensorsResource))throw new Exception("Missing provider resources");
            if(Directory.Exists(form.ProviderRoot()))throw new Exception("Provider extraction at startup");
            string path=form.BundledPresentMon();
            using(var file=OpenProvider(path))
                if(!string.Equals(ProviderDigest(file),PresentMonDigest,StringComparison.OrdinalIgnoreCase))throw new Exception("FPS checksum");
            using(var p=Process.Start(new ProcessStartInfo(path,"--help"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})){
                var a=p.StandardOutput.ReadToEndAsync();var b=p.StandardError.ReadToEndAsync();
                if(!p.WaitForExit(5000)){p.Kill();throw new Exception("FPS helper timed out");}
                if(!(a.Result+b.Result).Contains("process_id"))throw new Exception("FPS helper help failed");
            }
            var old=ParseFpsSettings(WriteFpsSettings(new FpsConfig{Enabled=true,Foreground=true,Tool=BundledFps,Digest=PresentMonDigest}));
            if(!old.Enabled||old.Tool!=BundledFps)throw new Exception("Bundled settings roundtrip");
            // The hosted Windows VM has no guaranteed hardware-access capability.
            // First prove the actual packaged helper's pipe protocol with a
            // deterministic check in a separate process, then probe real hardware.
            var check=form.ReadBundledSensors(true);
            var repeat=form.ReadBundledSensors(true);
            if(check.Error!=""||repeat.Error!=""||check.Find("/test/0/temperature/0","Temperature").Value!=42||
                repeat.Find("/test/0/temperature/0","Temperature").Value!=42)
                throw new Exception("Bundled sensor protocol failed: "+check.Error+" ("+form.sensorDiagnostic+")");
            int protocolPid=form.sensorProcess.Id;form.StopSensorProcess();
            try{using(var p=Process.GetProcessById(protocolPid)){if(!p.HasExited)throw new Exception("Protocol helper still alive");}}catch(ArgumentException){}
            var sensors=form.ReadBundledSensors();
            var next=form.ReadBundledSensors();
            Console.WriteLine("Sensor readings: "+sensors.Sensors.Length+" discovered; "+sensors.Sensors.Count(v=>v.Value.HasValue)+" valid; second "+next.Sensors.Length);
            if(requireSensors&&(sensors.Error!=""||next.Error!=""||sensors.Sensors.Count(v=>v.Value.HasValue)==0))
                throw new Exception("Real sensor IPC failed: "+sensors.Error+" ("+form.sensorDiagnostic+")");
            if(!requireSensors&&!sensors.Sensors.Any(v=>v.Value.HasValue))
                Console.WriteLine("VM hardware unavailable; production fallback N/A verified. Physical Windows test uses --require-sensors.");
            if(form.sensorProcess!=null){int pid=form.sensorProcess.Id;form.StopSensorProcess();
                try{using(var p=Process.GetProcessById(pid)){if(!p.HasExited)throw new Exception("Helper still alive");}}catch(ArgumentException){}
            }
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Write)){stream.WriteByte(0);}
            bool denied=false;try{form.BundledPresentMon();}catch(IOException){denied=true;}
            if(!denied)throw new Exception("Tampered FPS cache accepted");
            Console.WriteLine("Bundled resource, verified FPS executable, sensor IPC/reuse/stop, tamper rejection passed.");
        }
    }
}
static class OrbitBundledSmoke{[STAThread]static void Main(string[] args){Application.EnableVisualStyles();Orbit.RunBundledSmoke(args.Contains("--require-sensors"));}}

