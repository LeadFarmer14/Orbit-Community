using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

partial class Orbit {
    // A backup contains only the Deck's text layout. It never copies files,
    // credentials, assets, other preference files, or hotkeys.
    const int DeckBackupLimit=4*1024*1024;
    static readonly UTF8Encoding deckBackupUtf8=new UTF8Encoding(false,true);
    sealed class DeckBackupLayout {
        internal string[] Names;
        internal Guid[] Ids;
        internal Tile[] Tiles;
        internal int Filled {get{return Tiles.Count(t=>t.kind!="");}}
    }
    static string BackupField(string field,int max){
        // Cap encoded data before decoding, and reject malformed UTF8.
        if(field.Length>((max*4+2)/3)*4+4)throw new InvalidDataException("A button field is too long.");
        string value=deckBackupUtf8.GetString(Convert.FromBase64String(field));
        if(value.Length>max||value.Any(char.IsControl))throw new InvalidDataException("Invalid button text.");
        return value;
    }
    static bool BackupLocalPath(string path){
        if(string.IsNullOrEmpty(path)||path.Length>1024||path.Length<3||
            !char.IsLetter(path[0])||path[1]!=':'||path[2]!='\\'||
            path.Substring(2).IndexOf(':')>=0||path.IndexOf('/')>=0||
            path.Split('\\').Any(p=>p==".."||p=="."||p.EndsWith(".")||p.EndsWith(" ")))return false;
        try{
            return Path.GetFullPath(path).Equals(path,StringComparison.OrdinalIgnoreCase)&&
                path.IndexOfAny(Path.GetInvalidPathChars())<0&&
                !path.Substring(3).Split('\\').Any(part=>part.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
                    new[]{"CON","PRN","AUX","NUL","COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9","LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"}.Contains(part.Split('.')[0].ToUpperInvariant()));
        }catch{return false;}
    }
    static bool BackupWebAddress(string target){
        Uri uri;
        return Uri.TryCreate(target,UriKind.Absolute,out uri)&&(uri.Scheme=="https"||uri.Scheme=="http")&&
            uri.Host.Length!=0&&uri.UserInfo.Length==0;
    }
    static bool BackupShortcut(string target){
        if(target.Length==0)return false;
        var parts=target.Split('+');
        if(parts.Length>4||parts.Distinct().Count()!=parts.Length)return false;
        for(int i=0;i<parts.Length;i++){
            Keys key;
            if(!Enum.TryParse<Keys>(parts[i],out key)||!Enum.IsDefined(typeof(Keys),key)||(int)key<1||(int)key>254||
                key.ToString()!=parts[i])return false;
            bool modifier=key==Keys.ControlKey||key==Keys.ShiftKey||key==Keys.Menu;
            if(modifier!=(i<parts.Length-1))return false;
        }
        return true;
    }
    static bool BackupIconPath(string path){
        return BackupLocalPath(path)&&new[]{".png",".jpg",".jpeg",".bmp",".gif"}.Contains(Path.GetExtension(path).ToLowerInvariant());
    }
    static Tile DecodeBackupTile(string line,string[] known){
        string[] fields=line.Split('|');
        if(fields.Length!=4&&fields.Length!=8&&fields.Length!=9)throw new InvalidDataException("Unknown button format.");
        var f=fields.Select((s,i)=>BackupField(s,i==2||i==3?1024:i==0?80:i==6?8:i==1||i==7?26:3)).ToArray();
        string kind=f[0],target=f[2],icon=f[3];
        if(kind!=""&&!known.Contains(kind))throw new InvalidDataException("This backup uses an unsupported button action.");
        if(kind==""&&(f[1]!=""||target!=""||icon!=""))throw new InvalidDataException("An empty button has unexpected data.");
        if(icon!=""&&!BackupIconPath(icon))throw new InvalidDataException("Unsupported image reference. Use a local image on a drive, not a network, device or relative path.");
        if(target!=""){
            if(kind=="Website"){if(!BackupWebAddress(target))throw new InvalidDataException("Invalid website address.");}
            else if(kind=="Keyboard shortcut"){if(!BackupShortcut(target))throw new InvalidDataException("Invalid keyboard shortcut.");}
            else if(kind=="Open file or app"||kind=="Open folder"||kind=="Run script"||kind==SpoonerAction){
                if(!BackupLocalPath(target))throw new InvalidDataException("The linked file must use an absolute local drive path.");
                if(kind=="Run script"&&!new[]{".ps1",".bat",".cmd"}.Contains(Path.GetExtension(target).ToLowerInvariant()))
                    throw new InvalidDataException("Unsupported script format.");
                if(kind==SpoonerAction&&!Path.GetFileName(target).Equals("SpoonerSystems.exe",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Invalid Spooner executable reference.");
            }else throw new InvalidDataException("Unexpected target for this button action.");
        }
        if(fields.Length>=8){
            int align,size,color;
            if(!int.TryParse(f[4],NumberStyles.None,CultureInfo.InvariantCulture,out align)||align<0||align>2||
                !int.TryParse(f[5],NumberStyles.None,CultureInfo.InvariantCulture,out size)||(size!=0&&(size<9||size>40))||
                f[6]!=""&&(f[6].Length!=8||!int.TryParse(f[6],NumberStyles.HexNumber,CultureInfo.InvariantCulture,out color))||
                fields.Length==9&&f[8]!="0"&&f[8]!="1")throw new InvalidDataException("Invalid button appearance.");
        }
        return Tile.Decode(line);
    }
    static DeckBackupLayout ParseDeckBackup(string[] lines,string[] known){
        int count;
        bool v1=lines.Length==3*DeckPageSize&&!lines[0].StartsWith("OrbitCommunity Deck",StringComparison.Ordinal);
        bool v4=!v1&&lines.Length>0&&lines[0]==DeckMagic;
        if(v1)count=3;
        else if(lines.Length<2||(!v4&&lines[0]!=PreviousDeckMagic&&lines[0]!=LegacyDeckMagic)||
            !int.TryParse(lines[1],NumberStyles.None,CultureInfo.InvariantCulture,out count)||count<1||count>DeckPageLimit||
            lines.Length!=2+count*(DeckPageSize+1))throw new InvalidDataException("Unrecognized or incomplete Deck backup.");
        var names=new List<string>();var ids=new List<Guid>();var buttons=new List<Tile>();
        int at=v1?0:2;
        for(int i=0;i<count;i++){
            string name;Guid id=Guid.NewGuid();
            if(v1)name=i==0?"Home":"Page "+(i+1);
            else {
                string row=lines[at++];
                if(v4){
                    int split=row.IndexOf('|');
                    if(split<1||!Guid.TryParseExact(row.Substring(split+1),"N",out id)||id==Guid.Empty||ids.Contains(id))
                        throw new InvalidDataException("Invalid or duplicate page ID.");
                    row=row.Substring(0,split);
                }
                name=NormalizePageName(BackupField(row,DeckNameLimit));
                if(name==null||names.Contains(name,StringComparer.OrdinalIgnoreCase))throw new InvalidDataException("Invalid or duplicate page name.");
            }
            var page=new Tile[DeckPageSize];
            for(int j=0;j<DeckPageSize;j++)page[j]=DecodeBackupTile(lines[at++],known);
            if(v1&&i>0&&page.All(t=>t.kind==""))continue;
            names.Add(name);ids.Add(id);buttons.AddRange(page);
        }
        return new DeckBackupLayout{Names=names.ToArray(),Ids=ids.ToArray(),Tiles=buttons.ToArray()};
    }
    static string[] ReadDeckBackup(string path){
        using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
            if(stream.Length<=0||stream.Length>DeckBackupLimit)throw new InvalidDataException("Backup is empty or larger than 4 MB.");
            byte[] data=new byte[(int)stream.Length];
            int at=0;
            while(at<data.Length){int n=stream.Read(data,at,data.Length-at);if(n==0)throw new EndOfStreamException();at+=n;}
            if(stream.ReadByte()!=-1)throw new InvalidDataException("Backup changed while being read.");
            string body=deckBackupUtf8.GetString(data);
            if(body.StartsWith("\uFEFF",StringComparison.Ordinal))body=body.Substring(1);
            using(var reader=new StringReader(body)){
                var rows=new List<string>();string row;
                while((row=reader.ReadLine())!=null){
                    if(rows.Count>=2+DeckPageLimit*(DeckPageSize+1)||row.Length>16000)
                        throw new InvalidDataException("Backup exceeds the Deck layout limits.");
                    rows.Add(row);
                }
                return rows.ToArray();
            }
        }
    }
    static void WriteDeckBackup(string path,string[] rows){
        byte[] bytes=deckBackupUtf8.GetBytes(string.Join("\r\n",rows)+"\r\n");
        if(bytes.Length>DeckBackupLimit)throw new InvalidDataException("Backup exceeds 4 MB.");
        // Never overwrite a previously saved backup, even if the destination changes
        // after the Save As dialog. Stage beside it and move atomically.
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                stream.Write(bytes,0,bytes.Length);stream.Flush(true);
            }
            File.Move(temp,path);
        }finally{try{File.Delete(temp);}catch{}}
    }
    bool ExportDeckBackup(IWin32Window owner,bool required){
        const string privacy="The backup includes your button names, linked file and image paths, website addresses (including possible private URL tokens), and keyboard shortcuts. It does not include the linked files, artwork, account settings, or navigation hotkeys. Keep it private. ORBIT does not upload it.";
        if(MessageBox.Show(owner,privacy+(required?"\n\nSave a recovery copy before replacing your Deck.":"\n\nChoose where to save your backup."),"Local Deck backup",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return false;
        using(var save=new SaveFileDialog{Filter="ORBIT Deck backup (*.orbitdeck)|*.orbitdeck",DefaultExt="orbitdeck",AddExtension=true,
            FileName="ORBIT-Deck-"+DateTime.Now.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+".orbitdeck",Title="Save a new local Deck backup",OverwritePrompt=true}){
            if(save.ShowDialog(owner)!=DialogResult.OK)return false;
            try {
                string[] rows=EncodeDeckPages().ToArray();
                // Do not create an unusable recovery copy.
                ParseDeckBackup(rows,actions);
                WriteDeckBackup(save.FileName,rows);
                return true;
            }catch(Exception ex){MessageBox.Show(owner,"Backup not saved. Choose a new file name; verify linked paths in Edit.\n\n"+ex.Message,"Could not save backup",MessageBoxButtons.OK,MessageBoxIcon.Warning);return false;}
        }
    }
    bool CommitDeckBackup(DeckBackupLayout proposed){
        var names=profiles;var ids=pageIds;var previous=tiles;int selected=bank;
        profiles=proposed.Names;pageIds=proposed.Ids;tiles=proposed.Tiles;bank=Math.Max(0,Array.IndexOf(pageIds,ids[selected]));
        try{PersistDeckLayout();}
        catch(Exception ex){
            profiles=names;pageIds=ids;tiles=previous;bank=selected;
            MessageBox.Show(this,"Your existing Deck was preserved. "+ex.Message,"Could not save layout");
            return false;
        }
        InvalidateDeckMedia();Notify("Deck restored");
        // Direct page hotkeys are GUID keyed. Unknown targets are ignored on
        // registration and subsequent load. Preserve valid local shortcuts.
        hotkeyBindings=hotkeyBindings.Where(p=>KnownHotkeyTarget(p.Key)).ToDictionary(p=>p.Key,p=>p.Value);
        // Persist the filtered map without re-registering shortcuts while modal.
        // If this secondary write fails, the unknown GUIDs remain inert and
        // existing valid bindings stay intact on disk and in memory.
        string temp=OrbitHotkeyFile+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            if(File.Exists(OrbitHotkeyFile)){
                File.WriteAllLines(temp,EncodeOrbitHotkeys(hotkeyBindings));
                File.Replace(temp,OrbitHotkeyFile,null);
            }
        }catch(Exception ex){
            MessageBox.Show(this,"The Deck was restored. Obsolete page shortcuts could not be removed from disk, but cannot activate an absent page. "+ex.Message,"Hotkey cleanup");
        }finally{try{File.Delete(temp);}catch{}}
        SuspendOrbitHotkeys();RefreshWork();Invalidate();
        return true;
    }
    void RestoreDeckBackup(IWin32Window owner){
        using(var open=new OpenFileDialog{Filter="Deck backup or legacy layout|*.orbitdeck;*.txt",Title="Choose a local Deck backup",CheckFileExists=true,DereferenceLinks=false}){
            if(open.ShowDialog(owner)!=DialogResult.OK)return;
            try{
                var proposed=ParseDeckBackup(ReadDeckBackup(open.FileName),actions);
                string summary=proposed.Names.Length+" page(s), "+proposed.Filled+" configured button(s).\n\n"+
                    "Pages: "+string.Join(", ",proposed.Names)+"\n\nReplace all current Deck pages? Nothing runs during restore. Only use backups you trust; inspect links and scripts before tapping imported buttons. Missing artwork and files may need relinking. Navigation hotkeys stay local and unmatched page shortcuts are removed.";
                if(MessageBox.Show(owner,summary,"Review Deck backup",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                if(!ExportDeckBackup(owner,true))return;
                if(CommitDeckBackup(proposed))MessageBox.Show(owner,"Deck restored. Use Check links / relink to review your buttons.","Deck backup");
            }catch(Exception ex){MessageBox.Show(owner,"Nothing was restored. The existing Deck is unchanged.\n\n"+ex.Message,"Could not read backup",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
    }
    void ResetDeckBackup(IWin32Window owner){
        if(MessageBox.Show(owner,"Reset all Deck pages to one Home page with the six media buttons? Your other ORBIT preferences and linked files will not be deleted. A recovery backup is required.","Reset Deck",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        if(!ExportDeckBackup(owner,true))return;
        var defaults=EmptyPage();for(int i=0;i<6;i++)defaults[i]=new Tile(actions[i],actions[i]);
        if(CommitDeckBackup(new DeckBackupLayout{Names=new[]{"Home"},Ids=new[]{Guid.NewGuid()},Tiles=defaults}))
            MessageBox.Show(owner,"Deck reset. Use Restore backup to recover the previous layout.","Deck backup");
    }
    static bool IsLocalLinkAvailable(string path,bool directory){
        if(!BackupLocalPath(path))return false;
        try{
            var root=Path.GetPathRoot(path);
            if(new DriveInfo(root).DriveType==DriveType.Network)return false;
            // Avoid following junctions/symlinks or probing redirected directories.
            if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return false;
            string cursor=root;
            foreach(string part in path.Substring(root.Length).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries)){
                cursor=Path.Combine(cursor,part);
                if((File.GetAttributes(cursor)&FileAttributes.ReparsePoint)!=0)return false;
            }
            return directory?Directory.Exists(path):File.Exists(path);
        }catch{return false;}
    }
    string DeckLinkStatus(Tile t){
        if(t.kind=="")return "";
        if(!actions.Contains(t.kind))return "Unsupported action; choose a replacement action";
        if(t.kind=="Open file or app"||t.kind=="Open folder"||t.kind=="Run script"||t.kind==SpoonerAction){
            if(t.kind!=SpoonerAction||t.target!=""){
                if(!IsLocalLinkAvailable(t.target,t.kind=="Open folder"))return "Linked file or folder unavailable; choose its location again";
            }
        }else if(t.kind=="Website"&&!BackupWebAddress(t.target))return "Invalid website; enter an HTTP or HTTPS address";
        else if(t.kind=="Keyboard shortcut"&&!BackupShortcut(t.target))return "Invalid shortcut; record it again";
        if(t.icon!=""&&(!BackupIconPath(t.icon)||!IsLocalLinkAvailable(t.icon,false)))return "Custom image unavailable; pick another image or restore the default";
        return "";
    }
    void ReviewDeckLinks(Form owner){
        // Explicit user-initiated inspection. No disk scan or per-frame IO.
        using(var f=new Form{Text="Check Deck links / relink",ClientSize=new Size(560,350),StartPosition=FormStartPosition.CenterParent,BackColor=panel,ForeColor=ink,
            Font=owner.Font,MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false}){
            var list=new ListBox{Left=16,Top=50,Width=528,Height=224,HorizontalScrollbar=true};
            var indices=new List<int>();
            var title=new Label{Left=16,Top=12,Width=528,Height=35,Text="Missing or invalid links. Select a button to repair it."};
            var edit=new Button{Left=16,Top=288,Width=350,Height=42,Text="Edit selected button",BackColor=gold,ForeColor=panel};
            var close=new Button{Left=382,Top=288,Width=162,Height=42,Text="Done",BackColor=line,DialogResult=DialogResult.OK};
            Action refresh=()=>{
                indices.Clear();list.Items.Clear();
                for(int i=0;i<tiles.Length;i++){
                    string issue=DeckLinkStatus(tiles[i]);if(issue=="")continue;
                    indices.Add(i);list.Items.Add(profiles[i/DeckPageSize]+" / Button "+(i%DeckPageSize+1)+" / "+tiles[i].label+": "+issue);
                }
                title.Text=indices.Count==0?"No missing or invalid links found. Linked actions have not been run.":"Select a button that needs attention.";
                if(indices.Count>0)list.SelectedIndex=0;
                edit.Enabled=indices.Count>0;
            };
            list.SelectedIndexChanged+=(s,e)=>edit.Enabled=list.SelectedIndex>=0;
            edit.Click+=(s,e)=>{
                if(list.SelectedIndex<0)return;
                int n=indices[list.SelectedIndex],old=bank;bank=n/DeckPageSize;
                try{EditTile(n);}finally{bank=old;RefreshWork();Invalidate();}
                refresh();
            };
            close.DialogResult=DialogResult.OK;f.CancelButton=close;f.Controls.AddRange(new Control[]{list,title,edit,close});refresh();
            f.ShowDialog(owner);
        }
    }
    void ConfigureDeckBackups(Form owner){
        using(var f=new Form{Text="Deck backup and recovery",ClientSize=new Size(520,324),StartPosition=FormStartPosition.CenterParent,
            BackColor=panel,ForeColor=ink,Font=owner.Font,MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,AutoScroll=true}){
            var title=new Label{Left=18,Top=14,Width=484,Height=44,Text="Save or recover your Deck. Backups stay on your computer and contain links, not the linked files."};
            var save=new Button{Left=18,Top=66,Width=484,Height=42,Text="Save Deck backup…",BackColor=line};
            var restore=new Button{Left=18,Top=116,Width=484,Height=42,Text="Restore from backup…",BackColor=line};
            var relink=new Button{Left=18,Top=166,Width=484,Height=42,Text="Check links / relink…",BackColor=line};
            var reset=new Button{Left=18,Top=216,Width=484,Height=42,Text="Reset Deck to defaults…",BackColor=line};
            var done=new Button{Left=352,Top=270,Width=150,Height=38,Text="Done",BackColor=gold,ForeColor=panel,DialogResult=DialogResult.OK};
            save.Click+=(s,e)=>{if(ExportDeckBackup(f,false))MessageBox.Show(f,"Deck backup saved.","Deck backup");};
            restore.Click+=(s,e)=>RestoreDeckBackup(f);reset.Click+=(s,e)=>ResetDeckBackup(f);relink.Click+=(s,e)=>ReviewDeckLinks(f);
            f.CancelButton=done;f.Controls.AddRange(new Control[]{title,save,restore,relink,reset,done});
            f.Height=Math.Min(f.Height,Screen.FromControl(owner).WorkingArea.Height);
            f.ShowDialog(owner);
        }
    }
}
