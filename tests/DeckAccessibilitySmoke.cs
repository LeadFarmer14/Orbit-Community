using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Orbit {
    // Run on the isolated, interactive Windows test desktop only. The selected
    // shortcut targets Orbit itself, whose executor refuses to send external keys.
    static void CheckDeckAccessibility(){
        string folder=Path.Combine(Path.GetTempPath(),"OrbitDeckAccess-"+Guid.NewGuid().ToString("N"));
        using(var form=new Orbit()){
            form.config=Path.Combine(folder,"deck-pages-v4.txt");
            form.checkOrbitUpdates=false;
            form.full=false;form.savedDisplay="";
            form.deck=true;form.bank=0;form.editing=false;
            form.profiles=new[]{"Home","Tools"};
            form.pageIds=new[]{Guid.NewGuid(),Guid.NewGuid()};
            form.tiles=EmptyPage().Concat(EmptyPage()).ToArray();
            form.tiles[0]=new Tile("Keyboard shortcut","Safe key","ControlKey+C");
            form.tiles[2]=new Tile("Clock","Local clock");
            form.tiles[DeckPageSize]=new Tile("Keyboard shortcut","Other safe key","ControlKey+V");
            form.ClientSize=new Size(740,480);
            form.Show();form.Activate();Application.DoEvents();
            form.clock.Stop();
            try{
                Require(form.DeckCanHandleFocusedInput(),"Windows test could not focus the isolated ORBIT window.");
                var root=form.AccessibilityObject;
                var targets=form.DeckAccessibilityTargets();
                Require(targets.Count(t=>t.Key.Kind==DeckAccessKind.Tile)==2,
                    "Blank normal-mode tiles expose fake accessibility actions.");
                Require(root.GetChildCount()>=targets.Count&&root.GetChild(0).Name.Contains("Safe key")&&
                    root.GetChild(0).Role==AccessibleRole.PushButton&&root.GetChild(0).DefaultAction=="Press"&&
                    root.GetChild(1).Role==AccessibleRole.StaticText&&root.GetChild(1).DefaultAction==null&&
                    !string.IsNullOrWhiteSpace(root.GetChild(1).Value),
                    "Deck action/widget accessibility roles, names or value are missing.");
                var targetPoint=form.PointToScreen(new Point(form.Cell(0).Left+6,form.Cell(0).Top+6));
                Require(root.HitTest(targetPoint.X,targetPoint.Y).Name.Contains("Safe key"),
                    "The accessibility hit target does not match the visible cell.");
                // WinForms command preprocessing handles a real native key message
                // without sending keyboard input to a game or launching anything.
                Func<Keys,bool,bool> key=(k,repeat)=>{
                    var msg=Message.Create(form.Handle,0x0100,(IntPtr)(int)(k&Keys.KeyCode),
                        repeat?new IntPtr(1L<<30):IntPtr.Zero);
                    return form.ProcessCmdKey(ref msg,k);
                };
                form.ClearDeckKeyboardFocus();
                var tabMessage=Message.Create(form.Handle,0x0100,(IntPtr)(int)Keys.Tab,IntPtr.Zero);
                Require(form.PreProcessMessage(ref tabMessage)&&form.CurrentDeckKeyboardFocus()!=null&&
                    form.CurrentDeckKeyboardFocus().Key.Slot==0,
                    "Native Tab preprocessing did not select the first actionable tile.");
                Require(root.GetFocused()!=null&&root.GetFocused().Name.Contains("Safe key")&&
                    (root.GetFocused().State&AccessibleStates.Focused)!=0,
                    "The native root did not expose the virtual keyboard-focused button.");
                form.note="before";
                Require(key(Keys.Enter,false)&&form.note.Contains("Focus the target app first"),
                    "Keyboard activation did not use the normal launch safety path.");
                form.note="repeated";
                Require(key(Keys.Enter,true)&&form.note=="repeated","Held Enter repeated the action.");
                Require(key(Keys.Right,false)&&form.CurrentDeckKeyboardFocus().Key.Slot==2,
                    "Arrow navigation failed to skip inert slots.");
                form.note="widget";
                Require(key(Keys.Space,false)&&form.note=="widget","A read-only widget executed an action.");
                Require(key(Keys.Tab,false)&&form.CurrentDeckKeyboardFocus().Key.Kind==DeckAccessKind.Page,
                    "Tab did not navigate from tiles to page controls.");
                Require(key(Keys.Right,false)&&form.CurrentDeckKeyboardFocus().Key.Kind==DeckAccessKind.Page&&
                    form.CurrentDeckKeyboardFocus().Name.Contains("Tools"),"Arrow navigation missed the next visible page.");
                Require(key(Keys.Enter,false)&&form.bank==1,
                    "Keyboard page activation did not use the existing page switch path.");
                form.ShowDeckPage(0);
                var child=root.GetChild(0);
                child.Select(AccessibleSelection.TakeFocus);
                form.note="accessible";
                child.DoDefaultAction();
                Require(form.note.Contains("Focus the target app first"),
                    "The accessible default action did not invoke the same guarded tile action.");
                // Real focus loss must prevent both keyboard and accessible execution.
                using(var unrelated=new Form{Size=new Size(300,200)}){
                    unrelated.Show();unrelated.Activate();Application.DoEvents();
                    Require(!form.DeckCanHandleFocusedInput(),"Unrelated foreground was treated as ORBIT focus.");
                    form.note="other foreground";
                    child.DoDefaultAction();
                    Require(form.note=="other foreground","An inactive Deck executed an accessible action.");
                    unrelated.Close();
                }
                form.Activate();Application.DoEvents();
                Require(form.DeckCanHandleFocusedInput(),"ORBIT could not regain isolated test focus.");
                form.editing=true;
                form.ShowDeckPage(0);
                Require(form.DeckAccessibilityTargets().Count(t=>t.Key.Kind==DeckAccessKind.Tile)==DeckPageSize,
                    "Edit mode did not expose every editable slot.");
                var empty=root.GetChild(1);
                Require(empty.Name.StartsWith("Empty button 2")&&empty.DefaultAction=="Press",
                    "Empty Edit slot is not an accessible Add button.");
                Require(form.DeckAccessibilityTargets().Any(t=>t.Key.Kind==DeckAccessKind.Manage&&
                    t.Name=="Manage Deck pages"&&t.Bounds==form.FooterLayout().Manage),
                    "The accessible footer did not target the actual Page Manager.");
                // Open the real options dialog, invoke Add, then cancel the
                // actual button editor without running a tile action.
                string beforeOpen=File.Exists(form.config)?File.ReadAllText(form.config):null;
                bool opened=false,menuOpened=false;
                using(var closeEditor=new System.Windows.Forms.Timer{Interval=25}){
                    closeEditor.Tick+=(s,e)=>{
                        var views=Application.OpenForms.Cast<Form>().Where(f=>f!=form&&!f.IsDisposed&&f.Visible).ToArray();
                        var options=views.FirstOrDefault(f=>f.Text=="Deck button options");
                        if(options!=null&&!menuOpened){
                            var add=options.Controls.OfType<Button>().Single(b=>b.Text=="Add button");
                            menuOpened=true;add.PerformClick();return;
                        }
                        var dialog=views.FirstOrDefault(f=>f.Name=="DeckButtonEditor");
                        if(dialog==null)return;
                        opened=true;
                        dialog.DialogResult=DialogResult.Cancel;
                        dialog.Close();
                    };
                    form.note="editing";
                    empty.Select(AccessibleSelection.TakeFocus);
                    closeEditor.Start();
                    try{empty.DoDefaultAction();}finally{closeEditor.Stop();}
                }
                string afterOpen=File.Exists(form.config)?File.ReadAllText(form.config):null;
                Require(menuOpened&&opened&&form.tiles[1].kind==""&&form.note=="editing"&&beforeOpen==afterOpen,
                    "Accessible Edit did not open the menu/editor or mutated the canceled tile.");
                // A pointer tap clears the keyboard ring; a drag/press blocks key execution.
                root.GetChild(0).Select(AccessibleSelection.TakeFocus);
                var r=form.Cell(0);
                form.DeckPointerDown(new MouseEventArgs(MouseButtons.Left,1,r.Left+5,r.Top+5,0));
                Require(!form.deckKeyboardFocus.HasValue&&!form.DeckCanHandleFocusedInput(),
                    "Touch/pointer input left virtual focus or allowed key activation during a drag.");
                form.CancelDrag();
                form.editing=false;
                foreach(var width in new[]{740,1280,2560}){
                    form.ClientSize=new Size(width,720);
                    Require(form.DeckAccessibilityTargets().All(t=>form.ClientRectangle.Contains(t.Bounds)),
                        "An accessible virtual control is not on screen at "+width+" pixels.");
                }
                Console.WriteLine("Deck keyboard and virtual MSAA accessibility checks passed.");
            }finally{
                form.Close();
                if(Directory.Exists(folder))Directory.Delete(folder,true);
            }
        }
    }
}
