using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

partial class Orbit {
    const int DeckPresetLimit=24,DeckPresetNameLimit=32,DeckPresetMaxBytes=4*1024*1024;
    const string DeckPresetMagic="OrbitCommunity Deck Presets 2",LegacyDeckPresetMagic="OrbitCommunity Deck Presets 1";
    string DeckPresetFile {get{return Path.Combine(Path.GetDirectoryName(config),"deck-presets-v2.txt");}}

    sealed class DeckPreset {
        internal readonly string Name;
        internal readonly Tile[] Tiles;
        internal DeckPreset(string name,Tile[] tiles){Name=name;Tiles=tiles;}
        internal int ButtonCount {get{return Tiles.Count(t=>t.kind!="");}}
    }

    static string NormalizePresetName(string value){
        value=(value??"").Trim();
        return value.Length>0&&value.Length<=DeckPresetNameLimit&&!value.Any(char.IsControl)?value:null;
    }
    Tile[] CopyPresetTiles(IEnumerable<Tile> source){
        var copied=source.Select(t=>{
            string encoded=t.Encode();
            if(encoded.Length>32768||(!string.IsNullOrEmpty(t.kind)&&!actions.Contains(t.kind))||
                t.target.Any(char.IsControl)||t.icon.Any(char.IsControl)||
                (t.kind==DeckGoToPageAction&&!ValidDeckPageTarget(t.target)))throw new InvalidDataException("Unsupported preset button data.");
            return Tile.Decode(encoded);
        }).ToArray();
        if(copied.Length!=DeckPageSize)throw new InvalidDataException("Invalid preset page size.");
        return copied;
    }
    List<DeckPreset> ReadDeckPresets(){
        var result=new List<DeckPreset>();
        string file=File.Exists(DeckPresetFile)?DeckPresetFile:Path.Combine(Path.GetDirectoryName(config),"deck-presets-v1.txt");
        if(!File.Exists(file))return result;
        if(new FileInfo(file).Length>DeckPresetMaxBytes)throw new InvalidDataException("Preset file exceeds its size limit.");
        var rows=File.ReadAllLines(file);
        int count;
        if(rows.Length<2||(rows[0]!=DeckPresetMagic&&rows[0]!=LegacyDeckPresetMagic)||!int.TryParse(rows[1],out count)||count<0||count>DeckPresetLimit||
            rows.Length!=2+count*(DeckPageSize+1))throw new InvalidDataException("Invalid preset file.");
        for(int i=0;i<count;i++){
            int offset=2+i*(DeckPageSize+1);
            string name=Encoding.UTF8.GetString(Convert.FromBase64String(rows[offset]));
            if(NormalizePresetName(name)!=name||result.Any(p=>string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Invalid preset name.");
            var values=rows.Skip(offset+1).Take(DeckPageSize).Select(row=>{
                if(row.Length>32768)throw new InvalidDataException("Preset button exceeds its size limit.");
                return Tile.Decode(row);
            });
            result.Add(new DeckPreset(name,CopyPresetTiles(values)));
        }
        return result;
    }
    bool WriteDeckPresets(List<DeckPreset> proposed,out string error){
        error=null;
        try{
            if(proposed.Count>DeckPresetLimit||proposed.Any(p=>NormalizePresetName(p.Name)!=p.Name||p.Name==null)||
                proposed.Select(p=>p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=proposed.Count)
                throw new InvalidDataException("Invalid preset name or limit.");
            var rows=new List<string>{DeckPresetMagic,proposed.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)};
            foreach(var p in proposed){
                rows.Add(Convert.ToBase64String(Encoding.UTF8.GetBytes(p.Name)));
                rows.AddRange(CopyPresetTiles(p.Tiles).Select(t=>t.Encode()));
            }
            string contents=string.Join(Environment.NewLine,rows)+Environment.NewLine;
            if(Encoding.UTF8.GetByteCount(contents)>DeckPresetMaxBytes)throw new InvalidDataException("Preset storage is full.");
            Directory.CreateDirectory(Path.GetDirectoryName(DeckPresetFile));
            string tmp=DeckPresetFile+".tmp";
            File.WriteAllText(tmp,contents,new UTF8Encoding(false));
            if(File.Exists(DeckPresetFile))File.Replace(tmp,DeckPresetFile,null);
            else File.Move(tmp,DeckPresetFile);
            return true;
        }catch(InvalidDataException){error="Invalid or oversized preset data. Existing presets were kept.";}
         catch(IOException){error="Could not save presets. Existing presets were kept.";}
         catch(UnauthorizedAccessException){error="Could not save presets. Existing presets were kept.";}
         catch(ArgumentException){error="Invalid preset data. Existing presets were kept.";}
        return false;
    }
    bool SaveSelectedDeckPreset(List<DeckPreset> presets,string name,bool overwrite,out string error){
        error=null;
        if(!CanManageDeckPages()||NormalizePresetName(name)!=name||name==null){error="Choose a valid preset name.";return false;}
        int slot=presets.FindIndex(p=>string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase));
        if(slot>=0&&!overwrite){error="A preset already uses that name.";return false;}
        if(slot<0&&presets.Count>=DeckPresetLimit){error="Preset limit reached.";return false;}
        try{
            var proposed=new List<DeckPreset>(presets);
            var item=new DeckPreset(name,CopyPresetTiles(tiles.Skip(bank*DeckPageSize).Take(DeckPageSize)));
            if(slot<0)proposed.Add(item);else proposed[slot]=item;
            if(!WriteDeckPresets(proposed,out error))return false;
            presets.Clear();presets.AddRange(proposed);return true;
        }catch(InvalidDataException){error="This page contains unsupported preset data.";return false;}
    }
    bool RenameDeckPreset(List<DeckPreset> presets,int index,string name,out string error){
        error=null;
        if(index<0||index>=presets.Count||name==null||NormalizePresetName(name)!=name||
            presets.Where((p,i)=>i!=index).Any(p=>string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase))){
            error="Choose a unique preset name.";return false;
        }
        var proposed=new List<DeckPreset>(presets);proposed[index]=new DeckPreset(name,presets[index].Tiles);
        if(!WriteDeckPresets(proposed,out error))return false;
        presets.Clear();presets.AddRange(proposed);return true;
    }
    bool DeleteDeckPreset(List<DeckPreset> presets,int index,out string error){
        error=null;
        if(index<0||index>=presets.Count)return false;
        var proposed=new List<DeckPreset>(presets);proposed.RemoveAt(index);
        if(!WriteDeckPresets(proposed,out error))return false;
        presets.Clear();presets.AddRange(proposed);return true;
    }
    string PresetPageName(string name){
        string stem=name.Substring(0,Math.Min(name.Length,DeckNameLimit)).TrimEnd();
        if(!profiles.Contains(stem,StringComparer.OrdinalIgnoreCase))return stem;
        for(int i=2;i<=DeckPageLimit*2;i++){
            string suffix=" "+i;
            string candidate=stem.Substring(0,Math.Min(stem.Length,DeckNameLimit-suffix.Length)).TrimEnd()+suffix;
            if(!profiles.Contains(candidate,StringComparer.OrdinalIgnoreCase))return candidate;
        }
        return NextPageName();
    }
    bool LoadDeckPreset(DeckPreset preset,bool replace){
        if(!CanManageDeckPages()||(!replace&&profiles.Length>=DeckPageLimit))return false;
        Tile[] copied;
        try{copied=CopyPresetTiles(preset.Tiles);}
        catch(InvalidDataException){Notify("Invalid preset button data");return false;}
        EnsureDeckPageIds();
        if(replace){
            var revised=(Tile[])tiles.Clone();
            Array.Copy(copied,0,revised,bank*DeckPageSize,DeckPageSize);
            return CommitDeckPageLayout(profiles,pageIds,revised,bank,"Page replaced from preset");
        }
        return CommitDeckPageLayout(profiles.Concat(new[]{PresetPageName(preset.Name)}).ToArray(),
            pageIds.Concat(new[]{Guid.NewGuid()}).ToArray(),tiles.Concat(copied).ToArray(),profiles.Length,"Preset loaded as new page");
    }
    string AskPresetName(Form parent,string title,string initial){
        using(var font=new Font("Segoe UI",11))
        using(var f=new Form{Name="DeckPresetNameDialog",Text=title,StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(420,141),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
            Font=font,BackColor=panel,ForeColor=ink,ShowInTaskbar=false}){
            var label=new Label{Text="Preset name (up to 32 characters)",Left=16,Top=12,Width=388,Height=24};
            var input=new TextBox{Name="PresetName",Left=16,Top=42,Width=388,MaxLength=DeckPresetNameLimit,Text=initial};
            var cancel=new Button{Text="Cancel",Left=126,Top=86,Width=132,Height=39,DialogResult=DialogResult.Cancel,BackColor=line,ForeColor=ink};
            var save=new Button{Name="SavePresetName",Text="Save",Left=272,Top=86,Width=132,Height=39,DialogResult=DialogResult.OK,BackColor=gold,ForeColor=AccentInk};
            f.Controls.AddRange(new Control[]{label,input,cancel,save});f.AcceptButton=save;f.CancelButton=cancel;
            input.TextChanged+=(sender,args)=>save.Enabled=NormalizePresetName(input.Text)!=null;
            save.Enabled=NormalizePresetName(input.Text)!=null;f.ActiveControl=input;input.SelectAll();
            OrbitChrome.Apply(f,parent as Form??this,BackColor,ink,gold);
            return f.ShowDialog(parent)==DialogResult.OK?NormalizePresetName(input.Text):null;
        }
    }
    bool ConfirmPresetAction(Form parent,string title,string message,string action){
        using(var font=new Font("Segoe UI",11))
        using(var f=new Form{Name="DeckPresetConfirmDialog",Text=title,StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(438,175),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
            Font=font,BackColor=panel,ForeColor=ink,ShowInTaskbar=false}){
            var label=new Label{Text=message,Left=16,Top=14,Width=406,Height=105};
            var cancel=new Button{Name="CancelPresetAction",Text="Cancel",Left=140,Top=120,Width=135,Height=40,DialogResult=DialogResult.Cancel,BackColor=gold,ForeColor=AccentInk};
            var yes=new Button{Name="ConfirmPresetAction",Text=action,Left=287,Top=120,Width=135,Height=40,DialogResult=DialogResult.Yes,BackColor=line,ForeColor=ink};
            f.Controls.AddRange(new Control[]{label,cancel,yes});f.AcceptButton=cancel;f.CancelButton=cancel;f.ActiveControl=cancel;
            OrbitChrome.Apply(f,parent as Form??this,BackColor,ink,gold);
            return f.ShowDialog(parent)==DialogResult.Yes;
        }
    }
    void ManageDeckPresets(Form parent){
        if(!CanManageDeckPages())return;
        List<DeckPreset> presets;
        try{presets=ReadDeckPresets();}
        catch(InvalidDataException){OrbitDialog.Show(parent,"Invalid preset file. It was kept unchanged.","Deck presets");return;}
        catch(IOException){OrbitDialog.Show(parent,"Could not read presets. The existing file was kept.","Deck presets");return;}
        catch(UnauthorizedAccessException){OrbitDialog.Show(parent,"Could not read presets. The existing file was kept.","Deck presets");return;}
        catch(FormatException){OrbitDialog.Show(parent,"Invalid preset file. It was kept unchanged.","Deck presets");return;}
        using(var font=new Font("Segoe UI",11))
        using(var f=new Form{Name="DeckPresetManagerDialog",Text="ORBIT Deck presets",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(486,397),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
            Font=font,BackColor=panel,ForeColor=ink,ShowInTaskbar=false,AutoScroll=true}){
            var intro=new Label{Name="PresetCurrentPage",Left=16,Top=12,Width=454,Height=25};
            var list=new ListBox{Name="DeckPresetList",Left=16,Top=40,Width=454,Height=150,IntegralHeight=false,BackColor=BackColor,ForeColor=ink};
            Func<string,string,int,int,Button> make=(name,label,x,y)=>new Button{Name=name,Text=label,Left=x,Top=y,Width=144,Height=42,BackColor=line,ForeColor=ink};
            var save=make("SaveSelectedPreset","Save page",16,198);
            var rename=make("RenameSelectedPreset","Rename",171,198);
            var remove=make("DeleteSelectedPreset","Delete preset",326,198);
            var load=make("LoadNewPreset","Load as new",16,245);
            var replace=make("ReplaceFromPreset","Replace page",171,245);
            var done=make("PresetManagerDone","Done",326,342);done.BackColor=gold;done.ForeColor=AccentInk;done.DialogResult=DialogResult.OK;
            var status=new Label{Left=16,Top=292,Width=454,Height=44,ForeColor=dim};
            Action toggle=()=>{
                bool selected=list.SelectedIndex>=0;
                rename.Enabled=remove.Enabled=replace.Enabled=selected;
                load.Enabled=selected&&profiles.Length<DeckPageLimit;
            };
            Action<int,string> refresh=(index,message)=>{
                list.BeginUpdate();
                try{
                    list.Items.Clear();
                    foreach(var p in presets)list.Items.Add(p.Name+"  ·  "+p.ButtonCount+" button"+(p.ButtonCount==1?"":"s"));
                    list.SelectedIndex=presets.Count==0?-1:Math.Max(0,Math.Min(index,presets.Count-1));
                }finally{list.EndUpdate();}
                intro.Text="Current page: "+profiles[bank];
                status.Text=message??(presets.Count+" / "+DeckPresetLimit+" saved presets · local only"+(profiles.Length==DeckPageLimit?" · Page limit reached":""));
                toggle();
            };
            list.SelectedIndexChanged+=(sender,args)=>toggle();
            save.Click+=(sender,args)=>{
                string name=AskPresetName(f,"Save page preset",profiles[bank]);if(name==null)return;
                int index=presets.FindIndex(p=>string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase));
                if(index>=0&&!ConfirmPresetAction(f,"Replace saved preset","Overwrite preset \""+presets[index].Name+"\" with the current page?","Overwrite"))return;
                string error;
                if(SaveSelectedDeckPreset(presets,name,index>=0,out error))refresh(index<0?presets.Count-1:index,"Preset saved");
                else status.Text=error;
            };
            rename.Click+=(sender,args)=>{
                int index=list.SelectedIndex;if(index<0)return;
                string name=AskPresetName(f,"Rename preset",presets[index].Name);if(name==null)return;
                string error;if(RenameDeckPreset(presets,index,name,out error))refresh(index,"Preset renamed");else status.Text=error;
            };
            remove.Click+=(sender,args)=>{
                int index=list.SelectedIndex;if(index<0)return;
                if(!ConfirmPresetAction(f,"Delete preset","Delete saved preset \""+presets[index].Name+"\"? Existing Deck pages and image files are kept.","Delete"))return;
                string error;if(DeleteDeckPreset(presets,index,out error))refresh(index,"Preset deleted");else status.Text=error;
            };
            load.Click+=(sender,args)=>{
                int index=list.SelectedIndex;if(index<0)return;
                if(LoadDeckPreset(presets[index],false))refresh(index,"Loaded as a new page");
                else status.Text=note;
            };
            replace.Click+=(sender,args)=>{
                int index=list.SelectedIndex;if(index<0)return;
                if(!ConfirmPresetAction(f,"Replace Deck page","Replace all "+ConfiguredPageButtons(bank)+" configured buttons on \""+profiles[bank]+"\" with preset \""+presets[index].Name+"\"?\nThe page name and assigned hotkey are kept.","Replace"))return;
                if(LoadDeckPreset(presets[index],true))refresh(index,"Page replaced");else status.Text=note;
            };
            f.Controls.AddRange(new Control[]{intro,list,save,rename,remove,load,replace,status,done});f.AcceptButton=done;f.CancelButton=done;refresh(0,null);
            f.Height=Math.Min(f.Height,Screen.FromControl(this).WorkingArea.Height);
            OrbitChrome.Apply(f,parent as Form??this,BackColor,ink,gold);
            f.ShowDialog(parent);
        }
    }
}
