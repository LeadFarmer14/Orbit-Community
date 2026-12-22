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
    FpsConfig fpsConfig=new FpsConfig();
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
        var blank=new FpsConfig();
        if(lines==null||lines.Length<5||lines.Length>5+MaxFpsApps||lines[0]!="ORBIT-FPS-1")return blank;
        try{
            if((lines[1]!="on"&&lines[1]!="off")||(lines[2]!="foreground"&&lines[2]!="selected"))return blank;
            string stored=Encoding.UTF8.GetString(Convert.FromBase64String(lines[3]));
            string tool=stored==BundledFps?BundledFps:SafeProviderPath(stored);
            string digest=lines[4];
            if(tool==BundledFps&&!string.Equals(digest,PresentMonDigest,StringComparison.OrdinalIgnoreCase))return blank;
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
            if(HasResource(EmbeddedFpsResource)){
                fpsConfig.Tool=BundledFps;fpsConfig.Digest=PresentMonDigest;
            }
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
            return OrbitDialog.Show(owner,assessment+"\n\n"+path+"\n\nAllow Orbit to run this exact file for FPS capture?",
                "Approve PresentMon CLI",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes?digest:"";
        }catch(IOException ex){OrbitDialog.Show(owner,ex.Message,"Could not read PresentMon");return "";}
        catch(UnauthorizedAccessException ex){OrbitDialog.Show(owner,ex.Message,"Could not read PresentMon");return "";}
    }

    static Uri PresentMonRedirect(Uri current,string location){
        Uri next;
        if(string.IsNullOrEmpty(location)||!Uri.TryCreate(current,location,out next)||next.Scheme!="https"||
           next.Port!=443||next.UserInfo.Length!=0||
           (next.Host!="release-assets.githubusercontent.com"&&next.Host!="objects.githubusercontent.com"))
            throw new IOException("Unexpected PresentMon download redirect.");
        return next;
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
                        url=PresentMonRedirect(url,response.Headers[HttpResponseHeader.Location]);
                        continue;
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

    static string FpsSetupError(bool enabled,bool approved,bool providerExists,bool foreground,int selectedCount){
        if(selectedCount>MaxFpsApps)return "Select up to "+MaxFpsApps+" apps.";
        if(!enabled)return "";
        if(!approved)return "PresentMon required. Choose Download official CLI, Find or Browse.";
        if(!providerExists)return "PresentMon is missing. Download or approve a local copy again.";
        if(!foreground&&selectedCount==0)return "Select a running app, or use foreground mode.";
        return "";
    }
    static string FpsSetupGuidance(bool enabled,bool approved,bool providerExists,bool foreground,int selectedCount){
        string error=FpsSetupError(enabled,approved,providerExists,foreground,selectedCount);
        if(error.Length!=0)return error;
        if(!enabled)return approved&&providerExists?
            "Tracking is OFF. Enable FPS above and save to start measuring.":
            "Tracking is OFF. Approve PresentMon, enable FPS above, then save.";
        return "Ready to enable FPS. Capture runs only when a Dashboard or Live FPS tile is visible.";
    }
    static string FpsSaveCaption(bool enabled){return enabled?"Enable and save FPS":"Save with FPS off";}

    void ConfigureFps(Form owner){
        if(HasResource(EmbeddedFpsResource)){ConfigureBundledFps(owner);return;}
        ConfigureLegacyFps(owner);
    }
    void ConfigureBundledFps(Form owner){
        using(var fps=new Form{Text="FPS setup",ClientSize=new Size(600,405),StartPosition=FormStartPosition.CenterParent,
            Font=owner.Font,BackColor=BackColor,ForeColor=ink,AutoScroll=true,FormBorderStyle=FormBorderStyle.FixedDialog,
            MinimizeBox=false,MaximizeBox=false}){
            var enable=new CheckBox{Name="EnableFps",Text="Enable FPS tracking (optional)",Checked=fpsConfig.Enabled,Left=18,Top=15,Width=550};
            var info=new Label{Left=18,Top=49,Width=555,Height=42,ForeColor=dim,Text="FPS capture is included with ORBIT. No additional download or installation is needed."};
            var foreground=new RadioButton{Left=18,Top=95,Width=265,Text="App I’m using (foreground)",Checked=fpsConfig.Foreground};
            var selected=new RadioButton{Left=290,Top=95,Width=275,Text="Only apps I select",Checked=!fpsConfig.Foreground};
            var list=new CheckedListBox{Left=18,Top=125,Width=553,Height=135,CheckOnClick=true,IntegralHeight=false,BackColor=BackColor,ForeColor=ink};
            Func<string[]> checkedApps=()=>NormalizeFpsApps(list.CheckedItems.Cast<FrameApp>().Select(a=>a.Name));
            Action<string[]> reloadApps=remember=>{
                list.Items.Clear();
                var entries=GetFrameApps(true).GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).Select(g=>g.First())
                    .OrderBy(x=>x.Title,StringComparer.CurrentCultureIgnoreCase).Take(80).ToArray();
                foreach(var item in entries)list.Items.Add(item,remember.Contains(item.Name,StringComparer.OrdinalIgnoreCase));
                foreach(string name in remember.Where(n=>!entries.Any(a=>string.Equals(a.Name,n,StringComparison.OrdinalIgnoreCase))))
                    list.Items.Add(new FrameApp(0,name,"Not running",IntPtr.Zero),true);
            };
            reloadApps(fpsConfig.Apps);
            var reload=new Button{Left=18,Top=268,Width=170,Height=35,Text="Refresh running apps"};
            var status=new Label{Name="FpsSetupStatus",Left=18,Top=309,Width=555,Height=39,ForeColor=dim};
            var ok=new Button{Name="FpsSave",Left=380,Top=354,Width=190,Height=37};
            var cancel=new Button{Left=215,Top=354,Width=150,Height=37,Text="Cancel",DialogResult=DialogResult.Cancel};
            Action<int> update=count=>{
                list.Enabled=reload.Enabled=selected.Checked;ok.Text=FpsSaveCaption(enable.Checked);
                status.Text=FpsSetupGuidance(enable.Checked,true,true,foreground.Checked,count);
            };
            reload.Click+=(s,e)=>{reloadApps(checkedApps());update(list.CheckedItems.Count);};
            selected.CheckedChanged+=(s,e)=>update(list.CheckedItems.Count);
            enable.CheckedChanged+=(s,e)=>update(list.CheckedItems.Count);
            list.ItemCheck+=(s,e)=>update(list.CheckedItems.Count+(e.NewValue==CheckState.Checked?1:0)-(e.CurrentValue==CheckState.Checked?1:0));
            ok.Click+=(s,e)=>{
                var error=FpsSetupError(enable.Checked,true,true,foreground.Checked,list.CheckedItems.Count);
                if(error!=""){status.Text=error;return;}
                try{SaveFpsSettings(new FpsConfig{Enabled=enable.Checked,Foreground=foreground.Checked,Tool=BundledFps,Digest=PresentMonDigest,Apps=checkedApps()});fps.DialogResult=DialogResult.OK;}
                catch(IOException){status.Text="Could not save FPS settings.";}
                catch(UnauthorizedAccessException){status.Text="Could not save FPS settings.";}
            };
            fps.Controls.AddRange(new Control[]{enable,info,foreground,selected,list,reload,status,ok,cancel});
            fps.AcceptButton=ok;fps.CancelButton=cancel;update(list.CheckedItems.Count);
            OrbitChrome.Apply(fps,owner,BackColor,ink,gold);fps.ShowDialog(owner);
        }
    }
    void ConfigureLegacyFps(Form owner){
        string tool=fpsConfig.Tool, digest=fpsConfig.Digest;
        bool providerBusy=false;
        Action<int> refreshStatus=_=>{};
        using(var fps=new Form{Text="FPS setup",ClientSize=new Size(600,530),StartPosition=FormStartPosition.CenterParent,
            Font=owner.Font,BackColor=BackColor,ForeColor=ink,AutoScroll=true,FormBorderStyle=FormBorderStyle.FixedDialog,
            MinimizeBox=false,MaximizeBox=false}){
            var enable=new CheckBox{Name="EnableFps",Text="Enable FPS tracking (optional)",Checked=fpsConfig.Enabled,Left=18,Top=15,Width=550};
            var instructions=new Label{Left=18,Top=48,Width=556,Height=40,Text="1. Approve Intel PresentMon CLI. Use Download official CLI, Find or Browse. FPS needs this provider."};
            var provider=new Label{Left=18,Top=91,Width=554,Height=24,ForeColor=dim,AutoEllipsis=true,Text=tool.Length==0?"PresentMon required · not approved":
                File.Exists(tool)?Path.GetFileName(tool):"Approved PresentMon file is missing"};
            var find=new Button{Left=18,Top=119,Width=113,Height=35,Text="Find"};
            var browse=new Button{Left=141,Top=119,Width=113,Height=35,Text="Browse"};
            var download=new Button{Left=265,Top=119,Width=203,Height=35,Text="Download official CLI"};
            var manual=new Button{Left=478,Top=119,Width=93,Height=35,Text="GitHub"};
            Action<string> choose=path=>{
                string value=ConfirmProvider(fps,path);
                if(value.Length==0)return;
                tool=SafeProviderPath(path);digest=value;provider.Text=Path.GetFileName(tool)+" · approved";refreshStatus(-1);
            };
            find.Click+=(s,e)=>{
                var matches=FindFpsProviders().Take(12).ToArray();
                if(matches.Length==0){
                    OrbitDialog.Show(fps,"No CLI found in the usual folders. Use the official download, then Browse for the x64 .exe.","Find PresentMon");
                    return;
                }
                if(matches.Length==1){choose(matches[0]);return;}
                using(var select=new Form{Text="Select a PresentMon CLI",ClientSize=new Size(520,230),StartPosition=FormStartPosition.CenterParent,
                    MinimizeBox=false,MaximizeBox=false,Font=fps.Font}){
                    var paths=new ListBox{Left=12,Top=12,Width=495,Height=162,HorizontalScrollbar=true};
                    paths.Items.AddRange(matches);paths.SelectedIndex=0;
                    var confirm=new Button{Left=370,Top=181,Width=134,Height=35,Text="Choose",DialogResult=DialogResult.OK};
                    select.Controls.AddRange(new Control[]{paths,confirm});select.AcceptButton=confirm;
                    OrbitChrome.Apply(select,fps,BackColor,ink,gold);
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
                catch(Exception){OrbitDialog.Show(fps,"Open the official GameTechDev/PresentMon releases page and download "+PresentMonAsset+".","Open download");}
            };
            download.Click+=(s,e)=>{
                if(OrbitDialog.Show(fps,"Download and verify the pinned Intel PresentMon 2.6.1 x64 console executable from GitHub?\n\nNothing runs until you enable FPS and save this setup.","Download official PresentMon",
                    MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                string folder=Path.Combine(Path.GetDirectoryName(FpsSettingsFile),"providers");
                download.Enabled=find.Enabled=browse.Enabled=false;providerBusy=true;provider.Text="Downloading and verifying PresentMon…";refreshStatus(-1);
                ThreadPool.QueueUserWorkItem(_=>{
                    string result="",error="";
                    try{result=DownloadPresentMon(folder);}
                    catch(Exception){error="Official download could not be verified. Use GitHub and Browse instead.";}
                    try{fps.BeginInvoke((Action)(()=>{
                        if(fps.IsDisposed)return;
                        download.Enabled=find.Enabled=browse.Enabled=true;providerBusy=false;
                        if(error.Length!=0){provider.Text=error;refreshStatus(-1);return;}
                        tool=result;digest=PresentMonDigest;
                        provider.Text=Path.GetFileName(tool)+" · verified download";
                        refreshStatus(-1);
                    }));}catch(InvalidOperationException){}
                });
            };
            var targetHelp=new Label{Left=18,Top=169,Width=550,Height=25,Text="2. Choose apps to track. A selection alone does not enable FPS."};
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
            reload.Click+=(s,e)=>{refresh(checkedApps());refreshStatus(-1);};
            var hint=new Label{Left=190,Top=378,Width=382,Height=39,Text="Open your game first, then refresh. Orbit remembers your choices.",ForeColor=dim};
            Action toggle=()=>{list.Enabled=reload.Enabled=selected.Checked;};
            selected.CheckedChanged+=(s,e)=>toggle();toggle();
            var status=new Label{Name="FpsSetupStatus",Left=18,Top=417,Width=555,Height=56,ForeColor=dim};
            var ok=new Button{Name="FpsSave",Left=380,Top=479,Width=190,Height=41};
            var cancel=new Button{Left=215,Top=479,Width=150,Height=41,Text="Cancel",DialogResult=DialogResult.Cancel};
            Func<bool> providerApproved=()=>tool.Length!=0&&Regex.IsMatch(digest,@"\A[0-9A-Fa-f]{64}\z");
            refreshStatus=count=>{
                if(count<0)count=list.CheckedItems.Count;
                bool approved=providerApproved(),exists=approved&&File.Exists(tool);
                ok.Text=FpsSaveCaption(enable.Checked);
                ok.AccessibleName=ok.Text;
                ok.Enabled=!providerBusy;
                status.Text=providerBusy?"Verifying PresentMon. Nothing will run until you enable FPS and save.":
                    FpsSetupGuidance(enable.Checked,approved,exists,foreground.Checked,count);
            };
            enable.CheckedChanged+=(s,e)=>refreshStatus(-1);
            selected.CheckedChanged+=(s,e)=>refreshStatus(-1);
            list.ItemCheck+=(s,e)=>refreshStatus(list.CheckedItems.Count+
                (e.NewValue==CheckState.Checked?1:0)-(e.CurrentValue==CheckState.Checked?1:0));
            refreshStatus(-1);
            // If the setup is valid and unchanged, keep the last capture diagnostic visible until an option is edited.
            if(fpsConfig.Enabled&&providerApproved()&&File.Exists(tool)&&
                frameDetail.Length!=0&&!frameDetail.StartsWith("FPS is not configured",StringComparison.Ordinal))
                status.Text=frameDetail;
            ok.Click+=(s,e)=>{
                var apps=checkedApps();
                bool approved=providerApproved();
                string error=FpsSetupError(enable.Checked,approved,approved&&File.Exists(tool),
                    foreground.Checked,list.CheckedItems.Count);
                if(error.Length!=0){status.Text=error;return;}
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
            OrbitChrome.Apply(fps,owner,BackColor,ink,gold);
            fps.ShowDialog(owner);
        }
    }
}
