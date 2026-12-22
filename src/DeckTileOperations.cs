using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Orbit {
    // Only local editing data; no use of the OS clipboard, keys, or polling.
    const int DeckTileUndoLimit=12;
    struct DeckTileAddress {
        internal Guid Page;
        internal int Slot;
        internal DeckTileAddress(Guid page,int slot){Page=page;Slot=slot;}
        internal bool Same(DeckTileAddress other){return Page==other.Page&&Slot==other.Slot;}
    }
    sealed class DeckTileChange {
        internal DeckTileAddress Address;
        internal Tile Before,After;
    }
    sealed class DeckTileTransfer {
        internal DeckTileAddress Source;
        internal Tile Tile;
        internal bool Cut;
    }
    readonly List<List<DeckTileChange>> deckTileUndo=new List<List<DeckTileChange>>();
    DeckTileTransfer deckTileTransfer;
    // Save failures are rendered after restoring the original layout. The optional
    // callback is used by the Windows smoke test to observe a real I/O failure.
    Action<string> deckTileSaveError;

    static Tile CloneDeckTile(Tile source){
        return new Tile(source.kind,source.label,source.target,source.icon){
            alignment=source.alignment,fontSize=source.fontSize,textColor=source.textColor,
            subtitle=source.subtitle,animateGif=source.animateGif,hideLabels=source.hideLabels,builtInGlyph=source.builtInGlyph};
    }
    DeckTileAddress DeckTileAt(int index){
        EnsureDeckPageIds();
        return new DeckTileAddress(pageIds[index/DeckPageSize],index%DeckPageSize);
    }
    int ResolveDeckTile(DeckTileAddress address){
        if(address.Slot<0||address.Slot>=DeckPageSize)return -1;
        int page=Array.IndexOf(pageIds,address.Page);
        if(page<0||page>=profiles.Length)return -1;
        int index=page*DeckPageSize+address.Slot;
        return index<tiles.Length?index:-1;
    }
    static bool SameDeckTile(Tile a,Tile b){return a.Encode()==b.Encode();}
    bool CommitDeckTileChanges(Tile[] revised,string status,bool recordUndo=true,Action<string> reportError=null){
        if(revised==null||revised.Length!=tiles.Length)return false;
        EnsureDeckPageIds();
        var changes=new List<DeckTileChange>();
        for(int i=0;i<tiles.Length;i++)
            if(!SameDeckTile(tiles[i],revised[i]))changes.Add(new DeckTileChange{
                Address=DeckTileAt(i),Before=CloneDeckTile(tiles[i]),After=CloneDeckTile(revised[i])});
        if(changes.Count==0)return true;
        var previous=tiles;
        tiles=revised;
        try{
            // One file replacement for all changed slots, including source and
            // destination of a cut. Never clear the source before saving.
            PersistDeckLayout();
        }catch(Exception){
            tiles=previous;
            // Avoid showing target paths in the error; they remain local.
            string message="Your original buttons are unchanged. Try freeing disk space or checking folder access, then try again.";
            if(reportError!=null)reportError(message);
            else if(deckTileSaveError!=null)deckTileSaveError(message);
            else OrbitDialog.Show(this,message,"Could not save Deck changes",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return false;
        }
        if(recordUndo){
            deckTileUndo.Add(changes);
            while(deckTileUndo.Count>DeckTileUndoLimit)deckTileUndo.RemoveAt(0);
        }
        InvalidateDeckMedia();
        RefreshWork();
        Notify(status);NotifyDeckAccessibilityChanged();
        return true;
    }
    bool CommitDeckTileReplacement(int index,Tile replacement,string status,Action<string> reportError=null){
        if(index<0||index>=tiles.Length)return false;
        var revised=(Tile[])tiles.Clone();
        revised[index]=CloneDeckTile(replacement);
        return CommitDeckTileChanges(revised,status,true,reportError);
    }
    void ClearDeckTileSessionHistory(){
        deckTileUndo.Clear();deckTileTransfer=null;
    }
    bool CaptureDeckTile(int index,bool cut){
        if(index<0||index>=tiles.Length||tiles[index].kind=="")return false;
        deckTileTransfer=new DeckTileTransfer{Source=DeckTileAt(index),Tile=CloneDeckTile(tiles[index]),Cut=cut};
        Notify(cut?"Button cut — choose another slot":"Button copied — choose a slot");
        return true;
    }
    bool CanPasteDeckTile(){
        if(deckTileTransfer==null)return false;
        if(!deckTileTransfer.Cut)return true;
        int source=ResolveDeckTile(deckTileTransfer.Source);
        return source>=0&&SameDeckTile(tiles[source],deckTileTransfer.Tile);
    }
    string DeckTileTransferHint(){
        if(deckTileTransfer==null)return "Copy or cut a button, then select any slot — even on another page.";
        if(!CanPasteDeckTile())return "The cut source changed. Copy or cut again.";
        if(!deckTileTransfer.Cut)return "Copied button ready to paste on any page.";
        return "Cut button ready to move. The original stays until Paste succeeds.";
    }
    bool PasteDeckTile(int index,bool overwriteConfirmed){
        if(index<0||index>=tiles.Length||!CanPasteDeckTile()){Notify("Copy or cut a button first");return false;}
        var transfer=deckTileTransfer;
        int source=transfer.Cut?ResolveDeckTile(transfer.Source):-1;
        if(transfer.Cut&&source==index){Notify("Choose a different slot");return false;}
        if(tiles[index].kind!=""&&!overwriteConfirmed)return false;
        var revised=(Tile[])tiles.Clone();
        revised[index]=CloneDeckTile(transfer.Tile);
        if(transfer.Cut)revised[source]=new Tile();
        if(!CommitDeckTileChanges(revised,transfer.Cut?"Button moved":"Button pasted"))return false;
        if(transfer.Cut)deckTileTransfer=null;
        return true;
    }
    int FindDeckDuplicateSlot(int index){
        if(index<0||index>=tiles.Length||tiles[index].kind=="")return -1;
        int offset=(index/DeckPageSize)*DeckPageSize,slot=index%DeckPageSize;
        for(int step=1;step<DeckPageSize;step++){
            int target=offset+(slot+step)%DeckPageSize;
            if(tiles[target].kind=="")return target;
        }
        return -1;
    }
    bool DuplicateDeckTile(int index){
        int destination=FindDeckDuplicateSlot(index);
        if(destination<0){Notify("Page full — copy to another page");return false;}
        bool saved=CommitDeckTileReplacement(destination,tiles[index],"Button duplicated");
        return saved;
    }
    bool DeckTileUndoAvailable(){
        if(deckTileUndo.Count==0)return false;
        var changes=deckTileUndo[deckTileUndo.Count-1];
        return changes.All(change=>{
            int index=ResolveDeckTile(change.Address);
            return index>=0&&SameDeckTile(tiles[index],change.After);
        });
    }
    bool UndoDeckTileEdit(){
        if(deckTileUndo.Count==0){Notify("Nothing to undo");return false;}
        if(!DeckTileUndoAvailable()){
            // Never rewind through a missing/changed page or overwrite an
            // unrelated newer change. Stop rather than silently undo older work.
            deckTileUndo.Clear();
            Notify("Layout changed — older undo cleared");
            return false;
        }
        var changes=deckTileUndo[deckTileUndo.Count-1];
        var revised=(Tile[])tiles.Clone();
        foreach(var change in changes)
            revised[ResolveDeckTile(change.Address)]=CloneDeckTile(change.Before);
        if(!CommitDeckTileChanges(revised,"Last button change undone",false))return false;
        deckTileUndo.RemoveAt(deckTileUndo.Count-1);
        return true;
    }
    bool ConfirmDeckTileOverwrite(int index){
        if(tiles[index].kind=="")return true;
        return OrbitDialog.Show(this,"Replace the button in this slot? You can undo the change during this session.",
            "Replace button",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
    void ConfirmAndPasteDeckTile(int index){
        if(!CanPasteDeckTile()){Notify("Copy or cut a button first");return;}
        if(deckTileTransfer.Cut&&deckTileTransfer.Source.Same(DeckTileAt(index))){
            Notify("Choose a different slot");return;
        }
        if(ConfirmDeckTileOverwrite(index))PasteDeckTile(index,true);
    }
    void ConfirmAndClearDeckTile(int index){
        if(tiles[index].kind=="")return;
        if(OrbitDialog.Show(this,"Remove this button? You can undo the change during this session.",
            "Remove button",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
            CommitDeckTileReplacement(index,new Tile(),"Button removed");
    }
    enum DeckTileOperation{Cancel,Edit,Copy,Cut,Paste,Duplicate,Clear,Undo,Presets}

    // A real dialog with regular accessible Windows controls; large buttons
    // work with mouse, touch and keyboard. No context menu long-press needed.
    Form CreateDeckTileMenu(int index,Action<DeckTileOperation> select){
        var area=Screen.FromControl(this).WorkingArea;
        float scale;
        using(var dc=CreateGraphics())scale=Math.Max(1f,Math.Min(2f,dc.DpiX/96f));
        int width=Math.Min((int)Math.Round(540*scale),Math.Max(250,area.Width-36));
        int height=Math.Min((int)Math.Round(460*scale),Math.Max(300,area.Height-88));
        var font=new Font("Segoe UI",11f);
        var f=new Form{Text="Deck button options",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(width,height),BackColor=panel,ForeColor=ink,FormBorderStyle=FormBorderStyle.FixedDialog,
            ShowInTaskbar=false,MaximizeBox=false,MinimizeBox=false,AutoScroll=true,
            AutoScaleMode=AutoScaleMode.None,Font=font};
        int margin=14,gap=8,left=margin,right=width-margin;
        int col=(right-left-gap)/2,top=78,row=Math.Max(40,(height-180)/5);
        bool populated=tiles[index].kind!="";
        f.Controls.Add(new Label{Text="Button "+(index%DeckPageSize+1)+"  /  "+profiles[index/DeckPageSize],
            AutoEllipsis=true,Left=margin,Top=12,Width=width-2*margin,Height=25,ForeColor=gold});
        f.Controls.Add(new Label{Text=populated?tiles[index].label:"Empty slot",AutoEllipsis=true,
            Left=margin,Top=40,Width=width-2*margin,Height=30});
        Action<string,DeckTileOperation,int,int,bool> make=(label,operation,x,y,enabled)=>{
            var b=new Button{Text=label,AccessibleName=label,Left=left+x*(col+gap),Top=top+y*(row+gap),
                Width=col,Height=row,Enabled=enabled,FlatStyle=FlatStyle.Flat,
                BackColor=operation==DeckTileOperation.Edit?gold:line,
                ForeColor=operation==DeckTileOperation.Edit?panel:ink};
            b.Click+=(sender,args)=>{select(operation);f.DialogResult=DialogResult.OK;};
            f.Controls.Add(b);
            if(operation==DeckTileOperation.Edit)f.ActiveControl=b;
            if(operation==DeckTileOperation.Cancel)f.CancelButton=b;
        };
        make(populated?"Edit button":"Add button",DeckTileOperation.Edit,0,0,true);
        make("Copy",DeckTileOperation.Copy,1,0,populated);
        make("Cut",DeckTileOperation.Cut,0,1,populated);
        make("Paste",DeckTileOperation.Paste,1,1,CanPasteDeckTile());
        make("Duplicate",DeckTileOperation.Duplicate,0,2,populated);
        make("Remove button",DeckTileOperation.Clear,1,2,populated);
        make("Undo last edit",DeckTileOperation.Undo,0,3,deckTileUndo.Count>0);
        make("Button presets…",DeckTileOperation.Presets,1,3,true);
        make("Cancel",DeckTileOperation.Cancel,1,4,true);
        var hint=new Label{Text=DeckTileTransferHint(),Left=margin,Top=top+5*(row+gap),Width=width-2*margin,
            Height=48,ForeColor=dim,AutoEllipsis=false};
        f.Controls.Add(hint);
        // Escape closes this dialog without changing anything.
        f.CancelButton.DialogResult=DialogResult.Cancel;
        f.Disposed+=(s,e)=>font.Dispose();
        OrbitChrome.Apply(f,this,BackColor,ink,gold);
        return f;
    }
    void OpenDeckTileMenu(int slot){
        if(!deck||!editing||slot<0||slot>=DeckPageSize||tilePointer||orbitModalDepth!=0)return;
        var address=DeckTileAt(bank*DeckPageSize+slot);
        RunOrbitDialog(()=>{
            int index=ResolveDeckTile(address);
            if(index<0)return;
            DeckTileOperation operation=DeckTileOperation.Cancel;
            using(var f=CreateDeckTileMenu(index,selected=>operation=selected)){
                if(f.ShowDialog(this)!=DialogResult.OK)return;
            }
            index=ResolveDeckTile(address);
            if(index<0)return;
            switch(operation){
                case DeckTileOperation.Edit: EditTile(index);break;
                case DeckTileOperation.Copy: CaptureDeckTile(index,false);break;
                case DeckTileOperation.Cut: CaptureDeckTile(index,true);break;
                case DeckTileOperation.Paste: ConfirmAndPasteDeckTile(index);break;
                case DeckTileOperation.Duplicate: DuplicateDeckTile(index);break;
                case DeckTileOperation.Clear: ConfirmAndClearDeckTile(index);break;
                case DeckTileOperation.Undo: UndoDeckTileEdit();break;
                case DeckTileOperation.Presets: OpenDeckButtonPresets(index);break;
            }
        });
    }
    // Scoped to the edit canvas. The accessibility/navigation handler supplies
    // the focused slot; no system-wide keyboard hooks or generated key presses.
    bool HandleDeckTileClipboardKey(Keys key,int slot){
        if(!deck||!editing||orbitModalDepth!=0||tilePointer||slot<0||slot>=DeckPageSize)return false;
        int index=bank*DeckPageSize+slot;
        switch(key){
            case Keys.Control|Keys.C: if(!CaptureDeckTile(index,false))Notify("Select a filled button");return true;
            case Keys.Control|Keys.X: if(!CaptureDeckTile(index,true))Notify("Select a filled button");return true;
            case Keys.Control|Keys.V: RunOrbitDialog(()=>ConfirmAndPasteDeckTile(index));return true;
            case Keys.Control|Keys.Z: RunOrbitDialog(()=>UndoDeckTileEdit());return true;
        }
        return false;
    }
}
