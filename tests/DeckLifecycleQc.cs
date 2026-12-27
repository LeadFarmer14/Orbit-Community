using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal static class OrbitDeckLifecycleQc {
    [STAThread] public static int Main(){
        // A copied, isolated test executable is the only app that this smoke
        // launches. It writes one harmless marker beside itself and exits.
        if(Path.GetFileName(Assembly.GetExecutingAssembly().Location).Equals("LifecycleMarker.exe",StringComparison.OrdinalIgnoreCase)){
            File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"app-marker.txt"),"launched"+Environment.NewLine);
            return 0;
        }
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Orbit.CheckDeckButtonLifecycle();
        return 0;
    }
}

partial class Orbit {
    // Used ONLY by the instrumented disposable test copy of Deck.cs.
    // No production binary contains this source or these spies.
    readonly List<Tuple<byte,bool>> qcKeys=new List<Tuple<byte,bool>>();
    readonly List<ProcessStartInfo> qcStarts=new List<ProcessStartInfo>();
    readonly List<string> qcSpooner=new List<string>();
    bool qcOrbitFocused;
    string qcNativeError="";
    string qcSafeApp="",qcSafeScript="";
    void QcKey(byte key,bool up){qcKeys.Add(Tuple.Create(key,up));}
    IntPtr QcForegroundWindow(){return qcOrbitFocused?Handle:IntPtr.Zero;}
    void QcLaunchSpooner(Tile tile){qcSpooner.Add(tile.target);}
    void QcStartProcess(ProcessStartInfo start){
        qcStarts.Add(start);
        if(start.FileName==qcSafeApp||start.FileName==qcSafeScript){
            // Exact synthetic paths only, never URL, third-party app, or
            // user's files. The two fixtures contain no external behavior.
            try{
                using(var process=Process.Start(start)){
                    if(process!=null&&!process.WaitForExit(10000)){process.Kill();qcNativeError="Marker fixture timed out.";}
                    else if(process!=null&&process.ExitCode!=0)qcNativeError="Marker fixture failed.";
                }
            }catch(Exception ex){qcNativeError=ex.Message;}
        }
    }
    void ResetQcDispatch(){qcKeys.Clear();qcStarts.Clear();qcSpooner.Clear();qcOrbitFocused=false;qcNativeError="";}
    static void QCRequire(bool pass,string reason){if(!pass)throw new InvalidOperationException(reason);}
    static T QcControl<T>(Control owner,string name) where T:Control{
        var matches=owner.Controls.Find(name,true);
        QCRequire(matches.Length==1&&matches[0] is T,"Missing or duplicate named editor control "+name);
        return (T)matches[0];
    }
    // Targeted native ColorDialog controls owned by this same CI thread only.
    // No SendKeys, global keyboard input, browser or external app interaction.
    delegate bool QcWindowProbe(IntPtr hwnd,IntPtr arg);
    [DllImport("kernel32.dll",EntryPoint="GetCurrentThreadId")] static extern uint QcGetCurrentThreadId();
    [DllImport("user32.dll",EntryPoint="EnumThreadWindows")] static extern bool QcEnumThreadWindows(uint thread,QcWindowProbe probe,IntPtr arg);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="GetClassName")] static extern int QcGetClassName(IntPtr hwnd,StringBuilder name,int size);
    [DllImport("user32.dll",EntryPoint="GetDlgItem")] static extern IntPtr QcGetDlgItem(IntPtr hwnd,int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessage")] static extern IntPtr QcSendMessage(IntPtr hwnd,uint msg,IntPtr wParam,string text);
    [DllImport("user32.dll",EntryPoint="PostMessage")] static extern bool QcPostMessage(IntPtr hwnd,uint msg,IntPtr wParam,IntPtr lParam);
    static Color QcChooseColor(DeckButtonEditor editor,Panel preview){
        var requested=Color.FromArgb(255,20,187,221);
        bool selected=false;
        using(var timer=new System.Windows.Forms.Timer{Interval=35}){
            var watch=Stopwatch.StartNew();
            timer.Tick+=(s,e)=>{
                QcEnumThreadWindows(QcGetCurrentThreadId(),(window,arg)=>{
                    var name=new StringBuilder(64);
                    QcGetClassName(window,name,name.Capacity);
                    if(name.ToString()!="#32770")return true;
                    // RGB edit IDs belong to the standard Windows ColorDialog.
                    int[] ids={706,707,708};
                    var fields=ids.Select(id=>QcGetDlgItem(window,id)).ToArray();
                    IntPtr ok=QcGetDlgItem(window,1);
                    if(fields.All(p=>p!=IntPtr.Zero)&&ok!=IntPtr.Zero){
                        int[] rgb={requested.R,requested.G,requested.B};
                        for(int i=0;i<3;i++)QcSendMessage(fields[i],0x000C,IntPtr.Zero,rgb[i].ToString(System.Globalization.CultureInfo.InvariantCulture));
                        selected=QcPostMessage(window,0x0111,new IntPtr(1),ok);
                        return false;
                    }
                    // If a Windows build exposes different controls, cancel safely
                    // and fail the test instead of leaving an unattended modal.
                    IntPtr cancel=QcGetDlgItem(window,2);
                    if(watch.ElapsedMilliseconds>2500&&cancel!=IntPtr.Zero){QcPostMessage(window,0x0111,new IntPtr(2),cancel);return false;}
                    return true;
                },IntPtr.Zero);
            };
            timer.Start();
            try{QcControl<Button>(editor,"DeckTextColor").PerformClick();}
            finally{timer.Stop();}
        }
        QCRequire(selected,"Native color picker did not select a color.");
        PumpQc(100);
        // The actual preview draws the title and second label in this color.
        int matching=0;
        using(var bitmap=new Bitmap(preview.Width,preview.Height)){
            preview.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
            for(int y=0;y<bitmap.Height;y++)for(int x=0;x<bitmap.Width;x++){
                Color pixel=bitmap.GetPixel(x,y);
                if(Math.Abs(pixel.R-requested.R)<18&&Math.Abs(pixel.G-requested.G)<18&&Math.Abs(pixel.B-requested.B)<18)matching++;
            }
        }
        QCRequire(matching>3,"Nondefault label color was not visible in the real preview.");
        return requested;
    }
    static void QcCancelBrowse(DeckButtonEditor editor){
        string before=QcControl<TextBox>(editor,"DeckSource").Text;
        bool canceled=false;
        using(var timer=new System.Windows.Forms.Timer{Interval=35}){
            var elapsed=Stopwatch.StartNew();
            timer.Tick+=(s,e)=>{
                QcEnumThreadWindows(QcGetCurrentThreadId(),(window,arg)=>{
                    var name=new StringBuilder(64);QcGetClassName(window,name,name.Capacity);
                    if(name.ToString()!="#32770")return true;
                    IntPtr button=QcGetDlgItem(window,2);
                    if(button!=IntPtr.Zero){canceled=QcPostMessage(window,0x0111,new IntPtr(2),button);return false;}
                    if(elapsed.ElapsedMilliseconds>2500){QcPostMessage(window,0x0010,IntPtr.Zero,IntPtr.Zero);return false;}
                    return true;
                },IntPtr.Zero);
            };
            timer.Start();try{QcControl<Button>(editor,"DeckBrowse").PerformClick();}finally{timer.Stop();}
        }
        QCRequire(canceled&&editor.Visible&&editor.Result==null&&QcControl<TextBox>(editor,"DeckSource").Text==before,
            "Native Browse cancellation changed the setup or saved a button.");
    }
    static void QcRecord(DeckButtonEditor editor,Keys keys){
        QcControl<Button>(editor,"DeckRecordShortcut").PerformClick();
        var method=typeof(DeckButtonEditor).GetMethod("ProcessCmdKey",BindingFlags.Instance|BindingFlags.NonPublic);
        object[] parameters={new Message(),keys};
        QCRequire((bool)method.Invoke(editor,parameters),"Shortcut recording did not consume the chord.");
    }
    static void PumpQc(int milliseconds){
        var timer=Stopwatch.StartNew();
        do{Application.DoEvents();Thread.Sleep(10);}while(timer.ElapsedMilliseconds<milliseconds);
    }
    void QcTap(int index){
        ShowDeckPage(index/DeckPageSize);
        deck=true;editing=false;
        var cell=Cell(index%DeckPageSize);
        var click=new MouseEventArgs(MouseButtons.Left,1,cell.X+cell.Width/2,cell.Y+cell.Height/2,0);
        DeckPointerDown(click);DeckPointerUp(click);
    }
    static int QcMediaKey(DeckChoice choice){
        switch(choice.Id){
            case "play":return 179;case "previous":return 177;case "next":return 176;case "mute":return 173;
            case "down":return 174;case "up":return 175;
            default:if(choice.Kind.IndexOf("stop",StringComparison.OrdinalIgnoreCase)>=0)return 178;
                throw new InvalidOperationException("New media action requires a QC key expectation: "+choice.Id);
        }
    }
    internal static void CheckDeckButtonLifecycle(){
        string folder=Path.Combine(Path.GetTempPath(),"OrbitDeckLifecycle-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try{
            string marker=Path.Combine(folder,"LifecycleMarker.exe"),doc=Path.Combine(folder,"sample.txt"),
                script=Path.Combine(folder,"harmless.cmd"),spooner=Path.Combine(folder,"SpoonerSystems.exe"),
                image=Path.Combine(folder,"test.gif");
            File.Copy(Assembly.GetExecutingAssembly().Location,marker);
            File.WriteAllText(doc,"Unopened synthetic document.");
            File.WriteAllText(script,"@echo off\r\necho executed>>\"%~dp0script-marker.txt\"\r\nexit /b 0\r\n");
            File.WriteAllBytes(spooner,new byte[]{0});
            using(var icon=new Bitmap(20,20)){
                using(var drawing=Graphics.FromImage(icon))drawing.Clear(Color.Teal);
                icon.Save(image,ImageFormat.Gif);
            }
            using(var owner=new Orbit()){
                owner.config=Path.Combine(folder,"deck-pages-v4.txt");
                owner.profiles=new[]{"Home","Second","Target"};
                owner.pageIds=owner.profiles.Select(p=>Guid.NewGuid()).ToArray();
                owner.tiles=owner.profiles.SelectMany(p=>EmptyPage()).ToArray();
                owner.qcSafeApp=marker;owner.qcSafeScript=script;
                owner.bank=0;owner.deck=true;owner.editing=true;owner.ClientSize=new Size(1280,720);
                owner.PersistDeckLayout();
                int slot=0;
                foreach(var choice in deckChoices){
                    QCRequire(slot<owner.tiles.Length,"Not enough fixture slots.");
                    int index=slot++;owner.bank=index/DeckPageSize;
                    string raw="", expected="";
                    switch(choice.Input.ToString()){
                        case "App":raw=marker;break;
                        case "File":raw=doc;break;
                        case "Folder":raw=folder;break;
                        case "Web":raw="127.0.0.1/lifecycle";break;
                        case "Script":raw=script;break;
                        case "Spooner":raw=spooner;break;
                        case "Shortcut":raw="ControlKey+F";break;
                        case "Page":raw=owner.pageIds[2].ToString("N");break;
                    }
                    string error;
                    QCRequire(ValidateEditorInput(choice,raw,out expected,out error),choice.Title+" fixture validation failed: "+error);
                    var before=owner.tiles[index].Encode();
                    using(var editor=new DeckButtonEditor(owner,owner.tiles[index],owner.profiles[owner.bank],index%DeckPageSize+1,
                        new Size(1280,720),96,value=>owner.TryCommitEditorTile(index,value))){
                        editor.Show();Application.DoEvents();
                        var save=QcControl<Button>(editor,"DeckSave");
                        QCRequire(!save.Enabled,"Blank editor enables Save without an action.");
                        var category=QcControl<ComboBox>(editor,"DeckActionCategory");
                        category.SelectedItem=choice.Group;
                        var list=QcControl<ListBox>(editor,"DeckActionList");
                        QCRequire(list.Items.Contains(choice),"Action not present in expected category: "+choice.Title);
                        list.SelectedItem=choice;
                        var source=QcControl<TextBox>(editor,"DeckSource");
                        var label=QcControl<TextBox>(editor,"DeckLabel");
                        var feedback=QcControl<Label>(editor,"DeckFeedback");
                        string input=choice.Input.ToString();
                        bool needsSource=input!="None"&&input!="Preset"&&input!="Page";
                        QCRequire(source.Visible==needsSource,"Wrong setup field for "+choice.Title);
                        if(needsSource){
                            if(choice.Id=="app")QcCancelBrowse(editor);
                            save.PerformClick();
                            QCRequire(editor.Result==null&&editor.Visible&&owner.tiles[index].Encode()==before&&feedback.Text.Length>0,
                                "Incomplete button saved or no guidance for "+choice.Title);
                            if(input=="Shortcut"){
                                QcRecord(editor,Keys.Control|Keys.F);
                                QCRequire(source.ReadOnly&&source.Text.Contains("Ctrl"),"Shortcut was not recorded.");
                            }else{
                                source.Text="not a valid selection";save.PerformClick();
                                QCRequire(editor.Result==null&&owner.tiles[index].Encode()==before,"Invalid input saved for "+choice.Title);
                                if(input=="Web"){
                                    source.Text="https://user:pass@example.test/";
                                    save.PerformClick();
                                    QCRequire(editor.Result==null&&owner.tiles[index].Encode()==before,"Credential URL was saved!");
                                }
                                source.Text=raw;
                            }
                        }else if(input=="Page"){
                            QCRequire(!save.Enabled,"Page button can be saved without a destination.");
                            QcControl<ComboBox>(editor,"DeckPageTarget").SelectedIndex=2;
                        }
                        label.Text="QC "+choice.Id;
                        QcControl<ComboBox>(editor,"DeckLabelPosition").SelectedIndex=2;
                        QcControl<TextBox>(editor,"DeckSecondLabel").Text="TEST";
                        var preview=QcControl<Panel>(editor,"DeckLivePreview");
                        QCRequire(preview.Visible,"Live preview missing for "+choice.Title);
                        Color? chosenColor=null;
                        if(choice.Id=="play"){
                            chosenColor=QcChooseColor(editor,preview);
                            // Real drag/drop handler with a synthetic local GIF.
                            var dropped=new DataObject(DataFormats.FileDrop,new[]{image});
                            var drag=new DragEventArgs(dropped,0,0,0,DragDropEffects.Copy,DragDropEffects.Copy);
                            typeof(Control).GetMethod("OnDragDrop",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(preview,new object[]{drag});
                            QcControl<CheckBox>(editor,"DeckShowLabels").Checked=false;
                            var animate=QcControl<CheckBox>(editor,"DeckAnimateGif");
                            QCRequire(animate.Visible,"GIF animation setting did not appear after dropping an image.");
                            animate.Checked=false;
                            PumpQc(200);
                            using(var render=new Bitmap(preview.Width,preview.Height))preview.DrawToBitmap(render,new Rectangle(Point.Empty,preview.Size));
                        }
                        save.PerformClick();
                        // App icon extraction may defer the real Save until the bounded worker completes.
                        if(input=="App"||input=="Web"){var wait=Stopwatch.StartNew();while(editor.Result==null&&editor.Visible&&wait.ElapsedMilliseconds<11000)PumpQc(20);}
                        QCRequire(editor.Result!=null&&owner.tiles[index].kind==choice.Kind&&owner.tiles[index].target==expected&&
                            owner.tiles[index].label=="QC "+choice.Id&&owner.tiles[index].alignment==TileAlignment.Center&&owner.tiles[index].subtitle=="TEST",
                            "Guided editor did not commit intended action/style: "+choice.Title+" / "+feedback.Text);
                        if(choice.Id=="play")QCRequire(owner.tiles[index].icon==image&&!owner.tiles[index].animateGif&&owner.tiles[index].hideLabels&&
                            chosenColor.HasValue&&owner.tiles[index].textColor==chosenColor.Value.ToArgb(),
                            "Local GIF, still preference, icon-only setting or selected font color failed to persist.");
                    }
                    var committed=owner.tiles[index].Encode();
                    using(var editor=new DeckButtonEditor(owner,owner.tiles[index],owner.profiles[owner.bank],index%DeckPageSize+1,
                        new Size(740,480),96,value=>owner.TryCommitEditorTile(index,value))){
                        editor.Show();Application.DoEvents();
                        QcControl<TextBox>(editor,"DeckLabel").Text="Canceled edit";
                        if(choice.Id=="play"){
                            QcControl<CheckBox>(editor,"DeckShowLabels").Checked=true;
                            QcControl<Button>(editor,"DeckResetColor").PerformClick();
                        }
                        QcControl<Button>(editor,"DeckCancel").PerformClick();
                        QCRequire(editor.Result==null&&owner.tiles[index].Encode()==committed,"Cancel mutated "+choice.Title);
                    }
                    // Actual on-disk parser is exercised after every save.
                    var parsed=ParseDeckBackup(ReadDeckBackup(owner.config),owner.actions);
                    QCRequire(parsed.Tiles[index].Encode()==committed,"Saved button does not round-trip through strict backup parser: "+choice.Title);
                    Console.WriteLine("CREATE / INVALID / SAVE / CANCEL / DISK: "+choice.Title);
                }
                // Restart-style loading with a newly constructed application.
                using(var restarted=new Orbit()){
                    restarted.config=owner.config;restarted.LoadDeckLayout();
                    QCRequire(restarted.pageIds.SequenceEqual(owner.pageIds)&&restarted.tiles.Select(t=>t.Encode()).SequenceEqual(owner.tiles.Select(t=>t.Encode())),
                        "Fresh ORBIT instance lost a created action or appearance.");
                }
                int media=Array.FindIndex(deckChoices,c=>c.Group==MediaGroup);
                string original=owner.tiles[media].Encode();byte[] oldFile=File.ReadAllBytes(owner.config);
                string good=owner.config,blocked=Path.Combine(folder,"blocked");
                File.WriteAllText(blocked,"File, not directory.");
                owner.config=Path.Combine(blocked,"deck-pages-v4.txt");
                using(var editor=new DeckButtonEditor(owner,owner.tiles[media],"Home",media+1,
                    new Size(1280,720),96,value=>owner.TryCommitEditorTile(media,value))){
                    editor.Show();Application.DoEvents();
                    QcControl<TextBox>(editor,"DeckLabel").Text="Must not save";
                    QcControl<Button>(editor,"DeckSave").PerformClick();
                    QCRequire(editor.Visible&&editor.Result==null&&owner.tiles[media].Encode()==original,"Failed Save mutated tile or closed dialog.");
                    QcControl<Button>(editor,"DeckCancel").PerformClick();
                }
                owner.config=good;QCRequire(File.ReadAllBytes(good).SequenceEqual(oldFile),"Failed Save changed persisted layout.");
                Console.WriteLine("REOPEN AND REAL WRITE FAILURE: passed.");

                // Actual click route, instrumented narrowly at external native
                // sinks only. Page/widget actions are unmodified.
                for(int i=0;i<deckChoices.Length;i++){
                    var choice=deckChoices[i];
                    owner.ResetQcDispatch();
                    owner.QcTap(i);
                    if(choice.Group==MediaGroup){
                        byte key=(byte)QcMediaKey(choice);
                        QCRequire(owner.qcKeys.SequenceEqual(new[]{Tuple.Create(key,false),Tuple.Create(key,true)}),
                            "Wrong/duplicate media key dispatch for "+choice.Title);
                    }else if(choice.Input.ToString()=="Shortcut"){
                        QCRequire(owner.qcKeys.SequenceEqual(new[]{Tuple.Create((byte)17,false),Tuple.Create((byte)70,false),
                            Tuple.Create((byte)70,true),Tuple.Create((byte)17,true)}),"Wrong keyboard chord sequence.");
                        owner.ResetQcDispatch();owner.qcOrbitFocused=true;owner.QcTap(i);
                        QCRequire(owner.qcKeys.Count==0,"Shortcut sent to focused ORBIT instead of refusing.");
                    }else if(choice.Kind==SpoonerAction){
                        QCRequire(owner.qcSpooner.Count==1&&owner.qcSpooner[0]==spooner,"Spooner route/target mismatch.");
                    }else if(choice.Group==WidgetsGroup){
                        QCRequire(owner.qcKeys.Count==0&&owner.qcStarts.Count==0&&owner.qcSpooner.Count==0,"Read-only widget executed an external action.");
                        var data=new Data{cpu=37,gpu=64,heat=59,ram=21,up=2,down=10,free=new double[]{100,200}};
                        if(choice.Kind=="Live FPS"){
                            owner.fpsText="N/A";QCRequire(owner.Value(choice.Kind,new Data())=="N/A","Missing FPS not represented as N/A.");
                            owner.fpsText="51 FPS";QCRequire(owner.Value(choice.Kind,data)=="51 FPS","Available FPS does not render the supplied sample.");
                        }
                        string reading=owner.Value(choice.Kind,data);
                        QCRequire(!string.IsNullOrWhiteSpace(reading),"Widget value unavailable despite test model.");
                        if(choice.Kind!="Clock"&&choice.Kind!="Live FPS"){
                            var missing=owner.Value(choice.Kind,new Data());
                            QCRequire(missing=="—"||missing.IndexOf("N/A",StringComparison.OrdinalIgnoreCase)>=0,
                                "Missing widget data represented as numeric or fabricated: "+choice.Kind+" / "+missing);
                        }
                    }else if(choice.Kind=="Next Deck page"||choice.Kind=="Previous Deck page"||choice.Kind=="Go to Deck page"){
                        int initial=i/DeckPageSize,expected=choice.Kind=="Go to Deck page"?2:
                            choice.Kind=="Next Deck page"?(initial+1)%owner.profiles.Length:(initial+owner.profiles.Length-1)%owner.profiles.Length;
                        QCRequire(owner.bank==expected&&owner.qcStarts.Count==0&&owner.qcKeys.Count==0,"Page navigation wrong or external action triggered.");
                    }else{
                        QCRequire(owner.qcStarts.Count==1&&owner.qcStarts[0].FileName==owner.tiles[i].target,
                            "Wrong/duplicate process dispatch for "+choice.Title);
                    }
                    QCRequire(owner.qcNativeError=="","Actual fixture process failed: "+owner.qcNativeError);
                    Console.WriteLine("ACTIVATE: "+choice.Title+" (native sink intercepted except disposable app/script and internal navigation/widgets)");
                }
                var markerWait=Stopwatch.StartNew();
                while((!File.Exists(Path.Combine(folder,"app-marker.txt"))||!File.Exists(Path.Combine(folder,"script-marker.txt")))&&markerWait.ElapsedMilliseconds<10000)PumpQc(50);
                PumpQc(250);
                QCRequire(File.ReadAllLines(Path.Combine(folder,"app-marker.txt")).Length==1&&
                    File.ReadAllLines(Path.Combine(folder,"script-marker.txt")).Length==1,
                    "Isolated app or script did not run exactly once.");
                // Replay real editing lifecycle around the newly-created button.
                owner.ShowDeckPage(0);
                int copyTo=DeckPageSize*2+10,moveTo=copyTo+1;
                QCRequire(owner.CaptureDeckTile(media,false)&&owner.PasteDeckTile(copyTo,false)&&owner.tiles[copyTo].Encode()==original&&
                    !Object.ReferenceEquals(owner.tiles[media],owner.tiles[copyTo]),"Cross-page copy lost style or shared instance.");
                QCRequire(owner.CaptureDeckTile(copyTo,true)&&owner.PasteDeckTile(moveTo,false)&&owner.tiles[copyTo].kind==""&&
                    owner.tiles[moveTo].Encode()==original,"Cross-page cut/paste lifecycle failed.");
                QCRequire(owner.UndoDeckTileEdit()&&owner.tiles[copyTo].Encode()==original&&owner.tiles[moveTo].kind=="","Cut undo did not restore the button.");
                QCRequire(owner.CommitDeckTileReplacement(copyTo,new Tile(),"Cleared for QC")&&owner.tiles[copyTo].kind==""&&
                    owner.UndoDeckTileEdit()&&owner.tiles[copyTo].Encode()==original,"Clear/undo lifecycle failed.");
                Console.WriteLine("COPY / CUT / PASTE / CLEAR / UNDO on newly-created button: passed.");
                var preset=new DeckButtonPreset{Name="QC custom label and color",Tile=CloneDeckTile(owner.tiles[media])};
                QCRequire(owner.WriteButtonPresets(new[]{preset}),"Colored button preset was not saved.");
                var savedPreset=owner.ReadButtonPresets().Single();
                int presetIndex=copyTo+2;
                QCRequire(savedPreset.Tile.Encode()==original&&owner.ApplyButtonPreset(presetIndex,savedPreset,false)&&
                    owner.tiles[presetIndex].Encode()==original&&!Object.ReferenceEquals(owner.tiles[presetIndex],savedPreset.Tile),
                    "Preset lost wording, color, icon or style or reused original instance.");
                owner.bank=presetIndex/DeckPageSize;
                using(var editor=new DeckButtonEditor(owner,owner.tiles[presetIndex],owner.profiles[owner.bank],presetIndex%DeckPageSize+1,
                    new Size(1280,720),96,value=>owner.TryCommitEditorTile(presetIndex,value))){
                    editor.Show();Application.DoEvents();
                    QcControl<CheckBox>(editor,"DeckShowLabels").Checked=true;
                    QcControl<TextBox>(editor,"DeckLabel").Text="New wording";
                    QcControl<Button>(editor,"DeckResetColor").PerformClick();
                    QcControl<Button>(editor,"DeckSave").PerformClick();
                    QCRequire(editor.Result!=null&&owner.tiles[presetIndex].label=="New wording"&&owner.tiles[presetIndex].textColor==null,
                        "Editing an applied preset did not change wording and color.");
                }
                QCRequire(owner.UndoDeckTileEdit()&&owner.tiles[presetIndex].Encode()==original&&owner.ReadButtonPresets().Single().Tile.Encode()==original,
                    "Undo or independent preset storage lost custom wording or font color.");
                Console.WriteLine("CUSTOM WORDING / NATIVE COLOR PICKER / PREVIEW / PRESET / UNDO: passed.");
                // Start via the actual blank tile mouse event, choose Add in
                // the real edit-menu and complete the actual modal editor.
                int menuIndex=owner.tiles.Length-1;
                owner.ShowDeckPage(menuIndex/DeckPageSize);owner.editing=true;
                bool openedMenu=false,openedEditor=false;Exception menuProblem=null;
                using(var timer=new System.Windows.Forms.Timer{Interval=35}){
                    var timeout=Stopwatch.StartNew();
                    timer.Tick+=(s,e)=>{
                        try{
                            var menu=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Deck button options");
                            if(menu!=null&&!openedMenu){
                                openedMenu=true;menu.Controls.OfType<Button>().Single(b=>b.Text=="Add button").PerformClick();return;
                            }
                            var actual=Application.OpenForms.OfType<DeckButtonEditor>().FirstOrDefault();
                            if(actual!=null&&!openedEditor){
                                openedEditor=true;
                                QcControl<ListBox>(actual,"DeckActionList").SelectedItem=deckChoices.Single(c=>c.Kind=="Clock");
                                QcControl<TextBox>(actual,"DeckLabel").Text="Menu created";
                                QcControl<Button>(actual,"DeckSave").PerformClick();return;
                            }
                            if(timeout.ElapsedMilliseconds>5000){
                                menuProblem=new InvalidOperationException("Actual Add menu/editor did not complete.");
                                if(actual!=null)actual.Close();if(menu!=null)menu.Close();
                                timer.Stop();
                            }
                        }catch(Exception ex){
                            menuProblem=ex;
                            foreach(var f in Application.OpenForms.Cast<Form>().Where(f=>f is DeckButtonEditor||f.Text=="Deck button options").ToArray())f.Close();
                            timer.Stop();
                        }
                    };
                    timer.Start();
                    var area=owner.Cell(menuIndex%DeckPageSize);
                    var point=new MouseEventArgs(MouseButtons.Left,1,area.Left+area.Width/2,area.Top+area.Height/2,0);
                    try{owner.OnMouseDown(point);owner.OnMouseUp(point);}
                    finally{timer.Stop();}
                }
                QCRequire(menuProblem==null&&openedMenu&&openedEditor&&owner.tiles[menuIndex].kind=="Clock"&&
                    owner.tiles[menuIndex].label=="Menu created"&&ParseDeckBackup(ReadDeckBackup(owner.config),owner.actions).Tiles[menuIndex].label=="Menu created",
                    "Blank tile → edit menu → guided editor → durable Save failed. "+(menuProblem==null?"":menuProblem.Message));
                Console.WriteLine("ACTUAL BLANK TILE / ADD MENU / GUIDED EDITOR / SAVE: passed.");
                // Synthetic source data and real process fixtures are isolated;
                // do not claim physical touch, OS media, website, actual game,
                // or native common-dialog behavior from this smoke.
            }
        }finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
        Console.WriteLine("Deck lifecycle QC passed.");
    }
}
