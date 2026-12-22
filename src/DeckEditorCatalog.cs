using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Orbit {
    enum DeckInput { None, App, File, Folder, Web, Shortcut, Script, Spooner, Preset, Page }

    sealed class DeckChoice {
        internal readonly string Id,Kind,Title,Group,Detail;
        internal readonly DeckInput Input;
        internal DeckChoice(string id,string kind,string title,string group,DeckInput input,string detail){
            Id=id;Kind=kind;Title=title;Group=group;Input=input;Detail=detail;
        }
        public override string ToString(){return Title;}
    }

    const string MediaGroup="Media",OpenGroup="Open",WindowsGroup="Windows",IntegrationsGroup="Integrations",WidgetsGroup="Live widgets";
    static readonly string[] editorGroups={"All actions",MediaGroup,OpenGroup,WindowsGroup,IntegrationsGroup,WidgetsGroup,NavigationGroup};
    static readonly DeckChoice[] deckChoices=new DeckChoice[]{
        new DeckChoice("play","Play / pause","Play / pause",MediaGroup,DeckInput.None,"Play or pause the active media player."),
        new DeckChoice("previous","Previous track","Previous track",MediaGroup,DeckInput.None,"Go back to the previous track in your media player."),
        new DeckChoice("next","Next track","Next track",MediaGroup,DeckInput.None,"Skip to the next track in your media player."),
        new DeckChoice("mute","Mute","Toggle mute",MediaGroup,DeckInput.None,"Mute or unmute your Windows audio."),
        new DeckChoice("down","Volume down","Volume down",MediaGroup,DeckInput.None,"Lower your Windows audio volume. Nothing else to set up."),
        new DeckChoice("up","Volume up","Volume up",MediaGroup,DeckInput.None,"Raise your Windows audio volume. Nothing else to set up."),
        new DeckChoice("stop",MediaStopAction,"Stop media",MediaGroup,DeckInput.None,"Stop playback in an app that supports the Windows media Stop command."),
        new DeckChoice("app","Open file or app","Launch an app",OpenGroup,DeckInput.App,"Pick a Start menu shortcut or browse to an app you already installed."),
        new DeckChoice("file","Open file or app","Open a file",OpenGroup,DeckInput.File,"Open a document, picture, or other file in its usual Windows app."),
        new DeckChoice("folder","Open folder","Open a folder",OpenGroup,DeckInput.Folder,"Open a local folder in File Explorer."),
        new DeckChoice("web","Website","Open a website",OpenGroup,DeckInput.Web,"Open a page in your default web browser."),
        new DeckChoice("taskmgr","Open file or app","Task Manager",WindowsGroup,DeckInput.Preset,"Open Windows Task Manager. Nothing else to set up."),
        new DeckChoice("explorer","Open file or app","File Explorer",WindowsGroup,DeckInput.Preset,"Open Windows File Explorer. Nothing else to set up."),
        new DeckChoice("keys","Keyboard shortcut","Send a keyboard shortcut",WindowsGroup,DeckInput.Shortcut,"Send a recorded key combination to the app that has focus when you use this tile."),
        new DeckChoice("script","Run script","Run a local script (advanced)",WindowsGroup,DeckInput.Script,"Runs immediately when tapped, with your current Windows permissions. Only select a script you trust."),
        new DeckChoice("spooner",SpoonerAction,"Spooner Systems",IntegrationsGroup,DeckInput.Spooner,"Open the official Spooner Systems companion you installed separately."),
        new DeckChoice("cpu","CPU load","CPU load",WidgetsGroup,DeckInput.None,"Show CPU usage reported by Windows."),
        new DeckChoice("gpu","GPU load","GPU load",WidgetsGroup,DeckInput.None,"Show GPU usage from your configured Windows or supported driver source."),
        new DeckChoice("temp","GPU temperature","GPU temperature",WidgetsGroup,DeckInput.None,"Show GPU temperature when a supported driver supplies it."),
        new DeckChoice("ram","Memory used","Memory used",WidgetsGroup,DeckInput.None,"Show memory in use, reported by Windows."),
        new DeckChoice("fps","Live FPS","Live FPS",WidgetsGroup,DeckInput.None,"Show FPS when the optional PresentMon provider is configured and a supported app is active."),
        new DeckChoice("time","Clock","Clock",WidgetsGroup,DeckInput.None,"Show the local time."),
        new DeckChoice("drive1","First drive free","First drive free",WidgetsGroup,DeckInput.None,"Show free space on the first monitored drive."),
        new DeckChoice("drive2","Second drive free","Second drive free",WidgetsGroup,DeckInput.None,"Show free space on the second monitored drive."),
        new DeckChoice("download","Download speed","Download speed",WidgetsGroup,DeckInput.None,"Show incoming network traffic from Windows."),
        new DeckChoice("upload","Upload speed","Upload speed",WidgetsGroup,DeckInput.None,"Show outgoing network traffic from Windows.")
    }.Concat(DeckPageNavigationChoices()).ToArray();

    static string EditorPresetTarget(DeckChoice choice){
        if(choice.Id=="taskmgr")return Path.Combine(Environment.SystemDirectory,"Taskmgr.exe");
        if(choice.Id=="explorer")return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
        return "";
    }

    static DeckChoice EditorChoiceForTile(Tile tile){
        if(tile.kind=="Open file or app"){
            var preset=deckChoices.FirstOrDefault(c=>c.Input==DeckInput.Preset&&
                string.Equals(EditorPresetTarget(c),tile.target,StringComparison.OrdinalIgnoreCase));
            if(preset!=null)return preset;
            return deckChoices.Single(c=>c.Id==(EditorIsApp(tile.target)||tile.target==""?"app":"file"));
        }
        return deckChoices.FirstOrDefault(c=>c.Kind==tile.kind);
    }

    static bool EditorIsApp(string path){
        string ext=EditorExtension(path);
        return ext==".exe"||ext==".lnk";
    }

    static string EditorExtension(string path){
        try{return (Path.GetExtension(path)??"").ToLowerInvariant();}catch(ArgumentException){return "";}
    }

    static DeckChoice[] FilterDeckChoices(string group,string query){
        string[] words=(query??"").Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
        return deckChoices.Where(c=>(group==editorGroups[0]||c.Group==group)&&
            words.All(word=>(c.Title+" "+c.Kind+" "+c.Group+" "+c.Detail).IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0)).ToArray();
    }

    static string EditorShortcutDisplay(string raw){
        return string.Join(" + ",(raw??"").Split('+').Select(key=>
            key=="ControlKey"?"Ctrl":key=="Menu"?"Alt":key=="ShiftKey"?"Shift":
            key.Length==2&&key[0]=='D'&&char.IsDigit(key[1])?key.Substring(1):key));
    }

    static bool ValidRecordedShortcut(string value){
        var keys=value.Split('+');
        if(keys.Length>4||keys.Length==0)return false;
        var used=new HashSet<byte>();
        for(int i=0;i<keys.Length;i++){
            Keys key;
            if(!Enum.TryParse(keys[i],out key)||(int)key<=0||(int)key>255||!used.Add((byte)key))return false;
            bool modifier=key==Keys.ControlKey||key==Keys.Menu||key==Keys.ShiftKey;
            if(modifier==(i==keys.Length-1))return false;
        }
        return true;
    }

    static bool ValidateEditorInput(DeckChoice c,string raw,out string value,out string error){
        value=(raw??"").Trim().Trim('"');error=null;
        if(c==null){error="Choose an action first.";return false;}
        switch(c.Input){
            case DeckInput.None:value="";break;
            case DeckInput.Page:
                if(!ValidDeckPageTarget(value))error="Choose an existing Deck page.";
                break;
            case DeckInput.Web:
                if(!value.Contains("://")&&value.Contains(".")&&!value.Any(char.IsWhiteSpace)&&
                    !value.Contains("\\")&&!value.StartsWith("/",StringComparison.Ordinal))
                    value="https://"+value;
                if(!BackupWebAddress(value))error="Enter an HTTP or HTTPS website address, such as example.com, without a username or password.";
                break;
            case DeckInput.Preset:
                value=EditorPresetTarget(c);
                if(!File.Exists(value))error="Windows could not find "+c.Title+" on this PC.";
                break;
            case DeckInput.App:
                if(!EditorIsApp(value)||!File.Exists(value))error="Choose an installed app or a Windows shortcut.";
                break;
            case DeckInput.File:
                if(!File.Exists(value))error="Choose a file that exists on this PC.";
                break;
            case DeckInput.Folder:
                if(!Directory.Exists(value))error="Choose a folder that exists on this PC.";
                break;
            case DeckInput.Shortcut:
                if(!ValidRecordedShortcut(value))error="Select Record shortcut and press the keys together.";
                break;
            case DeckInput.Script:
                if(!File.Exists(value)||!new[]{".ps1",".cmd",".bat"}.Contains(EditorExtension(value)))
                    error="Choose a trusted .ps1, .cmd, or .bat file.";
                break;
            case DeckInput.Spooner:
                value=ValidSpoonerPath(value);
                if(value==null)error="Choose an existing SpoonerSystems.exe from the official package.";
                break;
        }
        return error==null;
    }

    static bool ValidDeckEditorImage(string path){
        try{
            if(!BackupIconPath(path)||!IsLocalLinkAvailable(path,false))return false;
            long size=new FileInfo(path).Length;
            return size>0&&size<=DeckArtFileLimit;
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
        return false;
    }

    static List<string> DiscoverDeckAppShortcuts(){
        var found=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue=new Queue<Tuple<string,int>>();
        foreach(var special in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms}){
            var root=Environment.GetFolderPath(special);
            if(string.IsNullOrWhiteSpace(root))continue;
            try{
                var volume=Path.GetPathRoot(root);
                if(volume!=null&&volume.Length==3&&new DriveInfo(volume).DriveType!=DriveType.Network)
                    queue.Enqueue(Tuple.Create(root,0));
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        }
        int examined=0;
        while(queue.Count>0&&examined++<96&&found.Count<160){
            var next=queue.Dequeue();
            try{
                if((File.GetAttributes(next.Item1)&FileAttributes.ReparsePoint)!=0)continue;
                foreach(var lnk in Directory.EnumerateFiles(next.Item1,"*.lnk").Take(40)){
                    if(found.Count>=160)break;found.Add(lnk);
                }
                if(next.Item2<3)
                    foreach(var child in Directory.EnumerateDirectories(next.Item1).Take(32))queue.Enqueue(Tuple.Create(child,next.Item2+1));
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
        }
        return found.OrderBy(p=>Path.GetFileNameWithoutExtension(p),StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}
