using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

partial class Orbit {
    static void CheckDeckAppearanceP1(string output=null){
        Require(DeckMediaVirtualKey(MediaStopAction)==0xB2&&!DeckIsWidget(MediaStopAction)&&
            FilterDeckChoices(MediaGroup,"stop").Any(c=>c.Kind==MediaStopAction),"Media Stop vanished or was not routed as a native media action.");
        var tile=new Tile(MediaStopAction,"Stop media"){hideLabels=true,builtInGlyph="stop",subtitle="Keep this label"};
        var clone=Tile.Decode(CloneDeckTile(tile).Encode());
        Require(clone.hideLabels&&clone.builtInGlyph=="stop"&&clone.label==tile.label&&clone.subtitle==tile.subtitle,
            "Icon-only selection changed its accessible label or was not round-tripped.");
        var plain=new Tile(MediaStopAction,"Stop media");
        Require(!Tile.Decode(plain.Encode()).hideLabels&&MeasureTile(new Rectangle(0,0,200,120),tile,false).Title.IsEmpty,
            "Legacy labels disappeared or icon-only tile still reserves title space.");
        var folder=Path.Combine(Path.GetTempPath(),"OrbitDeckAppearance-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try {
            var path=Path.Combine(folder,"synthetic.png");
            using(var graphic=new Bitmap(48,48))graphic.Save(path,ImageFormat.Png);
            Require(ValidDeckEditorImage(path)&&!ValidDeckEditorImage(@"\\invalid\never-connect.png"),
                "Local image selection rejected its fixture or accepted a network path.");
            using(var owner=new Orbit()){
                owner.tiles[0]=tile;
                var restored=ParseDeckBackup(owner.EncodeDeckPages().ToArray(),owner.actions);
                Require(restored!=null&&restored.Tiles[0].hideLabels&&restored.Tiles[0].builtInGlyph=="stop",
                    "Deck backup did not round-trip the new appearance.");
                using(var editor=new DeckButtonEditor(owner,plain,"Home",3,new Size(1280,720),96)){
                    editor.Show();Application.DoEvents();
                    EditorControl<CheckBox>(editor,"DeckShowLabels").Checked=false;
                    using(var select=new Timer{Interval=50}){
                        select.Tick+=(s,e)=>{
                            var picker=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="ORBIT / Built-in icons");
                            if(picker==null)return;
                            select.Stop();
                            var choice=picker.Controls.OfType<FlowLayoutPanel>().SelectMany(p=>p.Controls.OfType<Button>())
                                .FirstOrDefault(b=>b.AccessibleName=="Orbit icon");
                            if(choice==null)picker.Close();else choice.PerformClick();
                        };
                        select.Start();EditorControl<Button>(editor,"DeckBuiltInIcons").PerformClick();select.Stop();
                    }
                    EditorControl<Button>(editor,"DeckSave").PerformClick();
                    Require(editor.Result!=null&&editor.Result.hideLabels&&editor.Result.builtInGlyph=="orbit",
                        "The real icon chooser or labels checkbox did not save the selection.");
                }
                using(var editor=new DeckButtonEditor(owner,tile,"Home",3,new Size(1280,720),96)){
                    editor.Show();Application.DoEvents();
                    var preview=EditorControl<Panel>(editor,"DeckLivePreview");
                    var data=new DataObject();
                    data.SetData(DataFormats.FileDrop,false,new[]{path});
                    typeof(Control).GetMethod("OnDragDrop",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(preview,
                        new object[]{new DragEventArgs(data,0,0,0,DragDropEffects.Copy,DragDropEffects.Copy)});
                    EditorControl<Button>(editor,"DeckSave").PerformClick();
                    Require(editor.Result!=null&&editor.Result.icon==path&&editor.Result.builtInGlyph=="",
                        "The real preview drop handler did not replace the built-in glyph with a local image.");
                }
                if(output!=null)SaveDeckEditorPreview(owner,tile,new Size(1280,720),output,"editor-icon-only.png");
            }
        }finally{Directory.Delete(folder,true);}
        Console.WriteLine("Deck icon-only, glyph gallery, image drop, backup and native media action checks passed.");
    }
}
