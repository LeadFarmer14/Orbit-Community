using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

partial class Orbit {
    const string SpoonerAction = "Spooner Systems";
    const string SpoonerExe = "SpoonerSystems.exe";
    const string SpoonerSite = "https://systems.citizenspooner.com/";

    // This is a local file lookup, not an installer or a telemetry provider.
    static IEnumerable<string> FindSpooner() {
        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return FindSpooner(new[] {
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            user.Length == 0 ? "" : Path.Combine(user, "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        }.Concat(new[] {
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        }));
    }

    static IEnumerable<string> FindSpooner(IEnumerable<string> roots) {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase)) {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
            foreach (var dir in new[] {root}.Concat(SpoonerFolders(root).SelectMany(
                sub => new[] {sub}.Concat(SpoonerFolders(sub))))) {
                foreach (var candidate in new[] {
                    Path.Combine(dir, "bin", SpoonerExe), Path.Combine(dir, SpoonerExe)
                }) {
                    string path = ValidSpoonerPath(candidate);
                    if (path != null && found.Add(path)) yield return path;
                }
            }
        }
    }

    static string[] SpoonerFolders(string root) {
        try { return Directory.EnumerateDirectories(root, "Spooner*", SearchOption.TopDirectoryOnly).Take(32).ToArray(); }
        catch (UnauthorizedAccessException) { return new string[0]; }
        catch (IOException) { return new string[0]; }
        catch (System.Security.SecurityException) { return new string[0]; }
    }

    static string ValidSpoonerPath(string file) {
        if (string.IsNullOrWhiteSpace(file)) return null;
        try {
            // Do not accept relative paths (including C:foo), UNC paths or executables on mapped shares.
            if (file.Length < 3 || !char.IsLetter(file[0]) || file[1] != ':' ||
                (file[2] != Path.DirectorySeparatorChar && file[2] != Path.AltDirectorySeparatorChar)) return null;
            string path = Path.GetFullPath(file);
            if (!string.Equals(Path.GetFileName(path), SpoonerExe, StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(path) || new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network) return null;
            return path;
        } catch (ArgumentException) { return null; }
          catch (NotSupportedException) { return null; }
          catch (IOException) { return null; }
          catch (UnauthorizedAccessException) { return null; }
          catch (System.Security.SecurityException) { return null; }
    }

    static readonly Regex spoonerVersionPart = new Regex(
        @"(?:^|[^0-9.])v?([0-9]+\.[0-9]+(?:\.[0-9]+){0,2})(?![0-9.])",
        RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);

    static Version SpoonerManifestVersion(string file) {
        var parent=new DirectoryInfo(Path.GetDirectoryName(file));
        // Inspect only the executable directory and a conventional bin parent.
        for(int depth=0;parent!=null&&depth<2;depth++,parent=parent.Parent) {
            foreach(var name in new[]{"VERSION","VERSION.txt"})try {
                var marker=Path.Combine(parent.FullName,name);
                if(!File.Exists(marker))continue;
                using(var reader=new StreamReader(marker)) {
                    var chars=new char[128];
                    int n=reader.ReadBlock(chars,0,chars.Length);
                    var match=spoonerVersionPart.Match(new string(chars,0,n));
                    Version v;
                    if(match.Success&&Version.TryParse(match.Groups[1].Value,out v))
                        return new Version(v.Major,v.Minor,Math.Max(0,v.Build),Math.Max(0,v.Revision));
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
            if(!string.Equals(parent.Name,"bin",StringComparison.OrdinalIgnoreCase))break;
        }
        return null;
    }

    static Version SpoonerFolderVersion(string file) {
        // The distributed folder names identify the public version even when
        // the executable carries a generic Electron or .NET file version.
        var parent = new DirectoryInfo(Path.GetDirectoryName(file));
        for (int depth=0; parent!=null && depth<4; depth++,parent=parent.Parent) {
            if (!parent.Name.StartsWith("Spooner",StringComparison.OrdinalIgnoreCase)) continue;
            Version v;
            var match=spoonerVersionPart.Match(parent.Name);
            if (match.Success && Version.TryParse(match.Groups[1].Value,out v))
                return new Version(v.Major,v.Minor,Math.Max(0,v.Build),Math.Max(0,v.Revision));
        }
        return null;
    }

    static Version SpoonerFileVersion(string file) {
        try {
            var info=FileVersionInfo.GetVersionInfo(file);
            if(info.ProductMajorPart>0||info.ProductMinorPart>0||info.ProductBuildPart>0)
                return new Version(info.ProductMajorPart,info.ProductMinorPart,info.ProductBuildPart,info.ProductPrivatePart);
        } catch (IOException) { }
          catch (UnauthorizedAccessException) { }
          catch (Win32Exception) { }
        return null;
    }

    static string PreferredSpoonerCopy(IEnumerable<string> paths) {
        var copies=paths.Select(ValidSpoonerPath).Where(p=>p!=null)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path=>{var folder=SpoonerManifestVersion(path)??SpoonerFolderVersion(path);return new{Path=path,Folder=folder!=null,Version=folder??SpoonerFileVersion(path)};})
            .OrderByDescending(copy=>copy.Folder).ThenByDescending(copy=>copy.Version).Take(2).ToArray();
        if(copies.Length==1)return copies[0].Path;
        if(copies.Length==2&&copies[0].Version!=null&&(copies[0].Folder!=copies[1].Folder||!copies[0].Version.Equals(copies[1].Version)))
            return copies[0].Path;
        return null;
    }

    static void OpenSpoonerDownload() {
        using (Process.Start(new ProcessStartInfo(SpoonerSite) { UseShellExecute = true })) { }
    }

    static string SpoonerProcessPath(Process process) {
        try {
            using(var module=process.MainModule) return module==null?null:ValidSpoonerPath(module.FileName);
        } catch(Win32Exception) { }
          catch(InvalidOperationException) { }
          catch(NotSupportedException) { }
        return null;
    }

    bool TryUseRunningSpooner(string requestedPath,bool passive=false) {
        // Tab/hotkey switches may reuse the already verified exact process.
        // Explicitly configured alternate paths still require path matching.
        if(requestedPath==null&&spoonerReturn!=null&&spoonerReturn.TryTrackedHandoff(passive))return true;
        var processes=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(SpoonerExe));
        Process chosen=null;
        IntPtr target=IntPtr.Zero;
        try {
            var foreground=SpoonerReturnWindow.ForegroundWindow();
            int matches=0;
            var verified=new List<Process>();
            foreach(var process in processes) {
                string path=SpoonerProcessPath(process);
                if(path==null||(requestedPath!=null&&!string.Equals(path,requestedPath,StringComparison.OrdinalIgnoreCase)))continue;
                verified.Add(process);
                IntPtr window;
                try{window=SpoonerReturnWindow.FindCompanionWindow(process.Id,true);}catch(InvalidOperationException){continue;}
                if(window==IntPtr.Zero)continue;
                if(window==foreground){chosen=process;target=window;matches=1;break;}
                if(++matches==1){chosen=process;target=window;}
            }
            // A single verified manually started process may still be
            // restoring or creating its main HWND. Watch it instead of
            // starting a second copy or asking the user to choose an exe.
            if(chosen==null&&verified.Count==1){chosen=verified[0];matches=1;target=IntPtr.Zero;}
            if(chosen==null||(requestedPath==null&&matches!=1))return false;
            var active=chosen;
            chosen=null;
            // Ownership transfers for the verified running process only.
            processes=processes.Where(p=>p!=active).ToArray();
            ShowSpoonerReturn(active,false,target,passive);
            return true;
        } finally {
            foreach(var process in processes)process.Dispose();
        }
    }

    bool TryLaunchSpooner(string path,out string failure,bool passive=false) {
        failure=null;
        path=ValidSpoonerPath(path);
        if(path==null){
            failure="The selected Spooner Systems executable is missing or is not a local SpoonerSystems.exe.";
            return false;
        }
        try {
            if(TryUseRunningSpooner(path,passive))return true;
            string dir=Path.GetDirectoryName(path);
            if(string.Equals(Path.GetFileName(dir),"bin",StringComparison.OrdinalIgnoreCase))dir=Path.GetDirectoryName(dir);
            var started=Process.Start(new ProcessStartInfo(path){WorkingDirectory=dir,UseShellExecute=false,
                WindowStyle=passive?ProcessWindowStyle.Minimized:ProcessWindowStyle.Normal});
            if(started==null){failure="Spooner Systems did not open.";return false;}
            ShowSpoonerReturn(started,!passive,default(IntPtr),passive);
            return true;
        } catch(Win32Exception) {failure="Windows could not open this Spooner Systems copy.";}
          catch(InvalidOperationException) {failure="Spooner Systems did not open.";}
          catch(IOException) {failure="Spooner Systems could not read its local package.";}
          catch(UnauthorizedAccessException) {failure="Windows blocked access to this Spooner Systems copy.";}
        return false;
    }

    string BrowseSpoonerCopy(string hint) {
        using(var file=new OpenFileDialog {
            Title=hint,Filter="Spooner Systems executable|SpoonerSystems.exe",
            Multiselect=false,CheckFileExists=true,CheckPathExists=true,DereferenceLinks=false,
            RestoreDirectory=true
        }) return file.ShowDialog(this)==DialogResult.OK?file.FileName:null;
    }

    void RecoverSpoonerLaunch(string failure) {
        if(OrbitDialog.Show(this,failure+"\n\nBrowse for a different copy from the official package? This will not modify any Deck tile.",
            SpoonerAction,MessageBoxButtons.YesNo,MessageBoxIcon.Information)!=DialogResult.Yes)return;
        var path=BrowseSpoonerCopy("Select the official SpoonerSystems.exe");
        string retry;
        if(path!=null&&!TryLaunchSpooner(path,out retry))OrbitDialog.Show(this,retry,SpoonerAction,MessageBoxButtons.OK,MessageBoxIcon.Information);
    }

    bool TryOpenSpoonerHotkey(bool allowLaunch){
        // The global shortcut does not scan the filesystem or approve a newly
        // detected copy. Only the path a user already chose for a tile may launch.
        if(!RenderingVisible)return false;
        try{
            if(TryUseRunningSpooner(null,true))return true;
            if(!allowLaunch)return false;
            var configured=tiles.Where(t=>t.kind==SpoonerAction)
                .Select(t=>ValidSpoonerPath(t.target)).Where(p=>p!=null)
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToArray();
            string failure;
            return configured.Length==1&&TryLaunchSpooner(configured[0],out failure,true);
        }catch(Win32Exception){return false;}catch(InvalidOperationException){return false;}
    }

    sealed class SpoonerNavigationActions {
        internal Func<bool> UseRunning;
        internal Func<IEnumerable<string>> FindCopies;
        internal Func<string,string> Browse;
        internal Action<string> Launch;
        internal Action Download;
    }
    // Smoke tests replace only side effects; the actual native prompt and header
    // pointer/navigation path are exercised without launching another program.
    SpoonerNavigationActions spoonerNavigationOverride;

    void OpenSpoonerSelection(string path){
        string failure;
        if(!TryLaunchSpooner(path,out failure))RecoverSpoonerLaunch(failure);
    }

    void OpenSpoonerCompanion() {
        var actions=spoonerNavigationOverride??new SpoonerNavigationActions{
            UseRunning=()=>TryUseRunningSpooner(null),FindCopies=FindSpooner,
            Browse=BrowseSpoonerCopy,Launch=OpenSpoonerSelection,Download=OpenSpoonerDownload
        };
        try {
            if(actions.UseRunning())return;
            RunOrbitDialog(()=>OpenSpoonerSetup(actions));
        } catch(Win32Exception) {
            RunOrbitDialog(()=>RecoverSpoonerLaunch("Spooner Systems could not be opened."));
        }
    }

    void OpenSpoonerSetup(SpoonerNavigationActions actions) {
            var candidates=actions.FindCopies().Concat(tiles.Where(t=>t.kind==SpoonerAction).Select(t=>t.target))
                .Select(ValidSpoonerPath).Where(p=>p!=null).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var preferred=PreferredSpoonerCopy(candidates);
            if(preferred!=null) {
                var version=SpoonerManifestVersion(preferred)??SpoonerFolderVersion(preferred);
                string edition=version==null?"":" (version "+version.ToString(3)+")";
                var decision=OrbitDialog.Show(this,"Open this detected Spooner Systems copy"+edition+"? Only open it if you recognize it as the official package.\n\n"+preferred+
                    "\n\nChoose No to browse for a different copy.",SpoonerAction,MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
                if(decision==DialogResult.Yes){actions.Launch(preferred);return;}
                // Only an explicit No may browse. Cancel, close, Escape/Enter
                // on the safe default and any unexpected result take no action.
                if(decision!=DialogResult.No)return;
            }
            var path=actions.Browse("Select the official SpoonerSystems.exe");
            if(path!=null)actions.Launch(path);
            else if(candidates.Length==0&&OrbitDialog.Show(this,
                "No Spooner Systems copy was selected. Open CitizenSpooner's official download page?",
                SpoonerAction,MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)actions.Download();
    }

    void LaunchSpooner(Tile tile) {
        string failure;
        if(!TryLaunchSpooner(tile.target,out failure)){RecoverSpoonerLaunch(failure);return;}
        Notify(tile.label);
    }
}
