using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

partial class Orbit {
    const string PresentMonAsset="PresentMon-2.6.1-x64.exe";
    const string PresentMonPage="https://github.com/GameTechDev/PresentMon/releases/tag/v2.6.1";
    const string PresentMonDigest="809c339627136cb618b1c702a330045614d90bed42a9a4c74f0d817d8142845a";
    const int PresentMonAssetSize=980320;
    const int MaxFpsApps=12, MaxPresentMonSize=32*1024*1024;
    sealed class FpsConfig {
        internal bool Enabled, Foreground;
        internal string Tool="", Digest="";
        internal string[] Apps=new string[0];
    }
    FpsConfig fpsConfig=new FpsConfig{Foreground=true};
    string FpsSettingsFile {get{return Path.Combine(Path.GetDirectoryName(settingsFile),"fps-v1.txt");}}
    static string SafeAppName(string value){
        if(string.IsNullOrWhiteSpace(value))return "";
        value=value.Trim();
        if(value.Length>90||!value.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||
           value.Length<=4||value.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
           value.Any(c=>char.IsControl(c))||value.StartsWith(".",StringComparison.Ordinal))return "";
        return value;
    }
    static string[] NormalizeFpsApps(IEnumerable<string> apps){
        return apps.Select(SafeAppName).Where(x=>x.Length!=0).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxFpsApps).ToArray();
    }
    static bool IsPresentMonName(string path){
        return !string.IsNullOrEmpty(path)&&Regex.IsMatch(Path.GetFileName(path)??"",
            @"\APresentMon(?:-[0-9][0-9A-Za-z.\-]*-x64)?\.exe\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    static string SafeProviderPath(string value){
        try{
            if(string.IsNullOrEmpty(value)||value.Length<4||!char.IsLetter(value[0])||
               value[1]!=':'||value[2]!='\\'||!IsPresentMonName(value))return "";
            string path=Path.GetFullPath(value);
            return new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Fixed?path:"";
        }catch(ArgumentException){return "";}catch(IOException){return "";}catch(UnauthorizedAccessException){return "";}catch(NotSupportedException){return "";}
    }
    static FpsConfig ParseFpsSettings(string[] lines){
        var blank=new FpsConfig{Foreground=true};
        if(lines==null||lines.Length<5||lines.Length>5+MaxFpsApps||lines[0]!="ORBIT-FPS-1")return blank;
        try{
            if((lines[1]!="on"&&lines[1]!="off")||(lines[2]!="foreground"&&lines[2]!="selected"))return blank;
            string tool=SafeProviderPath(Encoding.UTF8.GetString(Convert.FromBase64String(lines[3])));
            string digest=lines[4];
            if(tool.Length!=0&&!Regex.IsMatch(digest,@"\A[0-9A-Fa-f]{64}\z"))return blank;
            string[] apps=NormalizeFpsApps(lines.Skip(5));
            bool foreground=lines[2]=="foreground";
            return new FpsConfig{Enabled=lines[1]=="on"&&tool.Length!=0&&(foreground||apps.Length!=0),
                Foreground=foreground,Tool=tool,Digest=tool.Length==0?"":digest,Apps=apps};
        }catch(FormatException){return blank;}
    }
    static string[] WriteFpsSettings(FpsConfig value){
        return new[]{"ORBIT-FPS-1",value.Enabled?"on":"off",value.Foreground?"foreground":"selected",
            Convert.ToBase64String(Encoding.UTF8.GetBytes(value.Tool)),value.Digest}.Concat(value.Apps).ToArray();
    }
    void LoadFpsSettings(){
        try{
            var path=FpsSettingsFile;
            if(File.Exists(path)&&new FileInfo(path).Length<=8192)fpsConfig=ParseFpsSettings(File.ReadAllLines(path));
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void SaveFpsSettings(FpsConfig value){
        string path=FpsSettingsFile, temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        try{
            File.WriteAllLines(temp,WriteFpsSettings(value));
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
        fpsConfig=value;
        ResetFpsTarget();
    }

    static IEnumerable<string> FindFpsProviders(){
        string program=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string user=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var roots=new[]{"PresentMon","Intel\\PresentMon","Intel\\Intel PresentMon","Intel PresentMon"}.Where(x=>program.Length!=0)
            .Select(x=>Path.Combine(program,x)).Concat(new[]{
                local.Length==0?"":Path.Combine(local,"Programs","PresentMon"),
                user.Length==0?"":Path.Combine(user,"Downloads"),
                local.Length==0?"":Path.Combine(local,"OrbitCommunity","providers")
            });
        var found=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string root in roots){
            if(root.Length==0||!Directory.Exists(root))continue;
            string[] nearby;
            try{
                if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)continue;
                nearby=new[]{Path.Combine(root,PresentMonAsset),Path.Combine(root,"PresentMon.exe")}.Concat(
                    Directory.EnumerateFiles(root,"PresentMon*.exe",SearchOption.TopDirectoryOnly).Take(12)).ToArray();
            }catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
            foreach(string file in nearby){
                string safe=SafeProviderPath(file);
                if(safe.Length!=0&&File.Exists(safe)&&found.Add(safe))yield return safe;
            }
        }
    }
    static FileStream OpenProvider(string path){
        string safe=SafeProviderPath(path);
        if(safe.Length==0)throw new IOException("Choose a local PresentMon CLI executable.");
        var stream=new FileStream(safe,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length<=0||stream.Length>MaxPresentMonSize){stream.Dispose();throw new IOException("That file size does not match PresentMon CLI.");}
        return stream;
    }
    static string ProviderDigest(Stream stream){
        using(var sha=System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
    }
    static string ConfirmProvider(Form owner,string path){
        try{
            string digest;
            using(var stream=OpenProvider(path))digest=ProviderDigest(stream);
            bool official=string.Equals(digest,PresentMonDigest,StringComparison.OrdinalIgnoreCase);
            string assessment=official?"Matches the SHA-256 fingerprint of the official Intel PresentMon 2.6.1 x64 asset.":
                "Not the pinned 2.6.1 download. Continue only if you know this is an official Intel PresentMon 2.6.1 or compatible newer 2.x console executable.";
            return MessageBox.Show(owner,assessment+"\n\n"+path+"\n\nAllow Orbit to run this exact file for FPS capture?",
                "Approve PresentMon CLI",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes?digest:"";
        }catch(IOException ex){MessageBox.Show(owner,ex.Message,"Could not read PresentMon");return "";}
        catch(UnauthorizedAccessException ex){MessageBox.Show(owner,ex.Message,"Could not read PresentMon");return "";}
    }

    static string DownloadPresentMon(string folder){
        Directory.CreateDirectory(folder);
        string finalPath=Path.Combine(folder,PresentMonAsset);
        if(File.Exists(finalPath)){
            using(var existing=OpenProvider(finalPath))
                if(existing.Length==PresentMonAssetSize&&string.Equals(ProviderDigest(existing),PresentMonDigest,StringComparison.OrdinalIgnoreCase))return finalPath;
            throw new IOException("A different file already exists in Orbit's provider folder. Use Browse to select another official copy.");
        }
        string staging=Path.Combine(folder,"download-"+Guid.NewGuid().ToString("N")+".tmp");
        try{
            Uri url=new Uri("https://github.com/GameTechDev/PresentMon/releases/download/v2.6.1/"+PresentMonAsset);
            bool obtained=false;
            for(int redirects=0;redirects<=3;redirects++){
                var request=OrbitRequest(url,12000);
                using(var response=(HttpWebResponse)request.GetResponse()){
                    int code=(int)response.StatusCode;
                    if(code>=300&&code<400){
                        Uri next;
                        string location=response.Headers[HttpResponseHeader.Location];
                        if(string.IsNullOrEmpty(location)||!Uri.TryCreate(url,location,out next)||next.Scheme!="https"||
                           next.Port!=443||next.UserInfo.Length!=0||
                           (next.Host!="release-assets.githubusercontent.com"&&next.Host!="objects.githubusercontent.com"))
                            throw new IOException("Unexpected PresentMon download redirect.");
                        url=next;continue;
                    }
                    if(response.StatusCode!=HttpStatusCode.OK||
                        (response.ContentLength>=0&&response.ContentLength!=PresentMonAssetSize))
                        throw new IOException("PresentMon download length did not match the official asset.");
                    using(var input=response.GetResponseStream())
                    using(var output=new FileStream(staging,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        if(CopyLimited(input,output,PresentMonAssetSize)!=PresentMonAssetSize)
                            throw new IOException("PresentMon download was incomplete.");
                    obtained=true;
                    break;
                }
            }
            if(!obtained)throw new IOException("GitHub redirected the PresentMon download too many times.");
            using(var input=File.OpenRead(staging))
                if(!string.Equals(ProviderDigest(input),PresentMonDigest,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("PresentMon did not match the pinned official SHA-256 fingerprint.");
            File.Move(staging,finalPath);
            return finalPath;
        }finally{
            if(File.Exists(staging))try{File.Delete(staging);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }

    void ConfigureFps(Form owner){
        string tool=fpsConfig.Tool, digest=fpsConfig.Digest;
        using(var fps=new Form{Text="FPS setup",ClientSize=new Size(600,505),StartPosition=FormStartPosition.CenterParent,
            Font=owner.Font,BackColor=BackColor,ForeColor=ink,AutoScroll=true,FormBorderStyle=FormBorderStyle.FixedDialog,
            MinimizeBox=false,MaximizeBox=false}){
            var enable=new CheckBox{Text="Enable FPS on the Dashboard and Live FPS tiles",Checked=fpsConfig.Enabled,Left=18,Top=15,Width=550};
            var instructions=new Label{Left=18,Top=48,Width=556,Height=40,Text="1. Choose Intel PresentMon CLI. If it isn't installed, download the x64 .exe and pick Find or Browse."};
            var provider=new Label{Left=18,Top=91,Width=554,Height=24,ForeColor=dim,AutoEllipsis=true,Text=tool.Length==0?"No provider approved":Path.GetFileName(tool)};
            var find=new Button{Left=18,Top=119,Width=113,Height=35,Text="Find"};
            var browse=new Button{Left=141,Top=119,Width=113,Height=35,Text="Browse"};
            var download=new Button{Left=265,Top=119,Width=203,Height=35,Text="Download official CLI"};
            var manual=new Button{Left=478,Top=119,Width=93,Height=35,Text="GitHub"};
            Action<string> choose=path=>{
                string value=ConfirmProvider(fps,path);
                if(value.Length==0)return;
                tool=SafeProviderPath(path);digest=value;provider.Text=Path.GetFileName(tool);enable.Checked=true;
            };
            find.Click+=(s,e)=>{
                var matches=FindFpsProviders().Take(12).ToArray();
                if(matches.Length==0){
                    MessageBox.Show(fps,"No CLI found in the usual folders. Use the official download, then Browse for the x64 .exe.","Find PresentMon");
                    return;
                }
                if(matches.Length==1){choose(matches[0]);return;}
                using(var select=new Form{Text="Select a PresentMon CLI",ClientSize=new Size(520,230),StartPosition=FormStartPosition.CenterParent,
                    MinimizeBox=false,MaximizeBox=false,Font=fps.Font}){
                    var paths=new ListBox{Left=12,Top=12,Width=495,Height=162,HorizontalScrollbar=true};
                    paths.Items.AddRange(matches);paths.SelectedIndex=0;
                    var confirm=new Button{Left=370,Top=181,Width=134,Height=35,Text="Choose",DialogResult=DialogResult.OK};
                    select.Controls.AddRange(new Control[]{paths,confirm});select.AcceptButton=confirm;
                    if(select.ShowDialog(fps)==DialogResult.OK&&paths.SelectedItem!=null)choose(paths.SelectedItem.ToString());
                }
            };
            browse.Click+=(s,e)=>{
                using(var pick=new OpenFileDialog{Title="Select the Intel PresentMon x64 CLI",Filter="PresentMon CLI|PresentMon*.exe"}){
                    if(pick.ShowDialog(fps)==DialogResult.OK)choose(pick.FileName);
                }
            };
            manual.Click+=(s,e)=>{
                try{using(var launched=Process.Start(new ProcessStartInfo(PresentMonPage){UseShellExecute=true})){}}
                catch(Exception){MessageBox.Show(fps,"Open the official GameTechDev/PresentMon releases page and download "+PresentMonAsset+".","Open download");}
            };
            download.Click+=(s,e)=>{
                if(MessageBox.Show(fps,"Download and verify the pinned Intel PresentMon 2.6.1 x64 console executable from GitHub?\n\nNothing runs until you enable FPS and save this setup.","Download official PresentMon",
                    MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                string folder=Path.Combine(Path.GetDirectoryName(FpsSettingsFile),"providers");
                download.Enabled=find.Enabled=browse.Enabled=false;provider.Text="Downloading and verifying PresentMon…";
                ThreadPool.QueueUserWorkItem(_=>{
                    string result="",error="";
                    try{result=DownloadPresentMon(folder);}
                    catch(Exception){error="Official download could not be verified. Use GitHub and Browse instead.";}
                    try{fps.BeginInvoke((Action)(()=>{
                        if(fps.IsDisposed)return;
                        download.Enabled=find.Enabled=browse.Enabled=true;
                        if(error.Length!=0){provider.Text=error;return;}
                        tool=result;digest=PresentMonDigest;
                        provider.Text=Path.GetFileName(tool)+" · verified download";
                    }));}catch(InvalidOperationException){}
                });
            };
            var targetHelp=new Label{Left=18,Top=169,Width=550,Height=25,Text="2. Choose which apps Orbit should measure."};
            var foreground=new RadioButton{Left=18,Top=196,Width=260,Text="App I’m using (foreground)",Checked=fpsConfig.Foreground};
            var selected=new RadioButton{Left=290,Top=196,Width=267,Text="Only apps I select",Checked=!fpsConfig.Foreground};
            var list=new CheckedListBox{Left=18,Top=228,Width=553,Height=137,CheckOnClick=true,IntegralHeight=false,BackColor=BackColor,ForeColor=ink};
            Action<string[]> refresh=remember=>{
                list.Items.Clear();
                var entries=GetFrameApps(true).GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase)
                    .Select(g=>g.First()).OrderBy(x=>x.Title,StringComparer.CurrentCultureIgnoreCase).Take(80).ToArray();
                foreach(var item in entries)list.Items.Add(item,remember.Contains(item.Name,StringComparer.OrdinalIgnoreCase));
                foreach(string name in remember.Where(n=>!entries.Any(a=>string.Equals(a.Name,n,StringComparison.OrdinalIgnoreCase))))
                    list.Items.Add(new FrameApp(0,name,"Not running",IntPtr.Zero),true);
            };
            Func<string[]> checkedApps=()=>NormalizeFpsApps(list.CheckedItems.Cast<FrameApp>().Select(a=>a.Name));
            refresh(fpsConfig.Apps);
            var reload=new Button{Left=18,Top=374,Width=162,Height=35,Text="Refresh running apps"};
            reload.Click+=(s,e)=>refresh(checkedApps());
            var hint=new Label{Left=190,Top=378,Width=382,Height=39,Text="Open your game first, then refresh. Orbit remembers your choices.",ForeColor=dim};
            Action toggle=()=>{list.Enabled=reload.Enabled=selected.Checked;};
            selected.CheckedChanged+=(s,e)=>toggle();toggle();
            var status=new Label{Left=18,Top=417,Width=555,Height=29,Text=frameDetail,ForeColor=dim,AutoEllipsis=true};
            var ok=new Button{Left=410,Top=454,Width=160,Height=41,Text="Save FPS setup"};
            var cancel=new Button{Left=245,Top=454,Width=150,Height=41,Text="Cancel",DialogResult=DialogResult.Cancel};
            ok.Click+=(s,e)=>{
                var apps=checkedApps();
                if(enable.Checked&&tool.Length==0){status.Text="Choose or find PresentMon first.";return;}
                if(enable.Checked&&selected.Checked&&apps.Length==0){status.Text="Select a running app, or use foreground mode.";return;}
                if(list.CheckedItems.Count>MaxFpsApps){status.Text="Select up to "+MaxFpsApps+" apps.";return;}
                try{
                    SaveFpsSettings(new FpsConfig{Enabled=enable.Checked,Foreground=foreground.Checked,Tool=tool,Digest=digest,Apps=apps});
                    fps.DialogResult=DialogResult.OK;
                }catch(IOException ex){status.Text="Could not save FPS setup: "+ex.Message;}
                catch(UnauthorizedAccessException ex){status.Text="Could not save FPS setup: "+ex.Message;}
            };
            fps.Controls.AddRange(new Control[]{enable,instructions,provider,find,browse,download,manual,targetHelp,foreground,selected,
                list,reload,hint,status,ok,cancel});
            fps.AcceptButton=ok;fps.CancelButton=cancel;
            fps.Height=Math.Min(fps.Height,Screen.FromControl(owner).WorkingArea.Height);
            fps.ShowDialog(owner);
        }
    }
}
