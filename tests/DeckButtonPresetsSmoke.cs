using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Orbit {
    static void CheckButtonPresets(){
        string folder=Path.Combine(Path.GetTempPath(),"OrbitButtonPresets-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try{
            using(var form=new Orbit()){
                form.config=Path.Combine(folder,"deck-pages-v4.txt");
                form.profiles=new[]{"Home"};form.pageIds=new[]{Guid.NewGuid()};form.tiles=EmptyPage();form.deck=true;form.editing=true;
                string icon=Path.Combine(folder,"fixture.png");
                using(var bmp=new Bitmap(16,16))bmp.Save(icon,System.Drawing.Imaging.ImageFormat.Png);
                var tile=new Tile("Website","Example","https://example.invalid",icon){
                    subtitle="Private local",alignment=TileAlignment.Center,fontSize=20,textColor=Color.Teal.ToArgb(),animateGif=false};
                form.tiles[0]=tile;form.PersistDeckLayout();
                bool saved=false,renamed=false;
                using(var dialog=form.CreateButtonPresetDialog(0,form.ReadButtonPresets())){
                    dialog.Show();Application.DoEvents();
                    var name=dialog.Controls.OfType<TextBox>().Single();
                    var list=dialog.Controls.OfType<ListBox>().Single();
                    name.Text="My preset";
                    dialog.Controls.OfType<Button>().Single(b=>b.Text=="Save current button").PerformClick();
                    saved=form.ReadButtonPresets().Count==1;
                    list.SelectedIndex=list.Items.Count-1;
                    name.Text="Renamed";
                    using(var timer=new Timer{Interval=50}){
                        timer.Tick+=(s,e)=>{if(TilePromptSmoke.Accept("Rename saved preset"))timer.Stop();};
                        timer.Start();dialog.Controls.OfType<Button>().Single(b=>b.Text=="Rename saved preset").PerformClick();
                    }
                    renamed=form.ReadButtonPresets().Single().Name=="Renamed";
                    dialog.Close();
                }
                Require(saved&&renamed&&form.ReadButtonPresets().Single().Tile.Encode()==tile.Encode(),"Save/rename preset UI lost data.");
                var preset=form.ReadButtonPresets().Single();
                Require(!form.ApplyButtonPreset(0,preset,false)&&form.tiles[0].Encode()==tile.Encode(),"Unconfirmed preset overwrite succeeded.");
                Require(form.ApplyButtonPreset(1,preset,false)&&form.tiles[1].Encode()==tile.Encode()&&
                    !ReferenceEquals(form.tiles[1],preset.Tile),"Preset apply did not clone complete tile.");
                var changed=CloneDeckTile(form.tiles[1]);changed.label="Changed";
                Require(form.CommitDeckTileReplacement(1,changed,"Changed")&&form.ReadButtonPresets().Single().Tile.Encode()==tile.Encode(),
                    "Changing applied button altered saved preset.");
                Require(form.UndoDeckTileEdit()&&form.UndoDeckTileEdit()&&form.tiles[1].kind=="","Preset apply not undoable.");
                var bad=new DeckButtonPreset{Name="Missing",Tile=new Tile("Open file or app","Missing",Path.Combine(folder,"nonexistent.exe"))};
                Require(!form.ApplyButtonPreset(1,bad,true)&&form.tiles[1].kind=="","Unavailable target was used.");
                string[] prior=File.ReadAllLines(form.ButtonPresetPath());
                string obstacle=Path.Combine(folder,"not-a-directory");File.WriteAllText(obstacle,"fixture");
                string config=form.config;form.config=Path.Combine(obstacle,"layout.txt");
                Require(!form.WriteButtonPresets(new[]{preset})&&!form.ApplyButtonPreset(1,preset,true,message=>{})&&form.tiles[1].kind=="",
                    "Write failure mutated library or tile.");
                form.config=config;
                Require(prior.SequenceEqual(File.ReadAllLines(form.ButtonPresetPath())),"Failed preset write changed prior data.");
                string corrupt=File.ReadAllText(form.ButtonPresetPath())+"invalid record";
                File.WriteAllText(form.ButtonPresetPath(),corrupt);
                bool rejected=false;try{form.ReadButtonPresets();}catch{rejected=true;}
                Require(rejected&&File.ReadAllText(form.ButtonPresetPath())==corrupt,"Invalid library was silently overwritten.");
                File.WriteAllLines(form.ButtonPresetPath(),prior);
                Require(form.BuiltInDeckButtonPresets().All(p=>form.PresetTargetAvailable(p.Tile)),"Built-in contains unavailable target.");
                using(var dialog=form.CreateButtonPresetDialog(1,form.ReadButtonPresets())){
                    dialog.Show();Application.DoEvents();
                    var list=dialog.Controls.OfType<ListBox>().Single();list.SelectedIndex=list.Items.Count-1;
                    dialog.Controls.OfType<Button>().Single(b=>b.Text=="Apply preset").PerformClick();
                    Require(form.tiles[1].Encode()==tile.Encode(),"Apply preset UI failed.");
                }
                using(var dialog=form.CreateButtonPresetDialog(1,form.ReadButtonPresets())){
                    dialog.Show();Application.DoEvents();
                    var list=dialog.Controls.OfType<ListBox>().Single();list.SelectedIndex=0;
                    bool canceled=false;
                    using(var timer=new Timer{Interval=50}){
                        timer.Tick+=(s,e)=>{if(TilePromptSmoke.Cancel("Replace button")){canceled=true;timer.Stop();}};
                        timer.Start();dialog.Controls.OfType<Button>().Single(b=>b.Text=="Apply preset").PerformClick();
                    }
                    Require(canceled&&form.tiles[1].Encode()==tile.Encode(),"Cancel occupied preset replace changed tile.");
                    dialog.Close();
                }
            }
            using(var restarted=new Orbit()){
                restarted.config=Path.Combine(folder,"deck-pages-v4.txt");restarted.ReadDeckPages(File.ReadAllLines(restarted.config));
                Require(restarted.ReadButtonPresets().Single().Name=="Renamed"&&restarted.tiles[1].kind=="Website","Preset or applied tile missing after restart.");
                using(var dialog=restarted.CreateButtonPresetDialog(1,restarted.ReadButtonPresets())){
                    dialog.Show();Application.DoEvents();
                    var list=dialog.Controls.OfType<ListBox>().Single();list.SelectedIndex=list.Items.Count-1;
                    bool canceled=false;
                    using(var timer=new Timer{Interval=50}){
                        timer.Tick+=(s,e)=>{if(TilePromptSmoke.Cancel("Delete saved preset")){canceled=true;timer.Stop();}};
                        timer.Start();dialog.Controls.OfType<Button>().Single(b=>b.Text=="Delete saved preset").PerformClick();
                    }
                    Require(canceled&&restarted.ReadButtonPresets().Count==1,"Cancel deleted saved preset.");
                    using(var timer=new Timer{Interval=50}){
                        timer.Tick+=(s,e)=>{if(TilePromptSmoke.Accept("Delete saved preset"))timer.Stop();};
                        timer.Start();dialog.Controls.OfType<Button>().Single(b=>b.Text=="Delete saved preset").PerformClick();
                    }
                    dialog.Close();
                }
                Require(restarted.ReadButtonPresets().Count==0&&
                    restarted.tiles[1].kind=="Website"&&File.Exists(restarted.tiles[1].icon),"Deleting preset changed applied tile or artwork.");
            }
        }finally{Directory.Delete(folder,true);}
    }
}
