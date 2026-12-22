using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Orbit {
    // Deck is owner-drawn. Virtual accessibility targets reuse the visible geometry
    // and the same action paths as pointer input; no hidden controls or global keys.
    enum DeckAccessKind { Tile,Page,Previous,Next,Add,Manage }
    struct DeckAccessKey : IEquatable<DeckAccessKey> {
        internal DeckAccessKind Kind;
        internal Guid Page;
        internal int Slot;
        internal DeckAccessKey(DeckAccessKind kind,Guid page,int slot){Kind=kind;Page=page;Slot=slot;}
        public bool Equals(DeckAccessKey other){return Kind==other.Kind&&Page==other.Page&&Slot==other.Slot;}
        public override bool Equals(object other){return other is DeckAccessKey&&Equals((DeckAccessKey)other);}
        public override int GetHashCode(){return ((int)Kind*397)^Page.GetHashCode()^Slot;}
    }
    sealed class DeckAccessTarget {
        internal DeckAccessKey Key;
        internal Rectangle Bounds;
        internal string Name,Description;
        internal AccessibleRole Role;
        internal bool Action,Selected;
    }
    DeckAccessKey? deckKeyboardFocus;
    bool deckInputActivating;

    void InitializeDeckAccessibility(){
        // Never keep a virtual focus indicator when another application has focus.
        Deactivate+=(s,e)=>ClearDeckKeyboardFocus();
        // Keyboard focus on a native (e.g. update) control is independent.
        if(versionBadge!=null)versionBadge.GotFocus+=(s,e)=>ClearDeckKeyboardFocus();
    }

    bool DeckCanHandleFocusedInput(){
        return deck&&!closing&&!IsDisposed&&IsHandleCreated&&Visible&&WindowState!=FormWindowState.Minimized&&
            ContainsFocus&&GetForegroundWindow()==Handle&&orbitModalDepth==0&&!tilePointer&&!dragging&&!deckInputActivating;
    }
    bool DeckInteractiveTile(Tile tile){
        int action=Array.IndexOf(actions,tile.kind);
        return action>=0&&(action<11||tile.kind==SpoonerAction||IsDeckPageNavigation(tile.kind));
    }
    List<DeckAccessTarget> DeckAccessibilityTargets(){
        var targets=new List<DeckAccessTarget>();
        if(!deck||IsDisposed||profiles.Length==0||bank<0||bank>=profiles.Length)return targets;
        EnsureDeckPageIds();
        if(tiles.Length<(bank+1)*DeckPageSize)return targets;
        var page=pageIds[bank];
        for(int slot=0;slot<DeckPageSize;slot++){
            var t=tiles[bank*DeckPageSize+slot];
            bool empty=t.kind=="";
            if(empty&&!editing)continue; // Blank normal-mode tiles are inert.
            int action=Array.IndexOf(actions,t.kind);
            bool invoke=editing||DeckInteractiveTile(t);
            string name=empty?"Empty button "+(slot+1)+", add button":
                (string.IsNullOrWhiteSpace(t.label)?t.kind:t.label)+", button "+(slot+1);
            if(!empty&&action<0)name+=", unsupported action";
            if(IsDeckPageNavigation(t.kind))name+=", "+DeckNavigationLabel(t);
            targets.Add(new DeckAccessTarget{
                Key=new DeckAccessKey(DeckAccessKind.Tile,page,slot),Bounds=Cell(slot),Name=name,
                Description=editing?"Edit the button; actions are not executed in Edit mode.":
                    action<0?"Unsupported action. Edit to replace it.":IsDeckPageNavigation(t.kind)?DeckNavigationLabel(t):invoke?"Activate "+t.kind:
                    "Read-only live widget: "+t.kind,
                Role=invoke?AccessibleRole.PushButton:AccessibleRole.StaticText,Action=invoke
            });
        }
        AddDeckAccessibilityFooterTargets(targets,FooterLayout());
        return targets;
    }
    void AddDeckAccessibilityFooterTargets(List<DeckAccessTarget> targets,DeckFooter f){
        Action<DeckAccessKind,Guid,Rectangle,string,AccessibleRole,bool> add=(kind,id,bounds,text,role,selected)=>{
            if(bounds.Width<=0||bounds.Height<=0)return;
            targets.Add(new DeckAccessTarget{
                Key=new DeckAccessKey(kind,id,-1),Bounds=bounds,Name=text,Role=role,Action=true,Selected=selected
            });
        };
        if(f.First>0)add(DeckAccessKind.Previous,Guid.Empty,f.Previous,"Previous Deck pages",AccessibleRole.PushButton,false);
        for(int i=0;i<f.Tabs.Length;i++){
            int index=f.First+i;
            add(DeckAccessKind.Page,pageIds[index],f.Tabs[i],profiles[index]+", Deck page",AccessibleRole.PageTab,bank==index);
        }
        if(f.First+f.Visible<profiles.Length)add(DeckAccessKind.Next,Guid.Empty,f.Next,"Next Deck pages",AccessibleRole.PushButton,false);
        if(profiles.Length<DeckPageLimit)add(DeckAccessKind.Add,Guid.Empty,f.Add,"Add Deck page",AccessibleRole.PushButton,false);
        if(editing)add(DeckAccessKind.Manage,pageIds[bank],f.Manage,"Manage Deck pages",AccessibleRole.PushButton,false);
    }
    DeckAccessTarget ResolveDeckAccessibility(DeckAccessKey key){
        return DeckAccessibilityTargets().FirstOrDefault(t=>t.Key.Equals(key));
    }
    DeckAccessTarget CurrentDeckKeyboardFocus(){
        return deckKeyboardFocus.HasValue?ResolveDeckAccessibility(deckKeyboardFocus.Value):null;
    }
    void ClearDeckKeyboardFocus(){
        if(!deckKeyboardFocus.HasValue)return;
        var old=CurrentDeckKeyboardFocus();
        deckKeyboardFocus=null;
        if(old!=null)Invalidate(old.Bounds);
    }
    void NotifyDeckAccessibilityChanged(){
        if(!IsHandleCreated||!deck)return;
        if(deckKeyboardFocus.HasValue&&CurrentDeckKeyboardFocus()==null)deckKeyboardFocus=null;
        AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
    }
    void SetDeckKeyboardFocus(DeckAccessTarget target){
        if(target==null||!DeckCanHandleFocusedInput())return;
        var previous=CurrentDeckKeyboardFocus();
        // Native update-button focus must be released before virtual tile focus.
        // We only move focus within an already-foreground Orbit window.
        if(ActiveControl!=null){ActiveControl=null;Focus();}
        deckKeyboardFocus=target.Key;
        if(previous!=null)Invalidate(previous.Bounds);
        Invalidate(target.Bounds);
        int index=DeckAccessibilityTargets().FindIndex(t=>t.Key.Equals(target.Key));
        if(index>=0)AccessibilityNotifyClients(AccessibleEvents.Focus,index);
    }
    void DrawDeckKeyboardFocus(){
        if(!deckKeyboardFocus.HasValue||!ContainsFocus||GetForegroundWindow()!=Handle||dragging||tilePointer)return;
        var target=CurrentDeckKeyboardFocus();
        if(target==null||!paintClip.IntersectsWith(target.Bounds))return;
        var r=Rectangle.Inflate(target.Bounds,-3,-3);
        if(r.Width>0&&r.Height>0){
            using(var pen=new Pen(ink,2){DashStyle=System.Drawing.Drawing2D.DashStyle.Dash})g.DrawRectangle(pen,r);
        }
    }
    Control DeckNativeTabControl(){
        return Controls.Cast<Control>().FirstOrDefault(c=>c.Visible&&c.Enabled&&c.TabStop&&c.CanFocus);
    }
    bool MoveDeckKeyboardTab(bool backward){
        var list=DeckAccessibilityTargets();
        if(list.Count==0)return false;
        var current=CurrentDeckKeyboardFocus();
        int index=current==null?-1:list.FindIndex(t=>t.Key.Equals(current.Key));
        int next=index<0?(backward?list.Count-1:0):index+(backward?-1:1);
        if(next<0||next>=list.Count){
            var native=DeckNativeTabControl();
            if(native!=null){
                ClearDeckKeyboardFocus();
                native.Focus(); // Always within the active Orbit window.
                return true;
            }
            next=backward?list.Count-1:0;
        }
        SetDeckKeyboardFocus(list[next]);return true;
    }
    static DeckAccessTarget DeckDirectionalTarget(List<DeckAccessTarget> list,DeckAccessTarget current,Keys key){
        if(list.Count==0)return null;
        if(current==null)return list[0];
        int cx=current.Bounds.Left+current.Bounds.Width/2,cy=current.Bounds.Top+current.Bounds.Height/2;
        bool horizontal=key==Keys.Left||key==Keys.Right,negative=key==Keys.Left||key==Keys.Up;
        var candidates=list.Where(t=>!t.Key.Equals(current.Key)).Select(t=>{
            int dx=t.Bounds.Left+t.Bounds.Width/2-cx,dy=t.Bounds.Top+t.Bounds.Height/2-cy;
            int along=horizontal?dx:dy,cross=horizontal?dy:dx;
            // Prefer another control on the same row/column, then nearest
            // reachable control in that direction (including the page strip).
            return new {Target=t,Along=negative?-along:along,Cross=Math.Abs(cross)};
        }).Where(t=>t.Along>0).OrderBy(t=>t.Cross).ThenBy(t=>t.Along);
        return candidates.Select(t=>t.Target).FirstOrDefault();
    }
    bool ActivateDeckAccessibility(DeckAccessKey key){
        if(!DeckCanHandleFocusedInput())return false;
        var target=ResolveDeckAccessibility(key);
        if(target==null||!target.Action)return false;
        deckInputActivating=true;
        try{
            if(key.Kind==DeckAccessKind.Tile){
                int n=bank*DeckPageSize+key.Slot;
                if(editing)OpenDeckTileMenu(key.Slot);
                else if(DeckInteractiveTile(tiles[n]))Execute(tiles[n]);
            }else{
                // Footer geometry and hit handling are shared with pointer input.
                HandleDeckFooter(new Point(target.Bounds.Left+target.Bounds.Width/2,target.Bounds.Top+target.Bounds.Height/2));
            }
        }finally{deckInputActivating=false;}
        if(DeckCanHandleFocusedInput()){
            // If a navigation action selected another page, focus its actual visible tab.
            var next=ResolveDeckAccessibility(key);
            if(key.Kind==DeckAccessKind.Previous||key.Kind==DeckAccessKind.Next||key.Kind==DeckAccessKind.Add)
                next=DeckAccessibilityTargets().FirstOrDefault(t=>t.Key.Kind==DeckAccessKind.Page&&t.Selected);
            if(next!=null)SetDeckKeyboardFocus(next);
        }
        return true;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        if(!DeckCanHandleFocusedInput())return base.ProcessCmdKey(ref msg,keyData);
        var focused=CurrentDeckKeyboardFocus();
        if(focused!=null&&focused.Key.Kind==DeckAccessKind.Tile&&
            HandleDeckTileClipboardKey(keyData,focused.Key.Slot))return true;
        if(keyData==Keys.Tab||keyData==(Keys.Shift|Keys.Tab)){
            if(MoveDeckKeyboardTab(keyData!=Keys.Tab))return true;
        }
        Keys key=keyData&Keys.KeyCode;
        if(keyData==key&&(key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down)){
            // Native controls retain their ordinary arrow behavior.
            if(ActiveControl!=null&&ActiveControl.Focused&&!deckKeyboardFocus.HasValue)return base.ProcessCmdKey(ref msg,keyData);
            var direction=DeckDirectionalTarget(DeckAccessibilityTargets(),CurrentDeckKeyboardFocus(),key);
            if(direction!=null){SetDeckKeyboardFocus(direction);return true;}
            if(deckKeyboardFocus.HasValue)return true;
        }
        if(keyData==key&&(key==Keys.Enter||key==Keys.Space)){
            var target=CurrentDeckKeyboardFocus();
            if(target!=null){
                // A held key must not relaunch or toggle an action repeatedly.
                bool repeated=(msg.LParam.ToInt64()&(1L<<30))!=0;
                if(!repeated)ActivateDeckAccessibility(target.Key);
                return true;
            }
        }
        return base.ProcessCmdKey(ref msg,keyData);
    }

    protected override AccessibleObject CreateAccessibilityInstance(){return new DeckAccessibleRoot(this);}
    sealed class DeckAccessibleRoot : Control.ControlAccessibleObject {
        readonly Orbit orbit;
        internal DeckAccessibleRoot(Orbit owner):base(owner){orbit=owner;}
        List<DeckAccessTarget> Targets(){return orbit.DeckAccessibilityTargets();}
        Control[] NativeChildren(){
            return orbit.Controls.Cast<Control>().Where(c=>c.Visible&&!c.IsDisposed).ToArray();
        }
        public override int GetChildCount(){return orbit.deck?Targets().Count+NativeChildren().Length:base.GetChildCount();}
        public override AccessibleObject GetChild(int index){
            if(!orbit.deck)return base.GetChild(index);
            var targets=Targets();
            if(index>=0&&index<targets.Count)return new DeckAccessibleChild(this,orbit,targets[index].Key);
            var native=NativeChildren();
            index-=targets.Count;
            return index>=0&&index<native.Length?native[index].AccessibilityObject:null;
        }
        public override AccessibleObject GetFocused(){
            var target=orbit.CurrentDeckKeyboardFocus();
            if(target!=null&&orbit.DeckCanHandleFocusedInput())return new DeckAccessibleChild(this,orbit,target.Key);
            return base.GetFocused();
        }
        public override AccessibleObject HitTest(int x,int y){
            if(orbit.deck&&orbit.IsHandleCreated){
                var p=orbit.PointToClient(new Point(x,y));
                var target=Targets().FirstOrDefault(t=>t.Bounds.Contains(p));
                if(target!=null)return new DeckAccessibleChild(this,orbit,target.Key);
            }
            return base.HitTest(x,y);
        }
    }
    sealed class DeckAccessibleChild : AccessibleObject {
        readonly DeckAccessibleRoot parent;
        readonly Orbit orbit;
        readonly DeckAccessKey key;
        internal DeckAccessibleChild(DeckAccessibleRoot parent,Orbit orbit,DeckAccessKey key){
            this.parent=parent;this.orbit=orbit;this.key=key;
        }
        DeckAccessTarget Target(){return orbit.ResolveDeckAccessibility(key);}
        public override string Name{get{var target=Target();return target==null?"":target.Name;}set{}}
        public override string Description{get{var target=Target();return target==null?"":target.Description;}}
        public override string Value{get{
            var target=Target();
            if(target==null||key.Kind!=DeckAccessKind.Tile||target.Role!=AccessibleRole.StaticText)return null;
            return orbit.Value(orbit.tiles[orbit.bank*DeckPageSize+key.Slot].kind,orbit.d);
        }set{}}
        public override string DefaultAction{get{
            var target=Target();return target==null||!target.Action?null:key.Kind==DeckAccessKind.Page?"Select":"Press";
        }}
        public override AccessibleRole Role{get{var target=Target();return target==null?AccessibleRole.None:target.Role;}}
        public override Rectangle Bounds{get{
            var target=Target();
            return target==null||!orbit.IsHandleCreated?Rectangle.Empty:orbit.RectangleToScreen(target.Bounds);
        }}
        public override AccessibleStates State{get{
            var target=Target();
            if(target==null||!orbit.Visible||orbit.WindowState==FormWindowState.Minimized)return AccessibleStates.Invisible|AccessibleStates.Unavailable;
            var state=AccessibleStates.Focusable;
            if(target.Role==AccessibleRole.PageTab)state|=AccessibleStates.Selectable;
            if(target.Selected)state|=AccessibleStates.Selected;
            if(orbit.deckKeyboardFocus.HasValue&&orbit.deckKeyboardFocus.Value.Equals(key)&&orbit.DeckCanHandleFocusedInput())
                state|=AccessibleStates.Focused;
            return state;
        }}
        public override AccessibleObject Parent{get{return parent;}}
        public override int GetChildCount(){return 0;}
        public override void DoDefaultAction(){orbit.ActivateDeckAccessibility(key);}
        public override void Select(AccessibleSelection flags){
            if((flags&(AccessibleSelection.TakeFocus|AccessibleSelection.TakeSelection))!=0)
                orbit.SetDeckKeyboardFocus(Target());
        }
        public override AccessibleObject Navigate(AccessibleNavigation nav){
            var list=orbit.DeckAccessibilityTargets();
            int index=list.FindIndex(t=>t.Key.Equals(key));
            if(nav==AccessibleNavigation.Next||nav==AccessibleNavigation.Previous){
                if(index<0)return null;
                return parent.GetChild(index+(nav==AccessibleNavigation.Next?1:-1));
            }
            Keys keyData=nav==AccessibleNavigation.Left?Keys.Left:nav==AccessibleNavigation.Right?Keys.Right:
                nav==AccessibleNavigation.Up?Keys.Up:nav==AccessibleNavigation.Down?Keys.Down:Keys.None;
            if(keyData==Keys.None)return null;
            var target=DeckDirectionalTarget(list,Target(),keyData);
            return target==null?null:new DeckAccessibleChild(parent,orbit,target.Key);
        }
    }
}
