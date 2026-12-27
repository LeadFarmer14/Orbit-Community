using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

enum StartupApproval { Allowed, Blocked, Unknown }
enum StartupRegistration { Off, Current, Previous, Foreign, Unavailable }

interface IOrbitStartupStore {
    string Read();
    StartupApproval Approval();
    void Write(string command);
    void Remove();
}

sealed class OrbitStartupStore : IOrbitStartupStore {
    const string Name = "OrbitCommunity";
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    public string Read(){
        using(var key=Registry.CurrentUser.OpenSubKey(Run,false)){
            if(key==null)return null;
            var value=key.GetValue(Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            if(value==null)return null;
            return key.GetValueKind(Name)==RegistryValueKind.String ? value as string ?? "" : "";
        }
    }
    public StartupApproval Approval(){
        using(var key=Registry.CurrentUser.OpenSubKey(Approved,false)){
            return OrbitStartup.DecodeApproval(key==null?null:key.GetValue(Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames));
        }
    }
    public void Write(string command){
        using(var key=Registry.CurrentUser.CreateSubKey(Run)){
            if(key==null)throw new IOException();
            key.SetValue(Name,command,RegistryValueKind.String);
        }
    }
    public void Remove(){using(var key=Registry.CurrentUser.OpenSubKey(Run,true))if(key!=null)key.DeleteValue(Name,false);}
}

sealed class OrbitStartup {
    const string Flag=" --windows-startup";
    readonly IOrbitStartupStore store;
    readonly string current;
    public OrbitStartup(IOrbitStartupStore store,string executable){this.store=store;current=Command(executable);}
    public static OrbitStartup ForApplication(){
        string path=null;
        try{
            var entry=Assembly.GetEntryAssembly();
            var exe=Application.ExecutablePath;
            var full=Path.GetFullPath(exe);
            var temp=Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\')+"\\";
            if(entry!=null && entry.EntryPoint!=null && entry.EntryPoint.DeclaringType==typeof(Orbit)
                && !full.StartsWith(temp,StringComparison.OrdinalIgnoreCase)
                && new DriveInfo(Path.GetPathRoot(full)).DriveType==DriveType.Fixed && File.Exists(full))path=full;
        }catch{}
        return new OrbitStartup(new OrbitStartupStore(),path);
    }
    public static string Command(string path){
        if(string.IsNullOrEmpty(path)||path.Length<4||path[1]!=':'||path[2]!='\\'
            ||(!((path[0]>='A'&&path[0]<='Z')||(path[0]>='a'&&path[0]<='z')))||path.IndexOfAny(new[]{'"','%','\r','\n','\0'})>=0)return null;
        try{
            if(!string.Equals(Path.GetFullPath(path),path,StringComparison.OrdinalIgnoreCase)
                ||!string.Equals(Path.GetFileName(path),"Orbit.exe",StringComparison.OrdinalIgnoreCase))return null;
            var value="\""+path+"\""+Flag;
            return value.Length<=260 ? value : null;
        }catch{return null;}
    }
    static bool Owns(string value){
        if(value==null || value.Length<=2+Flag.Length || !value.StartsWith("\"",StringComparison.Ordinal) || !value.EndsWith("\""+Flag,StringComparison.Ordinal))return false;
        return string.Equals(Command(value.Substring(1,value.Length-2-Flag.Length)),value,StringComparison.OrdinalIgnoreCase);
    }
    public static StartupApproval DecodeApproval(object value){
        if(value==null)return StartupApproval.Allowed;
        var bytes=value as byte[];
        if(bytes==null||bytes.Length!=12||bytes[1]!=0||bytes[2]!=0||bytes[3]!=0)return StartupApproval.Unknown;
        // Read only; never rewrite or remove Windows' Startup Apps preference.
        if(bytes[0]==2||bytes[0]==6)return StartupApproval.Allowed;
        if(bytes[0]==3||bytes[0]==7)return StartupApproval.Blocked;
        return StartupApproval.Unknown;
    }
    StartupRegistration Classify(string value){
        if(value==null)return StartupRegistration.Off;
        if(!Owns(value))return StartupRegistration.Foreign;
        return string.Equals(value,current,StringComparison.OrdinalIgnoreCase)?StartupRegistration.Current:StartupRegistration.Previous;
    }
    public StartupRegistration Read(out StartupApproval approval){
        approval=StartupApproval.Unknown;
        try{var state=Classify(store.Read()); if(state!=StartupRegistration.Foreign)approval=store.Approval();return state;}
        catch{return StartupRegistration.Unavailable;}
    }
    public bool Eligible {get{return current!=null;}}
    public string Set(bool enable,StartupRegistration expected){
        try{
            var state=Classify(store.Read());
            if(state==StartupRegistration.Foreign)return "The existing startup entry was not created by this version of ORBIT. It was left unchanged.";
            if(state!=expected)return "Startup settings changed elsewhere. Reopen Preferences and try again.";
            if(enable){
                if(current==null)return "Move ORBIT to a permanent folder on your PC before enabling startup.";
                if(state!=StartupRegistration.Current)store.Write(current);
                if(!string.Equals(store.Read(),current,StringComparison.OrdinalIgnoreCase))return "Windows did not confirm the ORBIT startup registration.";
                var approval=store.Approval();
                if(approval==StartupApproval.Blocked)return "ORBIT is registered but disabled by Windows. Enable it in Windows Settings → Apps → Startup.";
                if(approval==StartupApproval.Unknown)return "ORBIT is registered, but Windows startup permission could not be verified. Check Windows Settings → Apps → Startup.";
            }else if(state!=StartupRegistration.Off){
                store.Remove();
                if(store.Read()!=null)return "Windows did not confirm removal of the ORBIT startup registration.";
            }
            return null;
        }catch{return "Windows could not change ORBIT startup for this account. Check Windows Settings → Apps → Startup or try again.";}
    }
    public static string Describe(StartupRegistration state,StartupApproval approval,bool eligible){
        switch(state){
            case StartupRegistration.Current: return approval==StartupApproval.Blocked?"Registered, but disabled in Windows Startup Apps.":approval==StartupApproval.Unknown?"Registered; Windows Startup Apps status is unavailable.":"Registered for this Windows account.";
            case StartupRegistration.Previous: return "A different ORBIT copy is registered. Turn this off before registering this copy.";
            case StartupRegistration.Foreign: return "An unrecognized startup entry was found. ORBIT will not change it.";
            case StartupRegistration.Unavailable: return "Windows startup settings could not be read.";
            default:return eligible?"Off by default. ORBIT will start when you sign in if enabled.":"Move ORBIT to a permanent local folder to enable this.";
        }
    }
}
