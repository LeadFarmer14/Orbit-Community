using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

partial class Orbit {
    const int DeckPageSize=24,DeckPageLimit=24,DeckNameLimit=12;
    const string DeckMagic="OrbitCommunity Deck 4",PreviousDeckMagic="OrbitCommunity Deck 3",LegacyDeckMagic="OrbitCommunity Deck 2";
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
        foreach(string file in new[]{"deck-pages-v3.txt","deck-pages-v2.txt"}){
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
        if(lines.Length<2||(lines[0]!=DeckMagic&&lines[0]!=PreviousDeckMagic&&lines[0]!=LegacyDeckMagic)||!int.TryParse(lines[1],out count)||count<1||count>DeckPageLimit||
            lines.Length!=2+count*(DeckPageSize+1))throw new InvalidDataException();
        var names=new string[count];
        var ids=new Guid[count];
        var seen=new HashSet<Guid>();
        var restored=new Tile[count*DeckPageSize];
        int at=2;
        for(int i=0;i<count;i++){
            string line=lines[at++];
            if(lines[0]==DeckMagic){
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

    void ChangePageName(bool add){
        if(add&&profiles.Length>=DeckPageLimit){Notify("Page limit reached");return;}
        using(var font=new Font("Segoe UI",11))
        using(var f=new Form{Text=add?"Add Deck page":"Rename Deck page",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(392,153),MaximizeBox=false,MinimizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog,
            BackColor=panel,ForeColor=ink,ShowInTaskbar=false,Font=font}){
            var name=new TextBox{Left=16,Top=42,Width=360,MaxLength=DeckNameLimit,Text=add?NextPageName():profiles[bank]};
            var hint=new Label{Left=16,Top=13,Width=360,Height=25,Text="Page name (up to 12 characters)"};
            var ok=new Button{Left=263,Top=98,Width=113,Height=38,Text=add?"Add page":"Rename",DialogResult=DialogResult.OK,BackColor=gold,ForeColor=panel};
            var cancel=new Button{Left=138,Top=98,Width=113,Height=38,Text="Cancel",DialogResult=DialogResult.Cancel,BackColor=line,ForeColor=ink};
            f.Controls.AddRange(new Control[]{hint,name,ok,cancel});
            f.AcceptButton=ok;f.CancelButton=cancel;f.ActiveControl=name;name.SelectAll();
            Action validate=()=>{
                string value=NormalizePageName(name.Text);
                ok.Enabled=value!=null&&!profiles.Where((p,i)=>add||i!=bank).Contains(value,StringComparer.OrdinalIgnoreCase);
                hint.Text=value!=null&&!ok.Enabled?"That page name is already in use.":"Page name (up to 12 characters)";
            };
            name.TextChanged+=(sender,args)=>validate();validate();
            if(f.ShowDialog(this)!=DialogResult.OK||!ok.Enabled)return;
            string label=NormalizePageName(name.Text);
            if(label==null)return;
            EnsureDeckPageIds();
            var previousNames=profiles;var previousTiles=tiles;var previousIds=pageIds;int previousBank=bank;
            if(add){
                profiles=profiles.Concat(new[]{label}).ToArray();
                pageIds=pageIds.Concat(new[]{Guid.NewGuid()}).ToArray();
                tiles=tiles.Concat(EmptyPage()).ToArray();bank=profiles.Length-1;
            }else{
                profiles=(string[])profiles.Clone();profiles[bank]=label;
            }
            if(!SaveDeck(add?"Page added":"Page renamed")){
                profiles=previousNames;tiles=previousTiles;pageIds=previousIds;bank=previousBank;RefreshWork();Invalidate();
            }
        }
    }

    bool CanRemoveDeckPage(){
        return deck&&editing&&profiles.Length>1&&!tilePointer&&!dragging&&pressed<0&&!closing&&orbitModalDepth==0;
    }

    int ConfiguredPageButtons(int page){
        return tiles.Skip(page*DeckPageSize).Take(DeckPageSize).Count(tile=>!string.IsNullOrEmpty(tile.kind));
    }

    void ConfirmRemoveDeckPage(){
        // The calling footer checks that no drag or dialog is active.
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
                DialogResult=DialogResult.Cancel,BackColor=gold,ForeColor=panel};
            f.Controls.AddRange(new Control[]{prompt,remove,cancel});
            f.AcceptButton=cancel;f.CancelButton=cancel;f.ActiveControl=cancel;
            if(f.ShowDialog(this)!=DialogResult.Yes)return;
        }
        RemoveDeckPage(id);
    }

    bool RemoveDeckPage(Guid id){
        int index=Array.IndexOf(pageIds,id);
        if(!deck||!editing||profiles.Length<2||index<0||index!=bank||tilePointer||dragging||pressed>=0||closing)return false;
        var oldNames=profiles;var oldTiles=tiles;var oldIds=pageIds;int oldBank=bank;
        try{
            // If a migration is still only in memory, persist the old layout first
            // so the existing atomic replacement always retains a recovery copy.
            if(!File.Exists(config))PersistDeckLayout();
            profiles=oldNames.Where((name,i)=>i!=index).ToArray();
            pageIds=oldIds.Where((page,i)=>i!=index).ToArray();
            tiles=oldTiles.Where((tile,i)=>i/DeckPageSize!=index).ToArray();
            bank=Math.Min(index,profiles.Length-1);
            PersistDeckLayout();
        }catch(IOException){
            profiles=oldNames;tiles=oldTiles;pageIds=oldIds;bank=oldBank;
            Notify("Could not save. Page kept.");return false;
        }catch(UnauthorizedAccessException){
            profiles=oldNames;tiles=oldTiles;pageIds=oldIds;bank=oldBank;
            Notify("Could not save. Page kept.");return false;
        }
        // Page IDs are the authority for shortcuts. A stale disk entry cannot
        // be registered or loaded even if this secondary write fails.
        bool shortcutsSaved=RemoveDeletedPageHotkey(PageTargetPrefix+id.ToString("N"));
        InvalidateDeckMedia();RefreshWork();
        Notify(shortcutsSaved?"Page removed":"Page removed; shortcut file could not be saved");
        return true;
    }

    sealed class DeckFooter {
        internal int First,Visible;
        internal Rectangle[] Tabs;
        internal Rectangle Previous,Next,Add,Rename,Remove,Hint;
    }

    DeckFooter FooterLayout(){
        const int gap=6,arrow=40,plus=42,rename=86,remove=86;
        int x=UiMargin,y=H-HeaderTop-HeaderHeight,height=HeaderHeight;
        int right=W-UiMargin;
        int budget=Math.Max(100,right-x-160-plus-gap-(editing?rename+remove+2*gap:0));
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
        if(editing){footer.Rename=new Rectangle(x,y,rename,height);x+=rename+gap;
            footer.Remove=new Rectangle(x,y,remove,height);x+=remove+gap;}
        footer.Hint=new Rectangle(x+8,y,Math.Max(0,right-x-8),height);
        return footer;
    }

    bool HandleDeckFooter(Point point){
        if(point.Y<H-FooterHeight)return false;
        var f=FooterLayout();
        for(int i=0;i<f.Tabs.Length;i++)if(f.Tabs[i].Contains(point)){ShowDeckPage(f.First+i);return true;}
        if(f.Previous.Contains(point)&&f.First>0){ShowDeckPage(f.First-1);return true;}
        if(f.Next.Contains(point)&&f.First+f.Visible<profiles.Length){ShowDeckPage(f.First+f.Visible);return true;}
        if(f.Add.Contains(point)){RunOrbitDialog(()=>ChangePageName(true));return true;}
        if(editing&&f.Rename.Contains(point)){RunOrbitDialog(()=>ChangePageName(false));return true;}
        if(editing&&f.Remove.Contains(point)){
            if(CanRemoveDeckPage())RunOrbitDialog(ConfirmRemoveDeckPage);
            else if(profiles.Length==1)Notify("Keep at least one page");
            return true;
        }
        return true;
    }

    void ShowDeckPage(int index){
        if(index<0||index>=profiles.Length)return;
        bank=index;note="";RefreshWork();Invalidate();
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
        if(editing){
            DrawButton(f.Rename,"RENAME",false);
            if(profiles.Length>1)DrawButton(f.Remove,"REMOVE",false);
            else Center("REMOVE",f.Remove,12,Color.FromArgb(105,dim));
        }
        string hint=DateTime.Now<until&&note!=""?note:editing?(profiles.Length==1?"KEEP AT LEAST ONE PAGE":"DRAG TO REORDER"):"ESC / DASHBOARD";
        UiText(hint,f.Hint,13,dim,true,true);
    }
}
