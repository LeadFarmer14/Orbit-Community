using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Orbit {
    // Integration coverage: real persistence, modern page IDs/selection,
    // shortcut pruning, editor undo invalidation and the native confirmation.
    static void CheckDeckRecoveryIntegration(){
        string directory=Path.Combine(Path.GetTempPath(),"Orbit-RecoveryIntegration-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try{
            using(var control=new Orbit()){
                control.config=Path.Combine(directory,"deck-pages-v4.txt");
                control.profiles=new[]{"Home","Old selected page".Substring(0,12)};
                control.pageIds=new[]{Guid.NewGuid(),Guid.NewGuid()};
                control.tiles=EmptyPage().Concat(EmptyPage()).ToArray();
                control.bank=1;
                control.PersistDeckLayout();
                Require(control.CommitDeckTileReplacement(0,new Tile("Clock","Prior clock"),"Test undo history")&&
                    control.CaptureDeckTile(0,true)&&control.deckTileUndo.Count==1,
                    "Could not create a disposable layout and undo/clipboard fixture.");
                string oldTarget=control.DirectDeckHotkeyTarget(1);
                control.hotkeyBindings[oldTarget]=new OrbitChord(OrbitModCtrl|OrbitModShift,Keys.D8);
                control.hotkeyBindings["dashboard"]=new OrbitChord(OrbitModCtrl|OrbitModShift,Keys.D9);
                File.WriteAllLines(control.OrbitHotkeyFile,control.EncodeOrbitHotkeys(control.hotkeyBindings));
                control.PersistDeckSelection();
                var oldPage=control.pageIds[1];
                byte[] before=File.ReadAllBytes(control.config),beforeKeys=File.ReadAllBytes(control.OrbitHotkeyFile);
                string selection=File.ReadAllText(control.SelectionFile);
                var draft=new DeckBackupLayout{Names=new[]{"Restored"},Ids=new[]{Guid.NewGuid()},Tiles=EmptyPage()};
                // The link stays inert; it is never tapped or opened by recovery.
                draft.Tiles[0]=new Tile("Website","Unopened example","https://example.test/restore");

                bool askedForRecovery=false,clickedNo=false;
                using(var no=new System.Windows.Forms.Timer{Interval=30}){
                    no.Tick+=(s,e)=>{clickedNo|=SyntheticUpdatePrompt.Choose("Review Deck backup",7);};
                    no.Start();
                    try{
                        Require(!control.ReviewAndCommitDeckBackup(control,draft,()=>{askedForRecovery=true;return true;}),
                            "Cancel accepted a backup replacement.");
                    }finally{no.Stop();}
                }
                Require(clickedNo&&!askedForRecovery&&File.ReadAllBytes(control.config).SequenceEqual(before),
                    "The actual restore dialog cancellation wrote to the Deck or asked to save a recovery copy.");
                using(var locked=new FileStream(control.config,FileMode.Open,FileAccess.Read,FileShare.None)){
                    Require(!control.CommitDeckBackup(draft),"Restore claimed success despite a locked layout.");
                }
                Require(File.ReadAllBytes(control.config).SequenceEqual(before)&&File.ReadAllBytes(control.OrbitHotkeyFile).SequenceEqual(beforeKeys)&&
                    File.ReadAllText(control.SelectionFile)==selection&&control.bank==1&&control.pageIds[1]==oldPage&&
                    control.tiles[0].label=="Prior clock"&&control.deckTileUndo.Count==1&&control.deckTileTransfer!=null&&
                    control.hotkeyBindings.ContainsKey(oldTarget),
                    "Failed restore lost prior layout, selected page, hotkeys, undo or clipboard.");
                Require(control.CommitDeckBackup(draft)&&control.bank==0&&control.pageIds[0]==draft.Ids[0]&&
                    control.deckTileUndo.Count==0&&control.deckTileTransfer==null&&
                    !control.hotkeyBindings.ContainsKey(oldTarget)&&control.hotkeyBindings.ContainsKey("dashboard"),
                    "Successful restore did not clear obsolete page bindings and tile session history.");
                using(var reopened=new Orbit()){
                    reopened.config=control.config;
                    reopened.LoadDeckLayout();
                    reopened.RestoreDeckSelection();
                    var shortcuts=reopened.ReadOrbitHotkeys(File.ReadLines(reopened.OrbitHotkeyFile));
                    Require(reopened.bank==0&&reopened.pageIds.SequenceEqual(draft.Ids)&&
                        reopened.tiles[0].Encode()==draft.Tiles[0].Encode()&&
                        shortcuts.Count==1&&shortcuts.ContainsKey("dashboard")&&File.Exists(control.config+".bak"),
                        "A fresh ORBIT instance did not restore the persisted layout, selection, surviving shortcut or recovery file.");
                }
            }
        }finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}
        Console.WriteLine("Native backup cancellation, locked-file rollback and restored Deck reopen checks passed.");
    }
}
