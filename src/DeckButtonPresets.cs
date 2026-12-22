using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

partial class Orbit {
    const int ButtonPresetLimit=64,ButtonPresetNameLimit=40,ButtonPresetFileLimit=8*1024*1024;
    const string ButtonPresetMagic="OrbitCommunity Button Presets 2",LegacyButtonPresetMagic="OrbitCommunity Button Presets 1";
    sealed class DeckButtonPreset {
        internal string Name;
        internal Tile Tile;
        internal bool BuiltIn;
        public override string ToString(){return (BuiltIn?"Built-in: ":"Saved: ")+Name;}
    }
    // Local library, intentionally separate from layout backups. Read only
    // when editing presets, with no background monitoring or artwork copying.
    string ButtonPresetPath(){return Path.Combine(Path.GetDirectoryName(config),"button-presets-v2.txt");}
    static readonly UTF8Encoding PresetUtf8=new UTF8Encoding(false,true);
    static string NormalizeButtonPresetName(string name){
        name=(name??"").Trim();
        return name.Length>0&&name.Length<=ButtonPresetNameLimit&&!name.Any(char.IsControl)?name:null;
    }
    static bool SafePresetText(string value,int max){return value!=null&&value.Length<=max&&!value.Any(char.IsControl);}
    bool ValidPresetTileSchema(Tile t){
        return t!=null&&actions.Contains(t.kind)&&SafePresetText(t.label,26)&&SafePresetText(t.subtitle,26)&&
            SafePresetText(t.target,16384)&&(t.kind!=DeckGoToPageAction||ValidDeckPageTarget(t.target))&&SafePresetText(t.icon,16384)&&
            (t.builtInGlyph==""||t.icon==""&&KnownDeckGlyph(t.builtInGlyph))&&Enum.IsDefined(typeof(TileAlignment),t.alignment)&&
            (t.fontSize==0||t.fontSize>=9&&t.fontSize<=40)&&(!t.textColor.HasValue||(t.textColor.Value>>24)==-1);
    }
    bool PresetTargetAvailable(Tile t){
        if(!ValidPresetTileSchema(t))return false;
        Uri uri;
        switch(t.kind){
            case "Open file or app":return File.Exists(t.target);
            case "Open folder":return Directory.Exists(t.target);
            case "Website":return Uri.TryCreate(t.target,UriKind.Absolute,out uri)&&(uri.Scheme=="https"||uri.Scheme=="http");
            case "Run script":return File.Exists(t.target)&&new[]{".ps1",".cmd",".bat"}.Contains(Path.GetExtension(t.target).ToLowerInvariant());
            case "Keyboard shortcut":
                var keys=t.target.Split('+');Keys key;
                return keys.Length>=1&&keys.Length<=4&&keys.All(k=>Enum.TryParse<Keys>(k,false,out key)&&Enum.IsDefined(typeof(Keys),key)&&(int)key>0&&(int)key<=255)&&
                    keys.Distinct().Count()==keys.Length;
            default:return t.kind!=SpoonerAction||(!string.IsNullOrWhiteSpace(t.target)&&ValidSpoonerPath(t.target)!=null);
        }
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern int SHGetKnownFolderPath(ref Guid folder,uint flags,IntPtr token,out IntPtr path);
    static string DeckDownloadsFolder(){
        Guid id=new Guid("374DE290-123F-4565-9164-39C4925E467B");IntPtr result=IntPtr.Zero;
        try{return SHGetKnownFolderPath(ref id,0,IntPtr.Zero,out result)==0?Marshal.PtrToStringUni(result):null;}
        catch{return null;}finally{if(result!=IntPtr.Zero)Marshal.FreeCoTaskMem(result);}
    }
    IEnumerable<DeckButtonPreset> BuiltInDeckButtonPresets(){
        foreach(string action in new[]{"Play / pause","Previous track","Next track","Mute","Volume down","Volume up",MediaStopAction,"Clock","CPU load","GPU load","GPU temperature","Memory used","Live FPS","First drive free","Second drive free","Download speed","Upload speed",DeckNextPageAction,DeckPreviousPageAction})
            yield return new DeckButtonPreset{Name=action,Tile=new Tile(action,action),BuiltIn=true};
        foreach(var tile in new[]{
            new Tile("Open file or app","Task Manager",Path.Combine(Environment.SystemDirectory,"Taskmgr.exe")),
            new Tile("Open file or app","File Explorer",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")),
            new Tile("Open folder","Downloads",DeckDownloadsFolder()??"")}){
            if(PresetTargetAvailable(tile))yield return new DeckButtonPreset{Name=tile.label,Tile=tile,BuiltIn=true};
        }
    }
    List<DeckButtonPreset> ReadButtonPresets(){
        string path=ButtonPresetPath();
        if(!File.Exists(path))path=Path.Combine(Path.GetDirectoryName(config),"button-presets-v1.txt");
        var result=new List<DeckButtonPreset>();
        if(!File.Exists(path))return result;
        if(new FileInfo(path).Length>ButtonPresetFileLimit)throw new InvalidDataException();
        var lines=File.ReadAllLines(path,PresetUtf8);
        if(lines.Length==0||(lines[0]!=ButtonPresetMagic&&lines[0]!=LegacyButtonPresetMagic)||lines.Length>ButtonPresetLimit+1)throw new InvalidDataException();
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string line in lines.Skip(1)){
            int split=line.IndexOf('|');
            if(split<1)throw new InvalidDataException();
            string raw=PresetUtf8.GetString(Convert.FromBase64String(line.Substring(0,split)));
            string name=NormalizeButtonPresetName(raw);
            string encoded=line.Substring(split+1);
            Tile tile=Tile.Decode(encoded);
            if(name!=raw||name==null||!names.Add(name)||!ValidPresetTileSchema(tile)||tile.Encode()!=encoded)
                throw new InvalidDataException();
            result.Add(new DeckButtonPreset{Name=name,Tile=tile});
        }
        return result;
    }
    bool WriteButtonPresets(IEnumerable<DeckButtonPreset> presets){
        string path=ButtonPresetPath(),tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            var list=presets.ToArray();
            if(list.Length>ButtonPresetLimit||list.Any(p=>p.BuiltIn||NormalizeButtonPresetName(p.Name)!=p.Name||p.Name==null||!ValidPresetTileSchema(p.Tile))||
                list.Select(p=>p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=list.Length)return false;
            string content=ButtonPresetMagic+"\r\n"+string.Concat(list.Select(p=>Convert.ToBase64String(PresetUtf8.GetBytes(p.Name))+"|"+p.Tile.Encode()+"\r\n"));
            if(PresetUtf8.GetByteCount(content)>ButtonPresetFileLimit)return false;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(tmp,content,PresetUtf8);
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            return true;
        }catch{return false;}finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
    }
    bool ApplyButtonPreset(int index,DeckButtonPreset preset,bool confirmed,Action<string> error=null){
        if(index<0||index>=tiles.Length||preset==null||!PresetTargetAvailable(preset.Tile)||(!string.IsNullOrEmpty(preset.Tile.icon)&&!File.Exists(preset.Tile.icon)))return false;
        if(tiles[index].kind!=""&&!confirmed)return false;
        return CommitDeckTileReplacement(index,preset.Tile,"Preset applied",error);
    }
    // The list is local and refreshed only after a successful file write.
    Form CreateButtonPresetDialog(int index,List<DeckButtonPreset> saved){
        var area=Screen.FromControl(this).WorkingArea;
        int width=Math.Min(620,Math.Max(300,area.Width-30)),height=Math.Min(500,Math.Max(300,area.Height-80));
        var font=new Font("Segoe UI",11);
        var f=new Form{Text="Button presets",ClientSize=new Size(width,height),StartPosition=FormStartPosition.CenterParent,
            BackColor=panel,ForeColor=ink,Font=font,AutoScaleMode=AutoScaleMode.None,AutoScroll=true,
            ShowInTaskbar=false,MaximizeBox=false,MinimizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog};
        int content=width-28;
        var heading=new Label{Text="Choose a ready-made button or one of your saved presets.",Left=14,Top=12,Width=content,Height=42,ForeColor=gold};
        var list=new ListBox{Left=14,Top=56,Width=content,Height=Math.Max(86,height-302),IntegralHeight=false,AccessibleName="Built-in and saved button presets"};
        int y=list.Bottom+10;
        var name=new TextBox{Left=14,Top=y+30,Width=content,MaxLength=ButtonPresetNameLimit,AccessibleName="Saved preset name"};
        var label=new Label{Text="Name for saved preset",Left=14,Top=y,Width=content,Height=28};
        int col=(content-8)/2;
        Func<string,int,int,Button> make=(text,x,top)=>{
            var b=new Button{Text=text,AccessibleName=text,Left=14+x*(col+8),Top=top,Width=col,Height=42,FlatStyle=FlatStyle.Flat,BackColor=line,ForeColor=ink};
            f.Controls.Add(b);return b;
        };
        int buttons=name.Bottom+12;
        var apply=make("Apply preset",0,buttons);apply.BackColor=gold;apply.ForeColor=AccentInk;
        var save=make("Save current button",1,buttons);
        var rename=make("Rename saved preset",0,buttons+50);
        var delete=make("Delete saved preset",1,buttons+50);
        var cancel=make("Cancel",1,buttons+100);
        cancel.DialogResult=DialogResult.Cancel;f.CancelButton=cancel;
        var hint=new Label{Left=14,Top=buttons+102,Width=col,Height=82,Text="Presets stay on this PC. Edit the applied button to customize it.",ForeColor=dim};
        f.Controls.AddRange(new Control[]{heading,list,label,name,hint});
        Func<DeckButtonPreset> selected=()=>list.SelectedItem as DeckButtonPreset;
        Action refresh=()=>{
            list.Items.Clear();
            foreach(var p in BuiltInDeckButtonPresets().Concat(saved.OrderBy(p=>p.Name,StringComparer.OrdinalIgnoreCase)))list.Items.Add(p);
            if(list.Items.Count>0)list.SelectedIndex=0;
        };
        list.SelectedIndexChanged+=(s,e)=>{
            var p=selected();apply.Enabled=p!=null;
            rename.Enabled=delete.Enabled=p!=null&&!p.BuiltIn;
            if(p!=null&&!p.BuiltIn)name.Text=p.Name;
            else name.Text=tiles[index].kind==""?"":tiles[index].label;
        };
        save.Enabled=tiles[index].kind!="";
        Func<string,DeckButtonPreset,bool> validName=(n,except)=>n!=null&&!saved.Any(p=>p!=except&&string.Equals(p.Name,n,StringComparison.OrdinalIgnoreCase));
        Action<List<DeckButtonPreset>,string> update=(revised,status)=>{
            if(!WriteButtonPresets(revised)){hint.Text="Could not save presets. The original library is unchanged.";return;}
            saved.Clear();saved.AddRange(revised);refresh();hint.Text=status;
        };
        save.Click+=(s,e)=>{
            string n=NormalizeButtonPresetName(name.Text);
            if(!validName(n,null)){hint.Text="Enter a unique preset name.";return;}
            if(saved.Count>=ButtonPresetLimit){hint.Text="Preset limit reached (64).";return;}
            if(!PresetTargetAvailable(tiles[index])||(!string.IsNullOrEmpty(tiles[index].icon)&&!File.Exists(tiles[index].icon))){hint.Text="Edit the button and choose a valid action and source first.";return;}
            var revised=saved.ToList();revised.Add(new DeckButtonPreset{Name=n,Tile=CloneDeckTile(tiles[index])});
            update(revised,"Current button saved as a preset.");
        };
        rename.Click+=(s,e)=>{
            var p=selected();if(p==null||p.BuiltIn)return;
            string n=NormalizeButtonPresetName(name.Text);
            if(!validName(n,p)){hint.Text="Enter a unique preset name.";return;}
            if(n==p.Name)return;
            if(OrbitDialog.Show(f,"Rename this saved preset? Existing Deck buttons will not change.","Rename saved preset",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            update(saved.Select(x=>x==p?new DeckButtonPreset{Name=n,Tile=CloneDeckTile(p.Tile)}:x).ToList(),"Preset renamed.");
        };
        delete.Click+=(s,e)=>{
            var p=selected();if(p==null||p.BuiltIn)return;
            if(OrbitDialog.Show(f,"Delete this saved preset? Existing Deck buttons will not change.","Delete saved preset",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            update(saved.Where(x=>x!=p).ToList(),"Preset deleted. Existing buttons unchanged.");
        };
        apply.Click+=(s,e)=>{
            var p=selected();if(p==null)return;
            if(!PresetTargetAvailable(p.Tile)){hint.Text="This preset's source is unavailable. Choose another preset or use Add/Edit button.";return;}
            if(!string.IsNullOrEmpty(p.Tile.icon)&&!File.Exists(p.Tile.icon)){
                hint.Text="This preset's image is unavailable. Choose another preset or edit your button.";return;
            }
            if(!ConfirmDeckTileOverwrite(index))return;
            if(ApplyButtonPreset(index,p,true,message=>hint.Text=message)){f.DialogResult=DialogResult.OK;}
        };
        refresh();f.ActiveControl=list;f.Disposed+=(s,e)=>font.Dispose();OrbitChrome.Apply(f,this,BackColor,ink,gold);return f;
    }
    void OpenDeckButtonPresets(int index){
        try{
            using(var f=CreateButtonPresetDialog(index,ReadButtonPresets()))f.ShowDialog(this);
        }catch{
            OrbitDialog.Show(this,"The saved preset library could not be read and was left unchanged. Check folder access or restore the library from your own backup.",
                "Button presets",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
    }
}
