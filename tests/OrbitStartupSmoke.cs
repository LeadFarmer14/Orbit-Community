using System;
using System.IO;

static class OrbitStartupSmoke {
    class Store : IOrbitStartupStore {
        public string Value; public StartupApproval Policy;
        public int Writes, Removes; public bool Error, IgnoreWrite;
        public string Read(){if(Error)throw new IOException();return Value;}
        public StartupApproval Approval(){return Policy;}
        public void Write(string value){Writes++;if(!IgnoreWrite)Value=value;}
        public void Remove(){Removes++;Value=null;}
    }
    static void Require(bool value,string description){if(!value)throw new InvalidOperationException(description);}
    static void Main(){
        const string exe=@"C:\Program Files\ORBIT App\Orbit.exe";
        const string previous=@"C:\Old ORBIT\Orbit.exe";
        var s=new Store();var startup=new OrbitStartup(s,exe);StartupApproval approval;
        Require(!OrbitStartup.ForApplication().Eligible,"test entrypoint is not eligible");
        Require(startup.Read(out approval)==StartupRegistration.Off&&s.Writes==0,"default off without write");
        Require(startup.Set(true,StartupRegistration.Off)==null&&s.Value=="\""+exe+"\" --windows-startup"&&s.Writes==1,"enable correctly quotes path with spaces");
        Require(startup.Read(out approval)==StartupRegistration.Current,"verify registration");
        Require(startup.Set(true,StartupRegistration.Current)==null&&s.Writes==1,"enable idempotent");
        s.Policy=StartupApproval.Blocked;
        Require(startup.Read(out approval)==StartupRegistration.Current&&approval==StartupApproval.Blocked,"separate OS block");
        Require(startup.Set(true,StartupRegistration.Current).Contains("disabled by Windows")&&s.Writes==1,"do not force disabled Windows entry");
        Require(startup.Set(false,StartupRegistration.Current)==null&&s.Removes==1&&s.Policy==StartupApproval.Blocked,"remove only own registration, leave OS choice");
        Require(startup.Set(false,StartupRegistration.Off)==null&&s.Removes==1,"disable idempotent");
        s.Value=OrbitStartup.Command(previous);
        Require(startup.Read(out approval)==StartupRegistration.Previous,"previous portable path");
        Require(startup.Set(false,StartupRegistration.Previous)==null&&s.Removes==2,"remove previous own entry");
        s.Value="not an ORBIT startup entry";
        Require(startup.Read(out approval)==StartupRegistration.Foreign&&startup.Set(false,StartupRegistration.Foreign)!=null&&s.Removes==2,"reject replacement or deletion of foreign value");
        s.Value=null;s.IgnoreWrite=true;
        Require(startup.Set(true,StartupRegistration.Off).Contains("did not confirm"),"report failed readback");
        s.Error=true;
        Require(startup.Read(out approval)==StartupRegistration.Unavailable&&startup.Set(true,StartupRegistration.Off)!=null,"registry unavailable");
        Require(OrbitStartup.Command(@"\\server\share\Orbit.exe")==null&&OrbitStartup.Command(@"C:\%APPDATA%\Orbit.exe")==null&&OrbitStartup.Command(@"C:\App\Test.exe")==null&&OrbitStartup.Command(exe+"\" /unsafe")==null,"reject untrusted path forms");
        Require(OrbitStartup.DecodeApproval(new byte[]{3,0,0,0,0,0,0,0,0,0,0,0})==StartupApproval.Blocked,"recognize Windows block");
        Require(OrbitStartup.DecodeApproval(new byte[]{9})==StartupApproval.Unknown,"unknown Windows state");
        Console.WriteLine("Windows startup fake-store checks passed; no Registry writes.");
    }
}
