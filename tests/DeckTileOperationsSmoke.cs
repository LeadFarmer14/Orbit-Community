using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Text;

partial class Orbit {
    static void CheckDeckTileOperations(){
        string directory=Path.Combine(Path.GetTempPath(),"OrbitTileOperations-"+Guid.NewGuid().ToString("N"));
        try{
            Directory.CreateDirectory(directory);
            using(var form=new Orbit()){
                form.config=Path.Combine(directory,"deck-pages-v4.txt");
                var idA=Guid.NewGuid();var idB=Guid.NewGuid();
                form.profiles=new[]{"Home","Gaming"};form.pageIds=new[]{idA,idB};
                form.tiles=EmptyPage().Concat(EmptyPage()).ToArray();form.bank=0;form.deck=true;form.editing=true;
                var original=new Tile("Website","Sample","https://example.invalid","synthetic.gif"){
                    alignment=TileAlignment.Center,subtitle="Example",fontSize=20,
                    textColor=Color.PaleTurquoise.ToArgb(),animateGif=false};
                var other=new Tile("Clock","Timer");
                form.tiles[0]=original;form.tiles[DeckPageSize+1]=other;
                form.PersistDeckLayout();
                string[] initial=File.ReadAllLines(form.config);
                // Actual WinForms mouse events open the regular touch-friendly
                // menu, then a native Copy button, not the action's website.
                foreach(var size in new[]{new Size(740,480),new Size(1280,720),new Size(2560,720)}){
                    form.ClientSize=size;
                    using(var menu=form.CreateDeckTileMenu(0,_=>{})){
                        var buttons=menu.Controls.OfType<Button>().ToArray();
                        Require(buttons.Length==8&&buttons.All(b=>b.Width>=90&&b.Height>=40)&&
                            buttons.Select(b=>b.AccessibleName).Distinct().Count()==9&&
                            buttons.Any(b=>b.Text=="Edit button"),"Edit menu is not touch/keyboard friendly.");
                        Require(buttons.All(b=>b.Right<=menu.ClientSize.Width),"Edit menu controls overflow horizontally.");
                    }
                }
                bool sawMenu=false;
                using(var timer=new Timer{Interval=40}){
                    timer.Tick+=(s,e)=>{
                        Form menu=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Deck button options");
                        if(menu==null)return;
                        sawMenu=true;timer.Stop();
                        menu.Controls.OfType<Button>().Single(b=>b.Text=="Copy").PerformClick();
                    };
                    timer.Start();
                    var r=form.Cell(0);
                    var p=new Point(r.Left+r.Width/2,r.Top+r.Height/2);
                    form.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0));
                    form.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0));
                    timer.Stop();
                }
                Require(sawMenu&&form.CanPasteDeckTile()&&File.ReadAllLines(form.config).SequenceEqual(initial),
                    "Edit tap/Copy did not display the menu or unexpectedly changed the layout.");
                form.ShowDeckPage(1);
                // Real keyboard handler scopes the clipboard to Deck edit.
                Require(form.HandleDeckTileClipboardKey(Keys.Control|Keys.V,0),"Edit Paste shortcut was not handled.");
                Require(form.tiles[DeckPageSize].Encode()==original.Encode()&&
                    !ReferenceEquals(form.tiles[DeckPageSize],original),"Cross-page Paste lost complete tile appearance or shared state.");
                // Editing an independent copy must leave original untouched.
                var revised=CloneDeckTile(form.tiles[DeckPageSize]);revised.label="Renamed copy";revised.subtitle="Changed";
                Require(form.CommitDeckTileReplacement(DeckPageSize,revised,"Changed")&&form.tiles[0].Encode()==original.Encode(),
                    "Changing the copied button affected its original.");
                Require(form.UndoDeckTileEdit()&&form.tiles[DeckPageSize].Encode()==original.Encode(),"Undo of edit failed.");
                Require(form.UndoDeckTileEdit()&&form.tiles[DeckPageSize].kind=="","Undo of Paste failed.");
                // Overwrite No is a real native modal, not an implicit replace.
                string[] beforeOverwrite=File.ReadAllLines(form.config);
                bool sawPrompt=false;
                using(var timer=new Timer{Interval=40}){
                    timer.Tick+=(s,e)=>{if(TilePromptSmoke.Cancel("Replace button")){sawPrompt=true;timer.Stop();}};
                    timer.Start();form.ConfirmAndPasteDeckTile(DeckPageSize+1);timer.Stop();
                }
                Require(sawPrompt&&form.tiles[DeckPageSize+1].Encode()==other.Encode()&&
                    File.ReadAllLines(form.config).SequenceEqual(beforeOverwrite),"Overwrite confirmation No changed the destination.");
                // Atomic cut across pages, then undo. Clipboard references the
                // stable page identity rather than the current page index.
                form.ShowDeckPage(0);
                Require(form.HandleDeckTileClipboardKey(Keys.Control|Keys.X,0)&&form.tiles[0].Encode()==original.Encode(),
                    "Cut removed the source before Paste.");
                Require(!form.PasteDeckTile(DeckPageSize+1,false)&&form.tiles[0].Encode()==original.Encode(),
                    "Unconfirmed occupied Paste moved its source.");
                Require(form.PasteDeckTile(DeckPageSize+1,true)&&form.tiles[0].kind==""&&
                    form.tiles[DeckPageSize+1].Encode()==original.Encode()&&!form.CanPasteDeckTile(),
                    "Confirmed cross-page Cut/Paste lost data or retained a consumed cut.");
                Require(form.UndoDeckTileEdit()&&form.tiles[0].Encode()==original.Encode()&&
                    form.tiles[DeckPageSize+1].Encode()==other.Encode(),"Undo of multi-page move lost either source or destination.");
                // Stale cut source is invalid after an independent edit.
                Require(form.CaptureDeckTile(0,true),"Could not cut source for stale check.");
                var changed=CloneDeckTile(form.tiles[0]);changed.label="Changed source";
                Require(form.CommitDeckTileReplacement(0,changed,"Changed")&&!form.CanPasteDeckTile()&&
                    !form.PasteDeckTile(DeckPageSize,true),"Stale cut pasted or removed a newer edit.");
                Require(form.UndoDeckTileEdit(),"Failed to undo source change.");
                form.deckTileTransfer=null;
                Require(form.DuplicateDeckTile(0)&&form.tiles[1].Encode()==original.Encode()&&
                    !ReferenceEquals(form.tiles[0],form.tiles[1]),"Duplicate did not clone all fields independently.");
                Require(form.UndoDeckTileEdit()&&form.tiles[1].kind=="","Duplicate Undo did not restore an empty destination.");
                // A forced real filesystem failure must restore both slots
                // and keep a cut outstanding, with prior disk state untouched.
                string savedConfig=form.config;
                string[] saved=File.ReadAllLines(savedConfig);
                string obstacle=Path.Combine(directory,"not-a-directory");
                File.WriteAllText(obstacle,"test fixture");
                form.config=Path.Combine(obstacle,"deck-pages-v4.txt");
                string error=null;form.deckTileSaveError=message=>error=message;
                Require(form.CaptureDeckTile(0,true)&&!form.PasteDeckTile(DeckPageSize+1,true)&&error!=null&&
                    form.tiles[0].Encode()==original.Encode()&&form.tiles[DeckPageSize+1].Encode()==other.Encode()&&
                    form.CanPasteDeckTile()&&File.ReadAllLines(savedConfig).SequenceEqual(saved),
                    "Failed I/O changed a cut source/destination, clipboard or existing persisted layout.");
                form.config=savedConfig;form.deckTileSaveError=null;
                // Fill a page and make sure Duplicate never overwrites.
                var oldTiles=form.tiles;
                form.tiles=(Tile[])form.tiles.Clone();
                for(int i=0;i<DeckPageSize;i++)form.tiles[i]=new Tile("Clock","Filled "+i);
                Require(!form.DuplicateDeckTile(0)&&form.tiles.Take(DeckPageSize).All(t=>t.kind=="Clock"),
                    "Duplicate overwrote a slot on a full page.");
                form.tiles=oldTiles;form.ClearDeckTileSessionHistory();
                // Page reorder keeps matching GUIDs and all fields.
                Require(form.CommitDeckTileReplacement(0,new Tile(),"Cleared"),"Could not clear tile.");
                form.profiles=new[]{"Gaming","Home"};form.pageIds=new[]{idB,idA};
                form.tiles=form.tiles.Skip(DeckPageSize).Concat(form.tiles.Take(DeckPageSize)).ToArray();
                form.PersistDeckLayout();
                Require(form.UndoDeckTileEdit()&&form.tiles[DeckPageSize].Encode()==original.Encode(),
                    "Undo used page order instead of stable identity.");
                Require(form.CommitDeckTileReplacement(DeckPageSize,new Tile(),"Cleared"),"Could not set deleted-page test.");
                form.profiles=new[]{"Gaming"};form.pageIds=new[]{idB};
                form.tiles=form.tiles.Take(DeckPageSize).ToArray();form.bank=0;
                form.PersistDeckLayout();
                Require(!form.UndoDeckTileEdit()&&form.tiles.Length==DeckPageSize&&form.pageIds[0]==idB,
                    "Undo restored or accessed a deleted page.");
                form.editing=false;
                Require(!form.HandleDeckTileClipboardKey(Keys.Control|Keys.C,0)&&
                    !form.HandleDeckTileClipboardKey(Keys.Control|Keys.V,0),"Normal Deck mode captured editing shortcuts.");
                form.editing=true;form.deck=false;
                Require(!form.HandleDeckTileClipboardKey(Keys.Control|Keys.Z,0),"Dashboard captured editing shortcuts.");
                form.ReadDeckPages(File.ReadAllLines(form.config));
                Require(form.pageIds.SequenceEqual(new[]{idB})&&form.tiles[1].Encode()==other.Encode(),
                    "Final persisted page and stable ID were not preserved.");
                form.ClearDeckTileSessionHistory();
                Require(form.deckTileUndo.Count==0&&form.deckTileTransfer==null,"Reset/import hook left stale editing history.");
            }
        }finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}
    }
    static class TilePromptSmoke {
        delegate bool WindowProbe(IntPtr hwnd,IntPtr unused);
        [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread,WindowProbe probe,IntPtr unused);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int length);
        [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr hwnd,int id);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wParam,IntPtr lParam);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        internal static bool Cancel(string caption){return Choose(caption,7);}
        internal static bool Accept(string caption){return Choose(caption,6);}
        static bool Choose(string caption,int id){
            bool saw=false;
            EnumThreadWindows(GetCurrentThreadId(),(hwnd,p)=>{
                var text=new StringBuilder(128);GetWindowText(hwnd,text,text.Capacity);
                if(text.ToString()!=caption)return true;
                var no=GetDlgItem(hwnd,id);
                if(no==IntPtr.Zero)return true;
                saw=true;PostMessage(hwnd,0x0111,new IntPtr(id),no);return false;
            },IntPtr.Zero);
            return saw;
        }
    }
}
