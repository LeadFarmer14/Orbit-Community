using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
partial class Orbit{
    static void CheckImportedIconEditor(string output=null){
        string root=Path.Combine(Path.GetTempPath(),"orbit-icon-editor-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{
            string art=Path.Combine(root,"custom.png");
            using(var img=new Bitmap(128,128)){using(var g=Graphics.FromImage(img))g.Clear(Color.Gold);img.Save(art,ImageFormat.Png);}
            string shortcut=Path.Combine(root,"Example.lnk");
            SyntheticIconShortcut(shortcut,Assembly.GetExecutingAssembly().Location,art,null);
            using(var owner=new Orbit()){
                owner.config=Path.Combine(root,"deck-pages-v5.txt");
                var seed=new Tile("Open file or app","Example",shortcut);
                using(var editor=new DeckButtonEditor(owner,seed,"Home",1,new Size(2560,720),96)){
                    editor.Show();Application.DoEvents();
                    typeof(DeckButtonEditor).GetMethod("SelectedPath",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(editor,new object[]{shortcut});
                    var import=EditorControl<Button>(editor,"DeckImportIcon");
                    RequireIcon(import.Visible,"discoverable app icon control");
                    EditorControl<Button>(editor,"DeckSave").PerformClick();
                    var deadline=DateTime.UtcNow.AddSeconds(12);
                    while(!editor.IsDisposed&&editor.Result==null&&DateTime.UtcNow<deadline){Application.DoEvents();Thread.Sleep(20);}
                    RequireIcon(editor.Result!=null&&editor.Result.icon!=art&&File.Exists(editor.Result.icon),"app selection and deferred Save persist managed icon");
                    RequireIcon(editor.Result.target==shortcut,"app target unchanged");
                }
                seed.icon=art;seed.alignment=TileAlignment.Center;seed.subtitle="Custom";seed.hideLabels=true;
                using(var editor=new DeckButtonEditor(owner,seed,"Home",2,new Size(740,480),96)){
                    editor.Show();Application.DoEvents();
                    typeof(DeckButtonEditor).GetMethod("SelectedPath",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(editor,new object[]{shortcut});
                    EditorControl<Button>(editor,"DeckSave").PerformClick();
                    RequireIcon(editor.Result!=null&&editor.Result.icon==art&&editor.Result.alignment==seed.alignment&&editor.Result.subtitle==seed.subtitle&&editor.Result.hideLabels,
                        "compact editor retains custom art and formatting");
                }
                CheckSlowIconEditor(owner,shortcut,art);
                if(output!=null)SaveDeckEditorPreview(owner,seed,new Size(740,480),output,"editor-auto-icon-compact.png");
            }
        }finally{Directory.Delete(root,true);}
        Console.WriteLine("Deck editor app selection/deferred Save and compact custom-art preservation passed.");
    }

    static void CheckSlowIconEditor(Orbit owner,string shortcut,string art){
        var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
        listener.Start();
        string url="http://127.0.0.1:"+((System.Net.IPEndPoint)listener.LocalEndpoint).Port+"/slow";
        var waiting=new ManualResetEvent(false);
        var stop=new ManualResetEvent(false);
        var server=new Thread(()=>{
            try{
                for(int i=0;i<2;i++)using(var conn=listener.AcceptTcpClient()){
                    waiting.Set();stop.WaitOne(14000);stop.Reset();
                }
            }catch(System.Net.Sockets.SocketException){}catch(ObjectDisposedException){}
        });server.IsBackground=true;server.Start();
        try{
            // A slow, explicitly selected local website must not retain an
            // earlier result when the user chooses another action/source.
            using(var editor=new DeckButtonEditor(owner,new Tile("Website","Slow",url),"Home",3,new Size(740,480),96)){
                editor.Show();Application.DoEvents();
                EditorControl<Button>(editor,"DeckImportIcon").PerformClick();
                var start=DateTime.UtcNow;
                while(!waiting.WaitOne(0)&&DateTime.UtcNow-start<TimeSpan.FromSeconds(3)){Application.DoEvents();Thread.Sleep(20);}
                RequireIcon(waiting.WaitOne(0),"slow fixture started");
                EditorControl<ListBox>(editor,"DeckActionList").SelectedItem=deckChoices.Single(c=>c.Input==DeckInput.App);
                typeof(DeckButtonEditor).GetMethod("SelectedPath",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(editor,new object[]{shortcut});
                EditorControl<Button>(editor,"DeckSave").PerformClick();
                var deadline=DateTime.UtcNow.AddSeconds(11);
                while(!editor.IsDisposed&&editor.Result==null&&DateTime.UtcNow<deadline){Application.DoEvents();Thread.Sleep(20);}
                RequireIcon(editor.Result!=null&&editor.Result.target==shortcut&&File.Exists(editor.Result.icon)&&editor.Result.icon!=art,"latest app selection wins after slow website");
                stop.Set();
            }
            waiting.Reset();
            using(var editor=new DeckButtonEditor(owner,new Tile("Website","Slow",url),"Home",4,new Size(740,480),96))
            using(var timer=new System.Windows.Forms.Timer{Interval=25}){
                bool clicked=false,canceled=false;DateTime started=DateTime.UtcNow,cancelAt=DateTime.MaxValue;
                timer.Tick+=(sender,args)=>{
                    if(!clicked){clicked=true;EditorControl<Button>(editor,"DeckImportIcon").PerformClick();return;}
                    if(waiting.WaitOne(0)){
                        canceled=true;cancelAt=DateTime.UtcNow;timer.Stop();EditorControl<Button>(editor,"DeckCancel").PerformClick();return;
                    }
                    if(DateTime.UtcNow-started>TimeSpan.FromSeconds(4)){timer.Stop();editor.Close();}
                };
                timer.Start();var result=editor.ShowDialog(owner);timer.Stop();
                RequireIcon(canceled&&result==DialogResult.Cancel&&editor.Result==null&&!editor.Visible&&DateTime.UtcNow-cancelAt<TimeSpan.FromSeconds(2),"slow website modal Cancel remains responsive");
            }
        }finally{stop.Set();listener.Stop();server.Join(2000);if(!server.IsAlive){waiting.Dispose();stop.Dispose();}}
        Console.WriteLine("Slow website cancellation and latest-selection replacement passed.");
    }}
