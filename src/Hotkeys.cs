using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Orbit {
    const uint OrbitModAlt=1,OrbitModCtrl=2,OrbitModShift=4,OrbitNoRepeat=0x4000;
    const string PageTargetPrefix="page-";
    static readonly string[] viewHotkeyTargets={"dashboard","deck","spooner","view-next","view-previous","view-toggle"};
    static readonly string[] viewHotkeyLabels={"Dashboard","Deck","Spooner Systems","Next view","Previous view","Toggle Dashboard / Deck"};
    static readonly string[] deckHotkeyTargets={"page-next","page-previous"};
    static readonly string[] deckHotkeyLabels={"Next Deck page","Previous Deck page"};
    Dictionary<string,OrbitChord> hotkeyBindings=new Dictionary<string,OrbitChord>();
    readonly Dictionary<int,string> orbitHotkeyIds=new Dictionary<int,string>();
    readonly HashSet<string> orbitHotkeyConflicts=new HashSet<string>();
    IntPtr orbitHotkeyWindow;
    int nextOrbitHotkeyId=2000;
    bool orbitHotkeyRegistrationAttempted;
    bool hotkeyLoadProblem;
    string OrbitHotkeyFile {get{return Path.Combine(Path.GetDirectoryName(config),"hotkeys-v1.txt");}}

    struct OrbitChord : IEquatable<OrbitChord> {
        public readonly uint Mods;
        public readonly Keys Key;
        public OrbitChord(uint mods,Keys key){Mods=mods;Key=key;}
        public bool Equals(OrbitChord other){return Mods==other.Mods&&Key==other.Key;}
        public override bool Equals(object other){return other is OrbitChord&&Equals((OrbitChord)other);}
        public override int GetHashCode(){return (int)Mods*397^(int)Key;}
        public override string ToString(){
            var key=(int)Key>=(int)Keys.D0&&(int)Key<=(int)Keys.D9?((int)Key-(int)Keys.D0).ToString(CultureInfo.InvariantCulture):Key.ToString();
            return "Ctrl + "+(Mods==(OrbitModCtrl|OrbitModAlt)?"Alt":"Shift")+" + "+key;
        }
    }

    static bool ValidOrbitChord(OrbitChord chord){
        bool safeMods=chord.Mods==(OrbitModCtrl|OrbitModShift)||chord.Mods==(OrbitModCtrl|OrbitModAlt);
        int key=(int)chord.Key;
        return safeMods&&((key>=(int)Keys.A&&key<=(int)Keys.Z)||(key>=(int)Keys.D0&&key<=(int)Keys.D9)||(key>=(int)Keys.F1&&key<=(int)Keys.F11));
    }

    string DirectDeckHotkeyTarget(int page){EnsureDeckPageIds();return PageTargetPrefix+pageIds[page].ToString("N");}
    int HotkeyDeckPage(string target){
        Guid id;
        return target.StartsWith(PageTargetPrefix,StringComparison.Ordinal)&&
            Guid.TryParseExact(target.Substring(PageTargetPrefix.Length),"N",out id)?Array.IndexOf(pageIds,id):-1;
    }
    bool KnownHotkeyTarget(string target){
        return viewHotkeyTargets.Contains(target)||deckHotkeyTargets.Contains(target)||HotkeyDeckPage(target)>=0;
    }
    string HotkeyTargetLabel(string target){
        int i=Array.IndexOf(viewHotkeyTargets,target);
        if(i>=0)return viewHotkeyLabels[i];
        i=Array.IndexOf(deckHotkeyTargets,target);
        if(i>=0)return deckHotkeyLabels[i];
        i=HotkeyDeckPage(target);
        return i>=0&&i<profiles.Length?profiles[i]:target;
    }

    Dictionary<string,OrbitChord> ReadOrbitHotkeys(IEnumerable<string> rows){
        var result=new Dictionary<string,OrbitChord>();
        var used=new HashSet<OrbitChord>();
        foreach(string row in rows.Take(DeckPageLimit+viewHotkeyTargets.Length+deckHotkeyTargets.Length)){
            var p=row.Split('|');
            uint mods;int vk;
            if(p.Length!=3||!KnownHotkeyTarget(p[0])||result.ContainsKey(p[0])||
                !uint.TryParse(p[1],NumberStyles.None,CultureInfo.InvariantCulture,out mods)||
                !int.TryParse(p[2],NumberStyles.None,CultureInfo.InvariantCulture,out vk))continue;
            var chord=new OrbitChord(mods,(Keys)vk);
            if(ValidOrbitChord(chord)&&used.Add(chord))result.Add(p[0],chord);
        }
        return result;
    }
    IEnumerable<string> EncodeOrbitHotkeys(Dictionary<string,OrbitChord> shortcuts){
        return shortcuts.OrderBy(p=>p.Key,StringComparer.Ordinal).Where(p=>KnownHotkeyTarget(p.Key))
            .Select(p=>p.Key+"|"+p.Value.Mods.ToString(CultureInfo.InvariantCulture)+"|"+((int)p.Value.Key).ToString(CultureInfo.InvariantCulture));
    }

    void InitializeOrbitHotkeys(){
        try{
            if(File.Exists(OrbitHotkeyFile)){
                if(new FileInfo(OrbitHotkeyFile).Length>4096)throw new InvalidDataException();
                hotkeyBindings=ReadOrbitHotkeys(File.ReadLines(OrbitHotkeyFile));
            }
        }catch(IOException){hotkeyLoadProblem=true;}catch(UnauthorizedAccessException){hotkeyLoadProblem=true;}
        HandleDestroyed+=(s,e)=>SuspendOrbitHotkeys();
        HandleCreated+=(s,e)=>SyncOrbitHotkeys();
        FormClosed+=(s,e)=>SuspendOrbitHotkeys();
    }

    void SuspendOrbitHotkeys(){
        if(orbitHotkeyWindow!=IntPtr.Zero)
            foreach(int id in orbitHotkeyIds.Keys)UnregisterHotKey(orbitHotkeyWindow,id);
        orbitHotkeyIds.Clear();
        orbitHotkeyWindow=IntPtr.Zero;
        orbitHotkeyRegistrationAttempted=false;
    }
    static bool CanSwitchByHotkey(bool modal,bool editingDeck,bool pointerBusy,bool closingApp){
        return !modal&&!editingDeck&&!pointerBusy&&!closingApp;
    }
    void SyncOrbitHotkeys(){
        if(!runtimeStarted||!IsHandleCreated||!CanSwitchByHotkey(orbitModalDepth!=0,editing,false,closing)){
            if(orbitHotkeyRegistrationAttempted)SuspendOrbitHotkeys();
            return;
        }
        if(orbitHotkeyRegistrationAttempted)return;
        orbitHotkeyRegistrationAttempted=true;
        orbitHotkeyConflicts.Clear();
        if(hotkeyBindings.Count==0)return;
        orbitHotkeyWindow=Handle;
        foreach(var entry in hotkeyBindings.Where(p=>KnownHotkeyTarget(p.Key))){
            int id=NewOrbitHotkeyId();
            if(RegisterOrbitChord(orbitHotkeyWindow,id,entry.Value))orbitHotkeyIds[id]=entry.Key;
            else orbitHotkeyConflicts.Add(entry.Key);
        }
    }
    int NewOrbitHotkeyId(){
        // New IDs make queued messages from a previous registration harmless.
        if(nextOrbitHotkeyId>=0xBFFE)nextOrbitHotkeyId=2000;
        return nextOrbitHotkeyId++;
    }
    static bool RegisterOrbitChord(IntPtr hwnd,int id,OrbitChord chord){
        return ValidOrbitChord(chord)&&RegisterHotKey(hwnd,id,chord.Mods|OrbitNoRepeat,(uint)chord.Key);
    }

    bool ValidateOrbitHotkeys(Dictionary<string,OrbitChord> draft,out string error){
        error=null;
        var registered=new List<int>();
        var seen=new HashSet<OrbitChord>();
        var hwnd=Handle;
        try{
            foreach(var entry in draft){
                if(!KnownHotkeyTarget(entry.Key)||!ValidOrbitChord(entry.Value))continue;
                if(!seen.Add(entry.Value)){error="Two actions share "+entry.Value+".";return false;}
                int id=NewOrbitHotkeyId();
                if(!RegisterOrbitChord(hwnd,id,entry.Value)){
                    error=entry.Value+" is used by Windows or another app. Pick another shortcut.";
                    return false;
                }
                registered.Add(id);
            }
            return true;
        }finally{foreach(int id in registered)UnregisterHotKey(hwnd,id);}
    }

    bool SaveOrbitHotkeys(Dictionary<string,OrbitChord> draft,out string error){
        if(!ValidateOrbitHotkeys(draft,out error))return false;
        try{
            if(draft.Keys.Any(key=>HotkeyDeckPage(key)>=0)&&!File.Exists(config))PersistDeckLayout();
            Directory.CreateDirectory(Path.GetDirectoryName(OrbitHotkeyFile));
            string tmp=OrbitHotkeyFile+".tmp";
            File.WriteAllLines(tmp,EncodeOrbitHotkeys(draft));
            if(File.Exists(OrbitHotkeyFile))File.Replace(tmp,OrbitHotkeyFile,null);
            else File.Move(tmp,OrbitHotkeyFile);
            hotkeyBindings=new Dictionary<string,OrbitChord>(draft);
            orbitHotkeyConflicts.Clear();
            hotkeyLoadProblem=false;
            return true;
        }catch(IOException){error="Orbit could not save shortcuts. Existing shortcuts were kept.";}
         catch(UnauthorizedAccessException){error="Orbit could not save shortcuts. Existing shortcuts were kept.";}
        return false;
    }

    bool PruneDeletedPageHotkeys(){
        // Editing suspends all registrations. Also clear any queued IDs before
        // leaving edit mode, so an old message cannot address a different page.
        var removed=hotkeyBindings.Keys.Where(key=>!KnownHotkeyTarget(key)).ToArray();
        if(removed.Length==0)return true;
        SuspendOrbitHotkeys();
        foreach(var target in removed){hotkeyBindings.Remove(target);orbitHotkeyConflicts.Remove(target);}
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(OrbitHotkeyFile));
            string tmp=OrbitHotkeyFile+".tmp";
            File.WriteAllLines(tmp,EncodeOrbitHotkeys(hotkeyBindings));
            if(File.Exists(OrbitHotkeyFile))File.Replace(tmp,OrbitHotkeyFile,null);
            else File.Move(tmp,OrbitHotkeyFile);
            return true;
        }catch(IOException){return false;}
         catch(UnauthorizedAccessException){return false;}
    }

    bool HandleOrbitHotkey(int id){
        string target;
        if(!orbitHotkeyIds.TryGetValue(id,out target))return false;
        // Edit mode and dialogs unregister; also guard against an already
        // queued event while a tile is pressed or a dialog is opening.
        if(CanSwitchByHotkey(orbitModalDepth!=0,editing,tilePointer||pressed>=0,closing))
            DispatchOrbitHotkey(target);
        return true;
    }
    static int StepOrbitDeckPage(int index,int step,int count){
        return count<2?0:(index+step+count)%count;
    }
    void DispatchOrbitHotkey(string target){
        bool spooner=spoonerReturn!=null&&spoonerReturn.IsPresented;
        int view=spooner?2:deck?1:0;
        if(target=="spooner"){
            if(!TryOpenSpoonerHotkey(true))Notify("Open or configure Spooner from its tab first.");
            return;
        }
        if(target=="view-next"||target=="view-previous"){
            int step=target=="view-next"?1:-1;
            int next=(view+step+3)%3;
            if(next==2){
                if(TryOpenSpoonerHotkey(false))return;
                next=(next+step+3)%3;
            }
            target=next==0?"dashboard":"deck";
        }else if(target=="view-toggle")target=view==1?"dashboard":"deck";
        int page=HotkeyDeckPage(target);
        if(target=="page-next"||target=="page-previous")
            page=StepOrbitDeckPage(bank,target=="page-next"?1:-1,profiles.Length);
        if(page<0&&target!="dashboard"&&target!="deck")return;
        if(spoonerReturn!=null)spoonerReturn.ReturnWithoutActivation();
        if(DashboardEditing&&target!="dashboard"){Notify("Finish or cancel Dashboard editing first.");return;}
        deck=target!="dashboard";
        if(page>=0&&page!=bank){bank=page;if(runtimeStarted)PersistDeckSelection();}
        note="";
        RestoreSelectedDisplay();
        RefreshWork();
        Invalidate();
    }

    void ConfigureOrbitHotkeys(Form parent){
        EnsureDeckPageIds();
        using(var font=new Font("Segoe UI",10))
        using(var f=new OrbitHotkeyDialog{Text="ORBIT hotkeys",StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,
            ClientSize=new Size(505,401),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
            BackColor=panel,ForeColor=ink,Font=font,KeyPreview=true}){
            var draft=new Dictionary<string,OrbitChord>(hotkeyBindings);
            var intro=new Label{Left=15,Top=11,Width=475,Height=42,
                Text="Optional global shortcuts. Use Ctrl + Shift or Ctrl + Alt plus a letter, number, or F1–F11. Choose combinations your games don’t use."};
            var group=new ComboBox{Left=15,Top=56,Width=475,DropDownStyle=ComboBoxStyle.DropDownList};
            group.Items.AddRange(new[]{"Views (Dashboard, Deck, Spooner)","Deck pages"});
            var list=new ListBox{Left=15,Top=90,Width=475,Height=148,BackColor=BackColor,ForeColor=ink,IntegralHeight=false};
            var record=new Button{Left=15,Top=246,Width=144,Height=35,Text="Record shortcut",BackColor=gold,ForeColor=AccentInk};
            var clear=new Button{Left=169,Top=246,Width=112,Height=35,Text="Clear",BackColor=line,ForeColor=ink};
            var hint=new Label{Left=15,Top=288,Width=475,Height=64,ForeColor=dim};
            var cancel=new Button{Left=262,Top=357,Width=107,Height=31,Text="Cancel",DialogResult=DialogResult.Cancel,BackColor=line};
            var save=new Button{Left=379,Top=357,Width=111,Height=31,Text="Save hotkeys",BackColor=gold,ForeColor=AccentInk};
            f.Controls.AddRange(new Control[]{intro,group,list,record,clear,hint,cancel,save});
            f.CancelButton=cancel;
            bool listening=false;
            string[] targets=new string[0];
            Action refresh=()=>{
                int index=list.SelectedIndex;
                list.BeginUpdate();list.Items.Clear();
                foreach(var target in targets){
                    OrbitChord chord;
                    list.Items.Add(HotkeyTargetLabel(target)+"   ·   "+(draft.TryGetValue(target,out chord)?chord.ToString():"Unassigned"));
                }
                if(targets.Length>0)list.SelectedIndex=Math.Min(targets.Length-1,Math.Max(0,index));
                list.EndUpdate();
            };
            Action<string> showHint=value=>hint.Text=value;
            group.SelectedIndexChanged+=(s,e)=>{
                listening=false;
                bool pages=group.SelectedIndex==1;
                targets=pages?deckHotkeyTargets.Concat(Enumerable.Range(0,profiles.Length).Select(DirectDeckHotkeyTarget)).ToArray():viewHotkeyTargets;
                refresh();
                showHint(pages?"Pick an action to record or clear its shortcut.":
                    "Cycling skips Spooner if it isn’t running. A direct shortcut can open a copy already configured on a Spooner Deck tile.");
            };
            group.SelectedIndex=0;
            if(hotkeyLoadProblem)showHint("Saved shortcuts could not be read. Review your choices before saving.");
            else if(orbitHotkeyConflicts.Count!=0)showHint("Unavailable: "+string.Join(", ",orbitHotkeyConflicts.Select(HotkeyTargetLabel))+
                ". Choose another shortcut or close the app using it.");
            record.Click+=(s,e)=>{
                if(list.SelectedIndex<0)return;
                listening=true;list.Focus();showHint("Press the shortcut now. Esc cancels recording.");
            };
            clear.Click+=(s,e)=>{
                listening=false;
                if(list.SelectedIndex<0)return;
                draft.Remove(targets[list.SelectedIndex]);refresh();showHint("Shortcut cleared. Save hotkeys to apply.");
            };
            f.CaptureShortcut=keyData=>{
                if(!listening)return false;
                var key=keyData&Keys.KeyCode;
                if(key==Keys.Escape){listening=false;showHint("Recording canceled.");return true;}
                if(list.SelectedIndex<0||key==Keys.ControlKey||key==Keys.ShiftKey||key==Keys.Menu)return true;
                uint mods=((keyData&Keys.Control)!=0?OrbitModCtrl:0u)|
                    ((keyData&Keys.Shift)!=0?OrbitModShift:0u)|((keyData&Keys.Alt)!=0?OrbitModAlt:0u);
                var chord=new OrbitChord(mods,key);
                if(!ValidOrbitChord(chord)){showHint("Use Ctrl + Shift or Ctrl + Alt plus a letter, number, or F1–F11.");return true;}
                string target=targets[list.SelectedIndex];
                if(draft.Any(kv=>kv.Key!=target&&kv.Value.Equals(chord))){showHint("That shortcut is already assigned in Orbit.");return true;}
                draft[target]=chord;listening=false;refresh();showHint("Shortcut recorded. Save hotkeys to apply.");
                return true;
            };
            save.Click+=(s,e)=>{
                listening=false;
                string error;
                if(!SaveOrbitHotkeys(draft,out error)){showHint(error);return;}
                f.DialogResult=DialogResult.OK;f.Close();
            };
            OrbitChrome.Apply(f,parent,BackColor,ink,gold);
            f.ShowDialog(parent);
        }
    }

    sealed class OrbitHotkeyDialog : Form {
        public Func<Keys,bool> CaptureShortcut;
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
            return (CaptureShortcut!=null&&CaptureShortcut(keyData))||base.ProcessCmdKey(ref msg,keyData);
        }
    }

    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll",SetLastError=true)] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
}
