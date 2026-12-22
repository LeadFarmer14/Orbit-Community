using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyInformationalVersion("0.5.0-beta")]

partial class Orbit {
    const string OrbitRepo = "https://github.com/LeadFarmer14/Orbit-Community/releases/";
    const string OrbitApi = "https://api.github.com/repos/LeadFarmer14/Orbit-Community/releases/latest";
    const string OrbitBetaApi = "https://api.github.com/repos/LeadFarmer14/Orbit-Community/releases?per_page=20";
    const string OrbitZip = "Orbit-Community-win-x64.zip";
    const string UpdatePrefix = ".orbit-update-";
    const string HelperExe = "Orbit.UpdateHelper.exe";
    const int MaxArchive = 64*1024*1024;
    static readonly Version orbitVersion=typeof(Orbit).Assembly.GetName().Version;
    static readonly OrbitBuild installedOrbitBuild=GetInstalledOrbitBuild();
    static readonly string installedVersionLabel=OrbitVersionLabel(installedOrbitBuild);
    bool checkOrbitUpdates=true,orbitCheckRunning,orbitInstalling;
    DateTime nextOrbitCheck=DateTime.MinValue;
    OrbitRelease orbitUpdate;
    OrbitVersionState checkedVersion;
    int orbitCheckGeneration;
    Action applyOrbitUpdate;

    enum OrbitVersionState { NotChecked, Checking, Current, Outdated, Unavailable, Ahead, Disabled }

    sealed class OrbitChannelCheck {
        public OrbitVersionState State;
        public OrbitRelease Offer;
    }

    [DataContract] sealed class ReleaseReply {
        [DataMember(Name="tag_name")] public string Tag {get;set;}
        [DataMember(Name="draft")] public bool Draft {get;set;}
        [DataMember(Name="prerelease")] public bool Prerelease {get;set;}
        [DataMember(Name="assets")] public ReleaseAsset[] Assets {get;set;}
    }
    [DataContract] sealed class ReleaseAsset {
        [DataMember(Name="name")] public string Name {get;set;}
        [DataMember(Name="state")] public string State {get;set;}
        [DataMember(Name="size")] public long Size {get;set;}
        [DataMember(Name="digest")] public string Digest {get;set;}
        [DataMember(Name="browser_download_url")] public string Url {get;set;}
    }
    sealed class OrbitRelease {
        public string Tag,Digest;
        public long Size;
        public OrbitBuild Build;
        public Uri Page {get{return new Uri(OrbitRepo+"tag/"+Tag);}}
        public Uri File {get{return new Uri(OrbitRepo+"download/"+Tag+"/"+OrbitZip);}}
    }

    // A stable build stays on stable releases. Only a binary explicitly built
    // with a beta informational version can see beta release candidates.
    sealed class OrbitBuild : IComparable<OrbitBuild> {
        public Version Version;
        public int Beta;
        public bool BareBeta;
        public string ChannelSuffix {get{return Beta==0?"":BareBeta?"-beta":"-beta."+Beta;}}
        public int CompareTo(OrbitBuild other){
            int core=Version.CompareTo(other.Version);
            return core!=0?core:(Beta==0?int.MaxValue:Beta).CompareTo(other.Beta==0?int.MaxValue:other.Beta);
        }
    }

    static OrbitBuild ReadOrbitBuild(string tag){
        if(string.IsNullOrEmpty(tag)||tag.Length>64)return null;
        var m=Regex.Match(tag,@"\Av?([0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?)(-beta(?:\.([1-9][0-9]*))?)?\z");
        Version version;
        int beta=m.Groups[2].Success?1:0;
        if(!m.Success||!Version.TryParse(m.Groups[1].Value,out version)||
            (m.Groups[3].Success&&(!int.TryParse(m.Groups[3].Value,out beta)||beta==int.MaxValue)))return null;
        return new OrbitBuild{
            Version=new Version(version.Major,version.Minor,version.Build,Math.Max(0,version.Revision)),
            Beta=beta,BareBeta=m.Groups[2].Success&&!m.Groups[3].Success
        };
    }

    static OrbitBuild GetInstalledOrbitBuild(){
        var attr=(AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(typeof(Orbit).Assembly,
            typeof(AssemblyInformationalVersionAttribute));
        var build=ReadOrbitBuild(attr==null?null:attr.InformationalVersion);
        return build!=null&&build.Version.Equals(orbitVersion)?build:new OrbitBuild{Version=orbitVersion};
    }

    static string OrbitVersionLabel(OrbitBuild build){
        return "v"+build.Version.ToString(build.Version.Revision!=0?4:3)+build.ChannelSuffix;
    }

    static OrbitRelease ReadOrbitRelease(ReleaseReply reply,OrbitBuild installed){
        if(reply==null||reply.Draft)return null;
        var build=ReadOrbitBuild(reply.Tag);
        if(build==null||reply.Prerelease!=(build.Beta!=0)||(installed.Beta==0&&build.Beta!=0))return null;
        var release=new OrbitRelease{Tag=reply.Tag,Build=build};
        var assets=(reply.Assets??new ReleaseAsset[0]).Where(a=>a!=null&&a.Name==OrbitZip).Take(2).ToArray();
        if(assets.Length==1){
            var asset=assets[0];
            if(asset.State=="uploaded"&&asset.Size>0&&asset.Size<=MaxArchive&&asset.Digest!=null&&
                Regex.IsMatch(asset.Digest,@"\Asha256:[0-9a-fA-F]{64}\z")&&
                string.Equals(asset.Url,release.File.AbsoluteUri,StringComparison.Ordinal)){
                release.Size=asset.Size;
                release.Digest=asset.Digest.Substring(7);
            }
        }
        return release;
    }

    static OrbitRelease ParseOrbitRelease(ReleaseReply reply,OrbitBuild installed){
        var release=ReadOrbitRelease(reply,installed);
        return release!=null&&release.Build.CompareTo(installed)>0?release:null;
    }

    static OrbitRelease SelectOrbitRelease(ReleaseReply[] list,OrbitBuild installed){
        return EvaluateOrbitChannel(list,installed).Offer;
    }

    static OrbitChannelCheck EvaluateOrbitChannel(ReleaseReply[] list,OrbitBuild installed){
        OrbitRelease latest=null,offer=null;
        bool exact=false;
        foreach(var reply in (list??new ReleaseReply[0]).Take(20)){
            var release=ReadOrbitRelease(reply,installed);
            if(release==null)continue;
            if(latest==null||release.Build.CompareTo(latest.Build)>0)latest=release;
            if(release.Digest==null)continue;
            int order=release.Build.CompareTo(installed);
            if(order>0&&(offer==null||release.Build.CompareTo(offer.Build)>0))offer=release;
            // This compares release labels, not local executable provenance.
            if(order==0&&"v"+release.Tag.TrimStart('v')==OrbitVersionLabel(installed))exact=true;
        }
        return new OrbitChannelCheck{
            Offer=offer,
            State=offer!=null?OrbitVersionState.Outdated:
                latest==null?OrbitVersionState.Unavailable:
                latest.Build.CompareTo(installed)<0?OrbitVersionState.Ahead:
                latest.Build.CompareTo(installed)==0&&exact?OrbitVersionState.Current:OrbitVersionState.Unavailable
        };
    }

    static HttpWebRequest OrbitRequest(Uri uri,int timeout){
        // Framework-compiled portable builds may inherit SSL 3.0/TLS 1.0 defaults.
        // GitHub requires modern HTTPS. Set TLS 1.2 in the Orbit process only;
        // this changes neither Windows-wide policy nor certificate validation.
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var request=(HttpWebRequest)WebRequest.Create(uri);
        request.AllowAutoRedirect=false;
        request.Timeout=timeout;
        request.ReadWriteTimeout=timeout;
        request.UserAgent="Orbit-Community";
        return request;
    }

    static long CopyLimited(Stream from,Stream to,long limit){
        var buffer=new byte[32768];
        long total=0;
        int count;
        while((count=from.Read(buffer,0,buffer.Length))>0){
            total+=count;
            if(total>limit)throw new IOException("The update file exceeded its expected size.");
            to.Write(buffer,0,count);
        }
        return total;
    }

    static OrbitChannelCheck FetchOrbitRelease(){
        bool beta=installedOrbitBuild.Beta!=0;
        var req=OrbitRequest(new Uri(beta?OrbitBetaApi:OrbitApi),6000);
        req.Accept="application/vnd.github+json";
        using(var response=(HttpWebResponse)req.GetResponse())
        using(var source=response.GetResponseStream())
        using(var bytes=new MemoryStream()){
            if(response.StatusCode!=HttpStatusCode.OK)throw new IOException("GitHub did not return release information.");
            CopyLimited(source,bytes,beta?1024*1024:256*1024);bytes.Position=0;
            var serializer=new DataContractJsonSerializer(beta?typeof(ReleaseReply[]):typeof(ReleaseReply));
            var reply=serializer.ReadObject(bytes);
            return EvaluateOrbitChannel(beta?(ReleaseReply[])reply:new[]{(ReleaseReply)reply},installedOrbitBuild);
        }
    }

    void CheckForOrbitUpdate(){
        if(checkOrbitUpdates&&DateTime.UtcNow>=nextOrbitCheck)BeginOrbitUpdateCheck(null);
    }

    void BeginOrbitUpdateCheck(Action<string> feedback){
        if(orbitCheckRunning){
            if(feedback!=null)feedback("An update check is already running.");
            return;
        }
        orbitCheckRunning=true;
        checkedVersion=OrbitVersionState.Checking;
        UpdateVersionBadge();
        nextOrbitCheck=DateTime.UtcNow.AddHours(6);
        int generation=orbitCheckGeneration;
        ThreadPool.QueueUserWorkItem(_=>{
            OrbitChannelCheck result=null;
            string failure="Could not check GitHub. Try again shortly.";
            try{result=FetchOrbitRelease();}
            catch(WebException ex){
                if(ex.Status==WebExceptionStatus.SecureChannelFailure||ex.Status==WebExceptionStatus.TrustFailure)
                    failure="GitHub secure connection failed.";
                else if(ex.Status==WebExceptionStatus.Timeout)failure="GitHub check timed out.";
            }catch(IOException){}catch(SerializationException){}catch(System.Xml.XmlException){}
            try{
                BeginInvoke((Action)(()=>{
                    orbitCheckRunning=false;
                    if(generation!=orbitCheckGeneration){
                        if(feedback!=null)feedback("Update-check preferences changed.");
                        CheckForOrbitUpdate();
                        return;
                    }
                    if(result==null)nextOrbitCheck=DateTime.UtcNow.AddMinutes(15);
                    orbitUpdate=result==null?null:result.Offer;
                    checkedVersion=result==null?OrbitVersionState.Unavailable:result.State;
                    UpdateVersionBadge();
                    if(feedback!=null)
                        feedback(result==null?failure:VersionBadgeDescription());
                }));
            }catch(InvalidOperationException){}
        });
    }

    static string FileSha256(string path){
        using(var sha=SHA256.Create())
        using(var stream=File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
    }

    static bool MatchDigest(string path,string expected){
        return string.Equals(FileSha256(path),expected,StringComparison.OrdinalIgnoreCase);
    }

    static void DownloadOrbitRelease(OrbitRelease release,string path){
        Uri url=release.File;
        for(int redirects=0;redirects<=4;redirects++){
            var req=OrbitRequest(url,15000);
            using(var response=(HttpWebResponse)req.GetResponse()){
                int code=(int)response.StatusCode;
                if(code>=300&&code<400){
                    Uri next;
                    string loc=response.Headers[HttpResponseHeader.Location];
                    if(string.IsNullOrEmpty(loc)||!Uri.TryCreate(url,loc,out next)||next.Scheme!="https"||
                        next.Port!=443||next.UserInfo.Length!=0||
                        (next.Host!="release-assets.githubusercontent.com"&&next.Host!="objects.githubusercontent.com"))
                        throw new IOException("GitHub returned an unexpected download address.");
                    url=next;continue;
                }
                if(response.StatusCode!=HttpStatusCode.OK)throw new IOException("The release download is unavailable.");
                using(var input=response.GetResponseStream())
                using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    if(CopyLimited(input,output,release.Size)!=release.Size)
                        throw new IOException("The release download was incomplete.");
                }
                if(!MatchDigest(path,release.Digest))throw new IOException("The ZIP did not match GitHub's SHA-256 digest.");
                return;
            }
        }
        throw new IOException("GitHub redirected the download too many times.");
    }

    static string StageOrbitExecutable(string folder,OrbitRelease release){
        string zip=Path.Combine(folder,"release.zip"),staged=Path.Combine(folder,"next.exe");
        DownloadOrbitRelease(release,zip);
        using(var raw=File.OpenRead(zip))
        using(var archive=new ZipArchive(raw,ZipArchiveMode.Read)){
            var candidates=archive.Entries.Where(e=>string.Equals(e.FullName,"Orbit.exe",StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
            if(candidates.Length!=1||candidates[0].Length<=0||candidates[0].Length>MaxArchive)
                throw new IOException("The release ZIP must contain exactly one Orbit.exe at its root.");
            using(var from=candidates[0].Open())
            using(var to=new FileStream(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                if(CopyLimited(from,to,candidates[0].Length)!=candidates[0].Length)
                    throw new IOException("Orbit.exe could not be fully extracted.");
        }
        if(!OrbitExecutableMatches(staged,release.Build))
            throw new IOException("The executable version did not match the release.");
        return FileSha256(staged);
    }

    static bool OrbitExecutableMatches(string path,OrbitBuild expected){
        var candidate=AssemblyName.GetAssemblyName(path);
        if(!string.Equals(candidate.Name,"Orbit",StringComparison.OrdinalIgnoreCase)||
            !expected.Version.Equals(candidate.Version))return false;
        // The compiler writes AssemblyInformationalVersion into ProductVersion.
        // Use metadata from this exact staging file without loading/locking the executable.
        string product=FileVersionInfo.GetVersionInfo(path).ProductVersion;
        var actual=ReadOrbitBuild(product);
        return actual==null?expected.Beta==0&&string.IsNullOrEmpty(product):actual.CompareTo(expected)==0;
    }

    static bool ElevatedOrbit(){
        using(var identity=WindowsIdentity.GetCurrent())
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    void OpenOrbitRelease(OrbitRelease release){
        try{Process.Start(new ProcessStartInfo(release.Page.AbsoluteUri){UseShellExecute=true});}
        catch{MessageBox.Show(this,"Could not open your browser. Look for the update in the Orbit Community GitHub releases.","Orbit update");}
    }

    void UpdateFallback(OrbitRelease release,string reason){
        if(MessageBox.Show(this,reason+"\n\nOpen the official release page instead?",
            "Orbit update",MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)OpenOrbitRelease(release);
    }

    void TryApplyOrbitUpdate(){
        if(applyOrbitUpdate==null||orbitModalDepth!=0||editing||pressed>=0)return;
        var apply=applyOrbitUpdate;applyOrbitUpdate=null;apply();
    }

    void OfferOrbitUpdate(){
        var release=orbitUpdate;
        if(release==null)return;
        if(orbitInstalling){MessageBox.Show(this,"Orbit is downloading and verifying the update.","Orbit update");return;}
        if(applyOrbitUpdate!=null){MessageBox.Show(this,"The update is ready. Finish editing the Deck to let Orbit reopen.","Orbit update");return;}
        if(release.Digest==null||ElevatedOrbit()||
            !string.Equals(Path.GetFileName(Application.ExecutablePath),"Orbit.exe",StringComparison.OrdinalIgnoreCase)){
            UpdateFallback(release,"This copy or release does not support a verified in-app update.");return;
        }
        if(MessageBox.Show(this,"Install Orbit "+release.Tag+"? You can keep using Orbit while it downloads.\n\nIt will close briefly and reopen automatically. Your settings and Deck are kept.",
            "Orbit update available",MessageBoxButtons.YesNo,MessageBoxIcon.Information)!=DialogResult.Yes)return;
        string token=Guid.NewGuid().ToString("N");
        string folder=Path.Combine(Path.GetDirectoryName(Application.ExecutablePath),UpdatePrefix+token);
        int pid=Process.GetCurrentProcess().Id;
        orbitInstalling=true;
        ThreadPool.QueueUserWorkItem(_=>{
            string error=null,hash=null;
            try{
                Directory.CreateDirectory(folder);
                hash=StageOrbitExecutable(folder,release);
                File.Copy(Application.ExecutablePath,Path.Combine(folder,HelperExe));
            }catch(Exception ex){error=ex.Message;CleanOrbitUpdate(folder,false);}
            try{
                BeginInvoke((Action)(()=>{
                    orbitInstalling=false;
                    if(error!=null){UpdateFallback(release,error);return;}
                    applyOrbitUpdate=()=>{
                        int display=Array.FindIndex(Screen.AllScreens,s=>s.DeviceName==(SelectedDisplay()??Screen.FromControl(this)).DeviceName)+1;
                        try{
                            var start=new ProcessStartInfo(Path.Combine(folder,HelperExe),
                                "--orbit-apply-update "+pid+" "+hash+" "+display+" "+(full?"1":"0")+" "+(deck?bank:-1)){
                                WorkingDirectory=folder,UseShellExecute=false
                            };
                            using(var helper=Process.Start(start))if(helper==null)throw new IOException("Could not start the updater.");
                            Close();
                        }catch(Exception ex){CleanOrbitUpdate(folder,false);UpdateFallback(release,ex.Message);}
                    };
                    TryApplyOrbitUpdate();
                }));
            }catch(InvalidOperationException){CleanOrbitUpdate(folder,false);}
        });
    }

    static bool RunOrbitUpdateHelper(string[] args){
        if(args.Length==0||args[0]!="--orbit-apply-update")return false;
        string folder=Path.GetDirectoryName(Application.ExecutablePath);
        string name=Path.GetFileName(folder);
        int pid,display,page;
        if(args.Length!=6||!string.Equals(Path.GetFileName(Application.ExecutablePath),HelperExe,StringComparison.OrdinalIgnoreCase)||
            !Regex.IsMatch(name??"",UpdatePrefix+@"[0-9a-f]{32}\z")||!(name??"").StartsWith(UpdatePrefix,StringComparison.Ordinal)||
            !int.TryParse(args[1],out pid)||pid<=0||!Regex.IsMatch(args[2],@"\A[0-9a-fA-F]{64}\z")||
            !int.TryParse(args[3],out display)||display<0||(args[4]!="0"&&args[4]!="1")||
            !int.TryParse(args[5],out page)||page< -1||page>=DeckPageLimit||ElevatedOrbit())return true;
        string target=Path.Combine(Directory.GetParent(folder).FullName,"Orbit.exe");
        string reopen=OrbitReopenArgs(display,args[4]=="1",page);
        string failure=ApplyOrbitUpdate(folder,target,pid,args[2],reopen,
            "--orbit-clean-update "+name.Substring(UpdatePrefix.Length));
        if(failure!=null)MessageBox.Show(failure,"Orbit update");
        return true;
    }

    static string OrbitReopenArgs(int display,bool fullScreen,int page){
        return (display>0?"--display "+display+" ":"")+(fullScreen?"--fullscreen ":"")+
            (page>=0?"--orbit-resume-deck "+page+" ":"");
    }

    // The production helper validates its own path, arguments and privilege
    // before entering this operation. CI exercises the same file/process path
    // in an isolated temporary directory without weakening those checks.
    static string ApplyOrbitUpdate(string folder,string target,int pid,string hash,string reopen,string cleanup){
        string staged=Path.Combine(folder,"next.exe"),backup=Path.Combine(folder,"previous.exe");
        bool canRestart=false,replaced=false;
        try{
            Process old=null;
            try{old=Process.GetProcessById(pid);}catch(ArgumentException){}
            if(old!=null)using(old){
                if(!old.WaitForExit(20000))throw new IOException("Orbit did not close, so no files were replaced.");
            }
            canRestart=true;
            if(!MatchDigest(staged,hash))throw new IOException("The staged executable changed before installation.");
            File.Replace(staged,target,backup);
            replaced=true;
            using(var app=StartUpdatedOrbit(target,reopen+cleanup)){
                if(app.WaitForExit(2500))throw new IOException("The updated build closed immediately.");
            }
        }catch(Exception ex){
            bool recovered=!replaced;
            try{
                if(replaced){File.Replace(backup,target,null);recovered=true;}
                if(canRestart&&recovered)using(var app=StartUpdatedOrbit(target,reopen)){}
            }catch{recovered=false;}
            string detail=!recovered&&File.Exists(backup)?"\n\nThe previous executable is still in: "+backup:"";
            return "Orbit could not install the update. "+ex.Message+detail;
        }
        return null;
    }

    static Process StartUpdatedOrbit(string target,string args){
        var app=Process.Start(new ProcessStartInfo(target,args){WorkingDirectory=Path.GetDirectoryName(target),UseShellExecute=false});
        if(app==null)throw new IOException("Orbit could not be reopened.");
        return app;
    }

    static void QueueOrbitUpdateCleanup(string[] args){
        int option=Array.IndexOf(args,"--orbit-clean-update");
        if(option<0||option+1>=args.Length||!Regex.IsMatch(args[option+1],@"\A[0-9a-f]{32}\z"))return;
        string folder=Path.Combine(Path.GetDirectoryName(Application.ExecutablePath),UpdatePrefix+args[option+1]);
        ThreadPool.QueueUserWorkItem(_=>{
            Thread.Sleep(6500);
            CleanOrbitUpdate(folder,true);
        });
    }

    static void CleanOrbitUpdate(string folder,bool includeBackup){
        try{
            if(!Directory.Exists(folder)||(File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)return;
            foreach(string file in new[]{"next.exe","release.zip",HelperExe})File.Delete(Path.Combine(folder,file));
            if(includeBackup)File.Delete(Path.Combine(folder,"previous.exe"));
            Directory.Delete(folder,false);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
}
