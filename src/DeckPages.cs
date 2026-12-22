using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

partial class Orbit {
    const int DeckPageSize=24,DeckPageLimit=24,DeckNameLimit=12;
    const string DeckMagic="OrbitCommunity Deck 5",GuidDeckMagic="OrbitCommunity Deck 4",PreviousDeckMagic="OrbitCommunity Deck 3",LegacyDeckMagic="OrbitCommunity Deck 2";
    string[] profiles={"Home"};
    Guid[] pageIds={Guid.NewGuid()};

    void EnsureDeckPageIds(){
        if(pageIds.Length==profiles.Length)return;
        pageIds=Enumerable.Range(0,profiles.Length).Select(i=>i<pageIds.Length?pageIds[i]:Guid.NewGuid()).ToArray();
    }
    readonly string[] legacyProfiles={"Home","Page 2","Page 3"};

    static string NormalizePageName(string value){
        value=(value??"").Trim();
        return value.Length>0&&value.Length<=DeckNameLimit&&!value.Any(char.IsControl)?value:null;
    }

    static Tile[] EmptyPage(){return Enumerable.Range(0,DeckPageSize).Select(i=>new Tile()).ToArray();}

    void LoadDeckLayout(){
        if(File.Exists(config)){
            ReadDeckPages(File.ReadAllLines(config));
            return;
        }
        foreach(string file in new[]{"deck-pages-v4.txt","deck-pages-v3.txt","deck-pages-v2.txt"}){
            string previous=Path.Combine(Path.GetDirectoryName(config),file);
            if(!File.Exists(previous))continue;
            ReadDeckPages(File.ReadAllLines(previous));
            return;
        }
        string old=Path.Combine(Path.GetDirectoryName(config),"deck-v1.txt");
        bool hasLegacy=File.Exists(old);
        Tile[] oldTiles=hasLegacy?File.ReadAllLines(old).Select(Tile.Decode).ToArray():tiles.Concat(EmptyPage()).Concat(EmptyPage()).ToArray();
        if(oldTiles.Length!=3*DeckPageSize)throw new InvalidDataException();
        MigrateDeckPages(legacyProfiles,oldTiles);
    }

    void MigrateDeckPages(string[] names,Tile[] oldTiles){
        var pageNames=new List<string>();
        var retained=new List<Tile>();
        for(int i=0;i<3;i++){
            string defaultName=i==0?"Home":"Page "+(i+1);
            string name=NormalizePageName(names[i])??defaultName;
            var page=oldTiles.Skip(i*DeckPageSize).Take(DeckPageSize).ToArray();
            // Preserve every populated or renamed legacy page. Only empty placeholders disappear.
            if(i>0&&name==defaultName&&!page.Any(tile=>tile.kind.Length!=0||tile.label.Length!=0||tile.target.Length!=0||tile.icon.Length!=0))continue;
            pageNames.Add(name);retained.AddRange(page);
        }
        profiles=pageNames.ToArray();tiles=retained.ToArray();pageIds=profiles.Select(_=>Guid.NewGuid()).ToArray();
    }

    void ReadDeckPages(string[] lines){
        int count;
        if(lines.Length<2||(lines[0]!=DeckMagic&&lines[0]!=GuidDeckMagic&&lines[0]!=PreviousDeckMagic&&lines[0]!=LegacyDeckMagic)||!int.TryParse(lines[1],out count)||count<1||count>DeckPageLimit||
            lines.Length!=2+count*(DeckPageSize+1))throw new InvalidDataException();
        var names=new string[count];
        var ids=new Guid[count];
        var seen=new HashSet<Guid>();
        var restored=new Tile[count*DeckPageSize];
        int at=2;
        for(int i=0;i<count;i++){
            string line=lines[at++];
            if(lines[0]==DeckMagic||lines[0]==GuidDeckMagic){
                int separator=line.IndexOf('|');
                if(separator<1||!Guid.TryParseExact(line.Substring(separator+1),"N",out ids[i])||
                    ids[i]==Guid.Empty||!seen.Add(ids[i]))throw new InvalidDataException();
                line=line.Substring(0,separator);
            }else ids[i]=Guid.NewGuid();
            names[i]=NormalizePageName(Encoding.UTF8.GetString(Convert.FromBase64String(line)));
            if(names[i]==null)throw new InvalidDataException();
            for(int j=0;j<DeckPageSize;j++)restored[i*DeckPageSize+j]=Tile.Decode(lines[at++]);
        }
        profiles=names;tiles=restored;pageIds=ids;
    }

    IEnumerable<string> EncodeDeckPages(){
        EnsureDeckPageIds();
        yield return DeckMagic;
        yield return profiles.Length.ToString(System.Globalization.CultureInfo.InvariantCulture);
        for(int i=0;i<profiles.Length;i++){
            yield return Convert.ToBase64String(Encoding.UTF8.GetBytes(profiles[i]))+"|"+pageIds[i].ToString("N");
            for(int j=0;j<DeckPageSize;j++)yield return tiles[i*DeckPageSize+j].Encode();
        }
    }

    string NextPageName(){
        for(int i=2;i<=DeckPageLimit*2;i++){
            string name="Page "+i;
            if(!profiles.Contains(name,StringComparer.OrdinalIgnoreCase))return name;
        }
        return "New page";
    }

    string SelectionFile {get{return Path.Combine(Path.GetDirectoryName(config),"deck-selection-v1.txt");}}
    void RestoreDeckSelection(){
        bank=0;
        try{
            Guid id;
            if(File.Exists(SelectionFile)&&new FileInfo(SelectionFile).Length<=64&&Guid.TryParseExact(File.ReadAllText(SelectionFile).Trim(),"N",out id)){
                int index=Array.IndexOf(pageIds,id);
                if(index>=0)bank=index;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void PersistDeckSelection(){
        EnsureDeckPageIds();
        try{
            if(!File.Exists(config))PersistDeckLayout();
            Directory.CreateDirectory(Path.GetDirectoryName(SelectionFile));
            string tmp=SelectionFile+".tmp";
            File.WriteAllText(tmp,pageIds[bank].ToString("N"));
            if(File.Exists(SelectionFile))File.Replace(tmp,SelectionFile,null);
            else File.Move(tmp,SelectionFile);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }

    // All page-level changes share the existing atomic layout writer. The old
    // page arrays and selected index remain intact if that write fails.
    bool CommitDeckPageLayout(string[] names,Guid[] ids,Tile[] revised,int selected,string status){
        if(names.Length<1||names.Length>DeckPageLimit||ids.Length!=names.Length||revised.Length!=names.Length*DeckPageSize||
            selected<0||selected>=names.Length||ids.Any(i=>i==Guid.Empty)||ids.Distinct().Count()!=ids.Length||
            names.Any(n=>n==null||NormalizePageName(n)!=n))return false;
        var oldNames=profiles;var oldTiles=tiles;var oldIds=pageIds;int oldBank=bank;
        try{
            profiles=names;tiles=revised;pageIds=ids;bank=selected;
            PersistDeckLayout();
        }catch(IOException){
            profiles=oldNames;tiles=oldTiles;pageIds=oldIds;bank=oldBank;
            Notify("Could not save. Layout kept.");return false;
        }catch(UnauthorizedAccessException){
            profiles=oldNames;tiles=oldTiles;pageIds=oldIds;bank=oldBank;
            Notify("Could not save. Layout kept.");return false;
        }
        bool shortcutsSaved=PruneDeletedPageHotkeys();
        PersistDeckSelection();
        InvalidateDeckMedia();RefreshWork();
        Notify(shortcutsSaved?status:status+"; shortcut file could not be saved");
        NotifyDeckAccessibilityChanged();
        return true;
    }

    bool CanManageDeckPages(){
        return deck&&editing&&!tilePointer&&!dragging&&pressed<0&&!closing;
    }

    bool AddDeckPage(string name){
        if(profiles.Length>=DeckPageLimit||NormalizePageName(name)!=name||name==null||
            profiles.Contains(name,StringComparer.OrdinalIgnoreCase))return false;
        EnsureDeckPageIds();
        return CommitDeckPageLayout(profiles.Concat(new[]{name}).ToArray(),pageIds.Concat(new[]{Guid.NewGuid()}).ToArray(),
            tiles.Concat(EmptyPage()).ToArray(),profiles.Length,"Page added");
    }

    bool RenameDeckPage(string name){
        if(!CanManageDeckPages()||name==null||NormalizePageName(name)!=name||
            profiles.Where((p,i)=>i!=bank).Contains(name,StringComparer.OrdinalIgnoreCase))return false;
        if(profiles[bank]==name)return true;
        EnsureDeckPageIds();
        var names=(string[])profiles.Clone();names[bank]=name;
        return CommitDeckPageLayout(names,pageIds,tiles,bank,"Page renamed");
    }

    string DuplicatePageName(){
        for(int i=2;i<=DeckPageLimit*2;i++){
            string suffix=" "+i;
            string stem=profiles[bank];
            string name=stem.Substring(0,Math.Min(stem.Length,DeckNameLimit-suffix.Length)).TrimEnd()+suffix;
            if(!profiles.Contains(name,StringComparer.OrdinalIgnoreCase))return name;
        }
        return NextPageName();
    }
    bool DuplicateDeckPage(){
        if(!CanManageDeckPages()||profiles.Length>=DeckPageLimit)return false;
        EnsureDeckPageIds();
        int insert=bank+1;
        // Encode/decode makes independent Tile objects with all persisted style,
        // action and optional image path fields intact; no image file is copied.
        var copies=tiles.Skip(bank*DeckPageSize).Take(DeckPageSize).Select(t=>Tile.Decode(t.Encode())).ToArray();
        var names=profiles.Take(insert).Concat(new[]{DuplicatePageName()}).Concat(profiles.Skip(insert)).ToArray();
        var ids=pageIds.Take(insert).Concat(new[]{Guid.NewGuid()}).Concat(pageIds.Skip(insert)).ToArray();
        var revised=tiles.Take(insert*DeckPageSize).Concat(copies).Concat(tiles.Skip(insert*DeckPageSize)).ToArray();
        return CommitDeckPageLayout(names,ids,revised,insert,"Page duplicated");
    }

    bool MoveDeckPage(int delta){
        int target=bank+delta;
        if(!CanManageDeckPages()||Math.Abs(delta)!=1||target<0||target>=profiles.Length)return false;
        EnsureDeckPageIds();
        var order=Enumerable.Range(0,profiles.Length).ToArray();
        order[bank]=target;order[target]=bank;
        return CommitDeckPageLayout(order.Select(i=>profiles[i]).ToArray(),order.Select(i=>pageIds[i]).ToArray(),
            order.SelectMany(i=>tiles.Skip(i*DeckPageSize).Take(DeckPageSize)).ToArray(),target,"Page moved");
    }

    bool ChangePageName(bool add,Form parent=null){
        if(add&&profiles.Length>=DeckPageLimit){Notify("Page limit reached");return false;}
        using(var font=new Font("Segoe UI",11))
        using(var f=new Form{Text=add?"Add Deck page":"Rename Deck page",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(392,153),MaximizeBox=false,MinimizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog,
            BackColor=panel,ForeColor=ink,ShowInTaskbar=false,Font=font}){
            var name=new TextBox{Name="PageName",Left=16,Top=42,Width=360,MaxLength=DeckNameLimit,Text=add?NextPageName():profiles[bank]};
            var hint=new Label{Left=16,Top=13,Width=360,Height=25,Text="Page name (up to 12 characters)"};
            var ok=new Button{Name="SavePageName",Left=263,Top=98,Width=113,Height=38,Text=add?"Add page":"Rename",DialogResult=DialogResult.OK,BackColor=gold,ForeColor=AccentInk};
            var cancel=new Button{Left=138,Top=98,Width=113,Height=38,Text="Cancel",DialogResult=DialogResult.Cancel,BackColor=line,ForeColor=ink};
            f.Controls.AddRange(new Control[]{hint,name,ok,cancel});
            f.AcceptButton=ok;f.CancelButton=cancel;f.ActiveControl=name;name.SelectAll();
            Action validate=()=>{
                string value=NormalizePageName(name.Text);
                ok.Enabled=value!=null&&!profiles.Where((p,i)=>add||i!=bank).Contains(value,StringComparer.OrdinalIgnoreCase);
                hint.Text=value!=null&&!ok.Enabled?"That page name is already in use.":"Page name (up to 12 characters)";
            };
            name.TextChanged+=(sender,args)=>validate();validate();
            OrbitChrome.Apply(f,parent as Form??this,BackColor,ink,gold);
            if(f.ShowDialog(parent??this)!=DialogResult.OK||!ok.Enabled)return false;
            string label=NormalizePageName(name.Text);
            return add?AddDeckPage(label):RenameDeckPage(label);
        }
    }

    bool CanRemoveDeckPage(){return CanManageDeckPages()&&profiles.Length>1;}

    int ConfiguredPageButtons(int page){
        return tiles.Skip(page*DeckPageSize).Take(DeckPageSize).Count(tile=>!string.IsNullOrEmpty(tile.kind));
    }

    bool ConfirmRemoveDeckPage(Form parent){
        if(!CanRemoveDeckPage())return false;
        EnsureDeckPageIds();
        Guid id=pageIds[bank];
        int count=ConfiguredPageButtons(bank);
        using(var font=new Font("Segoe UI",11))
        using(var f=new Form{Text="Remove Deck page",Name="RemoveDeckPageDialog",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(420,190),MaximizeBox=false,MinimizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog,
            BackColor=panel,ForeColor=ink,ShowInTaskbar=false,Font=font}){
            var prompt=new Label{Left=16,Top=16,Width=388,Height=116,
                Text="Remove \""+profiles[bank]+"\" and its "+count+" configured button"+(count==1?"":"s")+"?"+
                "\n\nOther pages and image files are kept. Any shortcut assigned to this page will be removed."};
            var remove=new Button{Name="ConfirmRemovePage",Text="Remove page",Left=259,Top=140,Width=145,Height=36,
                DialogResult=DialogResult.Yes,BackColor=line,ForeColor=ink};
            var cancel=new Button{Name="CancelRemovePage",Text="Cancel",Left=115,Top=140,Width=135,Height=36,
                DialogResult=DialogResult.Cancel,BackColor=gold,ForeColor=AccentInk};
            f.Controls.AddRange(new Control[]{prompt,remove,cancel});
            f.AcceptButton=cancel;f.CancelButton=cancel;f.ActiveControl=cancel;
            OrbitChrome.Apply(f,parent as Form??this,BackColor,ink,gold);
            if(f.ShowDialog(parent??this)!=DialogResult.Yes)return false;
        }
        return RemoveDeckPage(id);
    }

    bool RemoveDeckPage(Guid id){
        int index=Array.IndexOf(pageIds,id);
        if(!CanRemoveDeckPage()||index<0||index!=bank)return false;
        return CommitDeckPageLayout(profiles.Where((name,i)=>i!=index).ToArray(),
            pageIds.Where((page,i)=>i!=index).ToArray(),tiles.Where((tile,i)=>i/DeckPageSize!=index).ToArray(),
            Math.Min(index,profiles.Length-2),"Page removed");
    }

    void ManageDeckPages(){
        if(!CanManageDeckPages())return;
        using(var font=new Font("Segoe UI",11))
        using(var f=new Form{Text="ORBIT Deck pages",Name="DeckPageManagerDialog",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(486,393),MaximizeBox=false,MinimizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog,
            BackColor=panel,ForeColor=ink,ShowInTaskbar=false,Font=font,AutoScroll=true}){
            var list=new ListBox{Name="DeckPageList",Left=16,Top=40,Width=454,Height=150,IntegralHeight=false,BackColor=BackColor,ForeColor=ink};
            var intro=new Label{Text="Select a page to manage",Left=16,Top=14,Width=454,Height=24};
            var status=new Label{Name="PageManagerStatus",Left=16,Top=291,Width=454,Height=46,ForeColor=dim};
            Func<string,string,int,int,Button> make=(name,label,x,y)=>new Button{Name=name,Text=label,Left=x,Top=y,Width=144,Height=42,BackColor=line,ForeColor=ink};
            var add=make("AddSelectedPage","Add page",16,198);
            var rename=make("RenameSelectedPage","Rename",171,198);
            var duplicate=make("DuplicateSelectedPage","Duplicate",326,198);
            var left=make("MovePageLeft","← Move left",16,245);
            var right=make("MovePageRight","Move right →",171,245);
            var remove=make("RemoveSelectedPage","Remove",326,245);
            var presets=make("OpenPagePresets","Presets…",16,342);
            var done=make("PageManagerDone","Done",326,342);done.BackColor=gold;done.ForeColor=AccentInk;done.DialogResult=DialogResult.OK;
            bool refreshing=false;
            Action refresh=()=>{
                refreshing=true;list.BeginUpdate();
                try{
                    list.Items.Clear();
                    for(int i=0;i<profiles.Length;i++){int count=ConfiguredPageButtons(i);list.Items.Add(profiles[i]+"  ·  "+count+" button"+(count==1?"":"s"));}
                    list.SelectedIndex=bank;
                }finally{list.EndUpdate();refreshing=false;}
                add.Enabled=duplicate.Enabled=profiles.Length<DeckPageLimit;
                left.Enabled=bank>0;right.Enabled=bank<profiles.Length-1;remove.Enabled=profiles.Length>1;
                status.Text=profiles.Length+" / "+DeckPageLimit+" pages"+(profiles.Length==1?"  ·  Keep at least one page":profiles.Length==DeckPageLimit?"  ·  Page limit reached":"");
            };
            Action<Func<bool>> perform=action=>{
                bool changed=action();refresh();
                if(!changed&&DateTime.Now<until&&note.StartsWith("Could not save"))status.Text=note;
            };
            list.SelectedIndexChanged+=(sender,args)=>{if(!refreshing&&list.SelectedIndex>=0){ShowDeckPage(list.SelectedIndex);refresh();}};
            add.Click+=(sender,args)=>perform(()=>ChangePageName(true,f));
            rename.Click+=(sender,args)=>perform(()=>ChangePageName(false,f));
            duplicate.Click+=(sender,args)=>perform(DuplicateDeckPage);
            left.Click+=(sender,args)=>perform(()=>MoveDeckPage(-1));
            right.Click+=(sender,args)=>perform(()=>MoveDeckPage(1));
            remove.Click+=(sender,args)=>perform(()=>ConfirmRemoveDeckPage(f));
            presets.Click+=(sender,args)=>{ManageDeckPresets(f);refresh();};
            f.Controls.AddRange(new Control[]{intro,list,add,rename,duplicate,left,right,remove,presets,status,done});
            f.AcceptButton=done;f.CancelButton=done;refresh();
            f.Height=Math.Min(f.Height,Screen.FromControl(this).WorkingArea.Height);
            OrbitChrome.Apply(f,this,BackColor,ink,gold);
            f.ShowDialog(this);
        }
    }

    sealed class DeckFooter {
        internal int First,Visible;
        internal Rectangle[] Tabs;
        internal Rectangle Previous,Next,Add,Manage,Hint;
    }

    DeckFooter FooterLayout(){
        const int gap=6,arrow=40,plus=42,manage=112;
        int x=UiMargin,y=H-HeaderTop-HeaderHeight,height=HeaderHeight;
        int right=W-UiMargin;
        int budget=Math.Max(100,right-x-160-plus-gap-(editing?manage+gap:0));
        int wanted=Math.Max(1,Math.Min(8,budget/112));
        bool scroll=profiles.Length>wanted;
        int tabBudget=budget-(scroll?2*(arrow+gap):0);
        int slots=scroll?Math.Max(1,Math.Min(8,tabBudget/112)):wanted;
        int first=(bank/slots)*slots,count=Math.Min(slots,profiles.Length-first);
        int width=Math.Min(132,Math.Max(86,tabBudget/slots-gap));
        var footer=new DeckFooter{First=first,Visible=slots,Tabs=new Rectangle[count]};
        if(scroll){footer.Previous=new Rectangle(x,y,arrow,height);x+=arrow+gap;}
        for(int i=0;i<count;i++){footer.Tabs[i]=new Rectangle(x,y,width,height);x+=width+gap;}
        if(scroll){footer.Next=new Rectangle(x,y,arrow,height);x+=arrow+gap;}
        footer.Add=new Rectangle(x,y,plus,height);x+=plus+gap;
        if(editing){footer.Manage=new Rectangle(x,y,manage,height);x+=manage+gap;}
        footer.Hint=new Rectangle(x+8,y,Math.Max(0,right-x-8),height);
        return footer;
    }

    bool HandleDeckFooter(Point point){
        if(point.Y<H-FooterHeight)return false;
        var f=FooterLayout();
        for(int i=0;i<f.Tabs.Length;i++)if(f.Tabs[i].Contains(point)){ShowDeckPage(f.First+i);return true;}
        if(f.Previous.Contains(point)&&f.First>0){ShowDeckPage(f.First-1);return true;}
        if(f.Next.Contains(point)&&f.First+f.Visible<profiles.Length){ShowDeckPage(f.First+f.Visible);return true;}
        if(f.Add.Contains(point)&&profiles.Length<DeckPageLimit&&orbitModalDepth==0){RunOrbitDialog(()=>{ChangePageName(true);});return true;}
        if(editing&&f.Manage.Contains(point)){
            if(CanManageDeckPages()&&orbitModalDepth==0)RunOrbitDialog(ManageDeckPages);
            return true;
        }
        return true;
    }

    void ShowDeckPage(int index){
        if(index<0||index>=profiles.Length)return;
        if(bank!=index){bank=index;if(runtimeStarted)PersistDeckSelection();}note="";RefreshWork();Invalidate();NotifyDeckAccessibilityChanged();
    }

    void DrawDeckFooter(){
        if(paintClip.Bottom<=H-FooterHeight)return;
        var f=FooterLayout();
        for(int i=0;i<f.Tabs.Length;i++)DrawButton(f.Tabs[i],profiles[f.First+i].ToUpperInvariant(),bank==f.First+i);
        if(!f.Previous.IsEmpty){
            DrawButton(f.Previous,"‹",false);
            DrawButton(f.Next,"›",false);
        }
        if(profiles.Length<DeckPageLimit)DrawButton(f.Add,"+",false);
        if(editing)DrawButton(f.Manage,"PAGES…",false);
        string hint=DateTime.Now<until&&note!=""?note:editing?(f.Hint.Width>=285?"TAP FOR OPTIONS / DRAG TO REORDER":"TAP / DRAG"):"ESC / DASHBOARD";
        UiText(hint,f.Hint,13,dim,true,true);
    }
}
