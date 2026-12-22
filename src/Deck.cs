using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using System.Collections.Generic;

partial class Orbit {
 bool deck,editing;
 int pressed=-1,bank;
 string note="";
 DateTime until;
 string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbitCommunity","deck-pages-v4.txt");
 enum TileAlignment { Bottom,Top,Center }
 class Tile {
 public string kind,label,target,icon,subtitle="";
 public TileAlignment alignment=TileAlignment.Bottom;
 public int fontSize;
 public int? textColor;
 public bool animateGif=true;
 public Tile(string k="",string l="",string t="",string i=""){kind=k;label=l;target=t;icon=i;}
 public string Encode(){
 var style=((int)alignment).ToString(System.Globalization.CultureInfo.InvariantCulture);
 var size=fontSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
 var color=textColor.HasValue?textColor.Value.ToString("X8",System.Globalization.CultureInfo.InvariantCulture):"";
 return string.Join("|",new[]{kind,label,target,icon,style,size,color,subtitle,animateGif?"1":"0"}.Select(x=>Convert.ToBase64String(Encoding.UTF8.GetBytes(x))));}
 public static Tile Decode(string line){
 var fields=line.Split('|');
 if(fields.Length!=4&&fields.Length!=8&&fields.Length!=9)throw new InvalidDataException("Invalid button data.");
 var a=fields.Select(x=>Encoding.UTF8.GetString(Convert.FromBase64String(x))).ToArray();
 var t=new Tile(a[0],a[1],a[2],a[3]);
 if(a.Length>=8){
  int n;
  if(int.TryParse(a[4],out n)&&n>=0&&n<=2)t.alignment=(TileAlignment)n;
  if(int.TryParse(a[5],out n)&&n>=9&&n<=40)t.fontSize=n;
  if(int.TryParse(a[6],System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture,out n))
      t.textColor=n|unchecked((int)0xff000000);
  t.subtitle=a[7].Length<=26?a[7]:a[7].Substring(0,26);
  t.animateGif=a.Length<9||a[8]!="0";
 }
 return t;}
 }
 Tile[] tiles=EmptyPage();
 string[] actions={"Play / pause","Previous track","Next track","Mute","Volume down","Volume up","Open file or app","Open folder","Website","Run script","Keyboard shortcut","CPU load","GPU load","GPU temperature","Memory used","Live FPS","Clock","First drive free","Second drive free","Download speed","Upload speed",SpoonerAction};
 string[] glyphs={"\uE768","\uE892","\uE893","\uE74F","\uE993","\uE995","\uE8A7","\uE8B7","\uE774","\uE756","\uE765"};
 void InitDeck(){
 for(int i=0;i<6;i++)tiles[i]=new Tile(actions[i],actions[i]);
 try{LoadDeckLayout();}catch{
  config+=".recovery";
  try{if(File.Exists(config))ReadDeckPages(File.ReadAllLines(config));}catch{config+=".new";}
  MessageBox.Show("Could not load the original button layout. It has been preserved separately.");
 }

 MouseCaptureChanged+=(s,e)=>{if(!Capture&&tilePointer)CancelDrag();};
 Deactivate+=(s,e)=>CancelDrag();
 Resize+=(s,e)=>CancelDrag();
 Disposed+=(s,e)=>slideTimer.Dispose();
 slideTimer.Tick+=(s,e)=>AdvanceSlide();
 MouseDown+=(s,e)=>DeckPointerDown(e);
 MouseMove+=(s,e)=>DeckPointerMove(e);
 MouseUp+=(s,e)=>DeckPointerUp(e);
 }
 bool tilePointer,dragMoved;
 int dragOver=-1;
 Point downPoint;
 bool BeyondDragThreshold(Point point){
 var drag=SystemInformation.DragSize;
 return Math.Abs(point.X-downPoint.X)*2>drag.Width||Math.Abs(point.Y-downPoint.Y)*2>drag.Height;
 }
 void InvalidateSlot(int slot){if(deck&&slot>=0)Invalidate(Cell(slot));}
 void DeckPointerDown(MouseEventArgs e){
 downPoint=e.Location;dragMoved=false;
 int hit=deck?Hit(e.Location):-1;
 tilePointer=hit>=0;
 int previous=pressed;dragOver=-1;
 pressed=tilePointer&&(CanEditTile(e.Button)||tiles[bank*DeckPageSize+hit].kind!="")?hit:-1;
 InvalidateSlot(previous);InvalidateSlot(pressed);
 }
 readonly Timer slideTimer=new Timer{Interval=15};
 readonly Stopwatch slideClock=new Stopwatch();
 readonly Rectangle[] slideFrom=new Rectangle[DeckPageSize];
 Point pointer;
 bool dragging;
 int DragTarget(Point p){
    var bounds=Rectangle.Union(Cell(0),Cell(DeckPageSize-1));
    if(!bounds.Contains(p))return -1;
    for(int i=0;i<DeckPageSize;i++){
        var r=Cell(i);r.Inflate(TileGap/2,TileGap/2);
        if(r.Contains(p))return i;
    }
    return -1;
 }
 // An empty destination preserves the surrounding layout. Occupied slots insert in reading order.
 int Destination(int i,int from,int to){
    if(to<0)return i;
    if(i==from)return to;
    if(tiles[bank*DeckPageSize+to].kind=="")return i==to?from:i;
    if(from<to&&i>from&&i<=to)return i-1;
    if(to<from&&i>=to&&i<from)return i+1;
    return i;
 }
 Rectangle PreviewCell(int i){
    if(!dragging)return Cell(i);
    var end=Cell(Destination(i,pressed,dragOver));
    if(!slideTimer.Enabled)return end;
    double remaining=Math.Pow(Math.Max(0,1-slideClock.ElapsedMilliseconds/155.0),3);
    end.Offset((int)Math.Round((slideFrom[i].X-end.X)*remaining),
               (int)Math.Round((slideFrom[i].Y-end.Y)*remaining));
    return end;
 }
 void RepaintGrid(){
    Invalidate(Rectangle.Union(Cell(0),Cell(DeckPageSize-1)));
 }
 void AdvanceSlide(){
    if(slideClock.ElapsedMilliseconds>=155)slideTimer.Stop();
    RepaintGrid();
 }
 void CancelDrag(){
    if(!tilePointer)return;
    slideTimer.Stop();dragging=false;tilePointer=false;dragMoved=false;
    pressed=dragOver=-1;downPoint=new Point(-1,HeaderBottom);
    RepaintGrid();
 }
 void DeckPointerMove(MouseEventArgs e){
    if(!tilePointer||pressed<0||e.Button==MouseButtons.None)return;
    dragMoved|=BeyondDragThreshold(e.Location);
    if(!editing||!dragMoved||e.Button!=MouseButtons.Left||tiles[bank*DeckPageSize+pressed].kind=="")return;
    pointer=e.Location;
    int target=DragTarget(pointer);
    if(target!=dragOver){
        for(int i=0;i<DeckPageSize;i++)slideFrom[i]=PreviewCell(i);
        dragOver=target;slideClock.Restart();slideTimer.Start();
    }
    dragging=true;RepaintGrid();
 }
 void DeckPointerUp(MouseEventArgs e){
 bool wasDragging=dragging;
 slideTimer.Stop();dragging=false;
 if(wasDragging)RepaintGrid();
 int start=pressed,previous=dragOver;pressed=-1;dragOver=-1;
 bool fromTile=tilePointer,moved=dragMoved||BeyondDragThreshold(e.Location);
 tilePointer=false;dragMoved=false;
 InvalidateSlot(start);InvalidateSlot(previous);
 if(fromTile){
   if(!deck||start<0)return;
   int end=wasDragging?DragTarget(e.Location):Hit(e.Location);if(end<0)return;
   int n=bank*DeckPageSize+start,m=bank*DeckPageSize+end;
   if(n!=m){
     if(editing&&moved&&e.Button==MouseButtons.Left&&tiles[n].kind!="")MoveDeckTile(start,end);
     return;
   }
   if(moved)return;
   if(CanEditTile(e.Button))RunOrbitDialog(()=>EditTile(n));
   else if(e.Button==MouseButtons.Left&&tiles[n].kind!="")Execute(tiles[n]);
   return;
 }
 if(e.Y<HeaderBottom&&downPoint.Y<HeaderBottom){HandleHeaderClick(e.Location);return;}
 if(deck&&downPoint.Y>=H-FooterHeight)HandleDeckFooter(e.Location);
 }
 void MoveDeckTile(int from,int to){
    int offset=bank*DeckPageSize;
    var revised=(Tile[])tiles.Clone();
    for(int i=0;i<DeckPageSize;i++)revised[offset+Destination(i,from,to)]=tiles[offset+i];
    var old=tiles;tiles=revised;
    if(!SaveDeck("Button moved")){tiles=old;RefreshWork();Invalidate();}
 }
 protected override void WndProc(ref Message m){
 if(m.Msg==0x0312&&HandleOrbitHotkey(m.WParam.ToInt32()))return;
 if(m.Msg==0x21&&deck&&!editing){m.Result=(IntPtr)3;return;}
 base.WndProc(ref m);
 ObserveFullscreenShellMessage(m.Msg);}
 bool CanEditTile(MouseButtons button){return editing||button==MouseButtons.Right;}
 void PersistDeckLayout(){
 Directory.CreateDirectory(Path.GetDirectoryName(config));string tmp=config+".tmp";File.WriteAllLines(tmp,EncodeDeckPages());
 if(File.Exists(config))File.Replace(tmp,config,config+".bak");else File.Move(tmp,config);
 }
 bool SaveDeck(string message="Layout saved"){
 InvalidateDeckMedia();RefreshWork();
 try{PersistDeckLayout();Notify(message);return true;}
 catch(Exception ex){MessageBox.Show(this,ex.Message,"Could not save layout");return false;}}
 void Notify(string msg){note=msg;until=DateTime.Now.AddSeconds(3);Invalidate();}

 static readonly int[] deckColumnOptions={4,6,8,12};
 bool deckGridMode;
 int deckGridWidth,deckGridHeight,deckGridColumns;
 int Columns {get{
 if(deckGridMode==deck&&deckGridWidth==W&&deckGridHeight==H&&deckGridColumns>0)return deckGridColumns;
 int best=6;double score=double.MaxValue;
 int width=Math.Max(1,W-2*UiMargin),height=Math.Max(1,H-HeaderBottom-FooterHeight);
 foreach(int cols in deckColumnOptions){
  int rows=DeckPageSize/cols;
  double w=(width-(cols-1)*TileGap)/(double)cols,h=(height-(rows-1)*TileGap)/(double)rows;
  if(w<60||h<48)continue;
  double mismatch=Math.Abs(Math.Log((w/h)/1.4));
  if(mismatch<score){score=mismatch;best=cols;}
 }
 deckGridMode=deck;deckGridWidth=W;deckGridHeight=H;deckGridColumns=best;return best;
 }}
 int TileGap{get{return W>=1440?12:8;}}
 Rectangle Cell(int i){
 int cols=Columns,rows=DeckPageSize/cols,margin=UiMargin,gap=TileGap;
 int width=Math.Max(cols,W-2*margin-(cols-1)*gap);
 int height=Math.Max(rows,H-HeaderBottom-FooterHeight-(rows-1)*gap);
 int col=i%cols,row=i/cols;
 return new Rectangle(margin+col*gap+width*col/cols,HeaderBottom+row*gap+height*row/rows,
  width*(col+1)/cols-width*col/cols,height*(row+1)/rows-height*row/rows);}
 int Hit(Point p){for(int i=0;i<DeckPageSize;i++)if(Cell(i).Contains(p))return i;return -1;}
 string Value(string kind,Data data){
 switch(kind){
 case "CPU load":return N(data.cpu,"%");case "GPU load":return N(data.gpu,"%");
 case "GPU temperature":return N(data.heat," °C");case "Memory used":return N(data.ram," GB",1);
 case "Live FPS":return fpsText;case "Clock":return DateTime.Now.ToString("HH:mm:ss");
 case "First drive free":return N(data.free[0]," GB");case "Second drive free":return N(data.free[1]," GB");
 case "Download speed":return N(data.down," Mbps",1);case "Upload speed":return N(data.up," Mbps",1);
 default:return "";}}
 sealed class TileLayout {
 internal Rectangle Art,Title,Second;
 internal int Size;
 }
 static TileLayout MeasureTile(Rectangle rect,Tile tile,bool empty){
 var inside=rect;inside.Inflate(-Math.Min(8,rect.Width/12),-Math.Min(7,rect.Height/12));
 int wanted=tile.fontSize==0?Math.Max(12,Math.Min(22,rect.Height/7)):tile.fontSize;
 bool second=!empty&&tile.subtitle.Length!=0;
 int maxBand=inside.Height/(second?3:2);
 int size=Math.Max(9,Math.Min(wanted,Math.Min(inside.Width/3,maxBand-4)));
 int band=Math.Min(maxBand,size+5);
 var result=new TileLayout{Art=inside,Size=size};
 if(empty||tile.alignment==TileAlignment.Bottom){
   result.Title=new Rectangle(inside.X,inside.Bottom-band,inside.Width,band);
   result.Art.Height-=band;
   if(second){
    result.Second=new Rectangle(inside.X,inside.Y,inside.Width,band);
    result.Art.Y+=band;result.Art.Height-=band;
   }
 }else if(tile.alignment==TileAlignment.Top){
   result.Title=new Rectangle(inside.X,inside.Y,inside.Width,band);
   result.Art.Y+=band;result.Art.Height-=band;
   if(second){
    result.Second=new Rectangle(inside.X,inside.Bottom-band,inside.Width,band);
    result.Art.Height-=band;
   }
 }else{
   result.Title=new Rectangle(inside.X,inside.Y+(inside.Height-band)/2,inside.Width,band);
   // Use the same art frame as Bottom. Paint the centered text over it without taking space.
   result.Art.Height-=band;
   if(second){
    result.Second=new Rectangle(inside.X,inside.Bottom-band,inside.Width,band);
    result.Art.Y+=band;result.Art.Height-=band;
   }
 }
 return result;
 }
 static Rectangle ContainImage(Rectangle bounds,Size art){
 if(bounds.IsEmpty||bounds.Width<=0||bounds.Height<=0||art.Width<=0||art.Height<=0)return Rectangle.Empty;
 double scale=Math.Min(bounds.Width/(double)art.Width,bounds.Height/(double)art.Height);
 int width=Math.Max(1,(int)Math.Round(art.Width*scale)),height=Math.Max(1,(int)Math.Round(art.Height*scale));
 return new Rectangle(bounds.X+(bounds.Width-width)/2,bounds.Y+(bounds.Height-height)/2,width,height);}
 void DrawDeck(){
    if(dragging){
        var gap=Cell(dragOver<0?pressed:dragOver);
        Box(gap.X,gap.Y,gap.Width,gap.Height,Color.FromArgb(45,gold));
        using(var pen=new Pen(gold,2))g.DrawRectangle(pen,gap.X+1,gap.Y+1,gap.Width-2,gap.Height-2);
    }
    for(int i=0;i<DeckPageSize;i++){
        if(dragging&&i==pressed)continue;
        var r=PreviewCell(i);
        if(paintClip.IntersectsWith(r))DrawDeckTile(i,r,false);
    }
    if(dragging){
        var r=Cell(pressed);
        r.Offset(pointer.X-downPoint.X,pointer.Y-downPoint.Y);
        var state=g.Save();
        g.SetClip(Rectangle.Union(Cell(0),Cell(DeckPageSize-1)),System.Drawing.Drawing2D.CombineMode.Intersect);
        Box(r.X+4,r.Y+5,r.Width,r.Height,Color.FromArgb(125,Color.Black));
        DrawDeckTile(pressed,r,true);
        g.Restore(state);
    }
    DrawDeckFooter();
 }
 void DrawDeckTile(int i,Rectangle r,bool lifted){
 var t=tiles[bank*DeckPageSize+i];int index=Array.IndexOf(actions,t.kind);
 Box(r.X,r.Y,r.Width,r.Height,(pressed==i||lifted)?gold:editing?Color.FromArgb(125,gold):line);
 Box(r.X+1,r.Y+1,r.Width-2,r.Height-2,pressed==i?C("222839"):panel);
 if(index<0&&!editing)return;
 var bounds=MeasureTile(r,t,index<0);
 if(index<0)Center("+",bounds.Art,Math.Min(34,bounds.Art.Height),dim);
 else if(index>=11&&t.kind!=SpoonerAction)Center(Value(t.kind,d),bounds.Art,Math.Max(10,Math.Min(38,Math.Min(r.Width/6,bounds.Art.Height/2))),gold);
 else{
   var im=FindDeckArt(t);
   if(im!=null){
     var fit=ContainImage(bounds.Art,im.Size);
     if(!fit.IsEmpty)g.DrawImage(im,fit);
   }else{
     int size=Math.Max(9,Math.Min(128,Math.Min(bounds.Art.Height,bounds.Art.Width)*8/10));string key="glyph_"+size;
     Font font;
     if(!fonts.TryGetValue(key,out font))fonts[key]=font=new Font("Segoe MDL2 Assets",size,GraphicsUnit.Pixel);
     TextRenderer.DrawText(g,t.kind==SpoonerAction?"\uE8A7":glyphs[index],font,bounds.Art,gold,alignment);
   }
 }
 Color labelColor=index<0?dim:t.textColor.HasValue?Color.FromArgb(t.textColor.Value):ink;
 if(index>=0&&t.alignment==TileAlignment.Center){
   var shadow=bounds.Title;shadow.Offset(1,1);
   Center(t.label,shadow,bounds.Size,Color.FromArgb(12,15,22));
 }
 Center(index<0?"Add button":t.label,bounds.Title,bounds.Size,labelColor);
 if(!bounds.Second.IsEmpty)Center(t.subtitle,bounds.Second,bounds.Size,labelColor);
 }
 [DllImport("user32.dll")]static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 void Key(byte k,bool up){keybd_event(k,0,(uint)((up?2:0)+(k>=0xAD&&k<=0xB3?1:0)),UIntPtr.Zero);}
 void Execute(Tile t){
 try{if(t.kind==SpoonerAction){LaunchSpooner(t);return;}
 int i=Array.IndexOf(actions,t.kind);if(i<0||i>=11)return;
 if(i<6){byte k=new byte[]{179,177,176,173,174,175}[i];Key(k,false);Key(k,true);}
 else if(i==10){if(GetForegroundWindow()==Handle){Notify("Focus the target app first, then tap the shortcut");return;}
 var keys=t.target.Split('+').Select(x=>(byte)(Keys)Enum.Parse(typeof(Keys),x)).ToArray();
 foreach(var k in keys)Key(k,false);foreach(var k in keys.Reverse())Key(k,true);}
 else if(i==9){
 if(!File.Exists(t.target))throw new FileNotFoundException(t.target);
 string ext=Path.GetExtension(t.target).ToLowerInvariant();
 if(ext==".ps1")Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),"-NoProfile -File \""+t.target+"\""){WorkingDirectory=Path.GetDirectoryName(t.target),UseShellExecute=false});
 else if(ext==".bat"||ext==".cmd")Process.Start(new ProcessStartInfo(t.target){WorkingDirectory=Path.GetDirectoryName(t.target),UseShellExecute=true});
 else throw new Exception("Choose a PowerShell, BAT or CMD file.");}
 else{
 if(i==8){
 Uri address;
 if(!Uri.TryCreate(t.target,UriKind.Absolute,out address)||(address.Scheme!="http"&&address.Scheme!="https"))
 throw new InvalidOperationException("Choose an HTTP or HTTPS address.");
 }
 else if(i==6&&!File.Exists(t.target)||i==7&&!Directory.Exists(t.target))
 throw new IOException("The selected file or folder is no longer available.");
 Process.Start(new ProcessStartInfo(t.target){UseShellExecute=true});
 }
 Notify(t.label);}
 catch(Exception ex){
 int slot=Array.IndexOf(tiles,t);
 if(slot>=0&&MessageBox.Show(this,"This button could not run. Edit it to choose a new file, folder or action?\n\n"+ex.Message,"Button unavailable",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
     RunOrbitDialog(()=>EditTile(slot));
 else if(slot<0)MessageBox.Show(this,ex.Message,"Button unavailable");
 }}

 void EditTile(int n){
 Tile old=tiles[n];
 using(var f=new Form{Icon=this.Icon,Text="ORBIT   /   "+profiles[bank]+"   /   Button "+(n%24+1),BackColor=panel,ForeColor=ink,ClientSize=new Size(940,550),AutoScroll=true,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent,Font=new Font("Segoe UI",16)}){
 Action<string,int,int> label=(text,x,y)=>f.Controls.Add(new Label{Text=text,Left=x,Top=y,Width=850,Height=36,ForeColor=gold});
 Func<string,int,int,int,Button> button=(text,x,y,w)=>{var b=new Button{Text=text,Left=x,Top=y,Width=w,Height=58,BackColor=line,ForeColor=ink,FlatStyle=FlatStyle.Flat};f.Controls.Add(b);return b;};
 label("Action or widget",28,12);
 var type=new ComboBox{Left=30,Top=52,Width=877,DropDownStyle=ComboBoxStyle.DropDownList,MaxDropDownItems=8,IntegralHeight=false,DropDownHeight=290};type.Items.AddRange(actions);f.Controls.Add(type);
 label("Button label",28,102);
 var name=new TextBox{Left=30,Top=142,Width=877,Text=old.label,MaxLength=26};f.Controls.Add(name);
 label("Target",28,192);
 var targetBox=new TextBox{Left=30,Top=234,Width=662,Text=old.target};f.Controls.Add(targetBox);
 var browse=button("Browse",712,224,195);
 var pic=button("Choose icon",30,300,245);
 var reset=button("Default icon",290,300,217);string icon=old.icon;
 var styling=new Tile{alignment=old.alignment,fontSize=old.fontSize,textColor=old.textColor,subtitle=old.subtitle,animateGif=old.animateGif};
 var detect=button("Detect",523,300,148);
 var download=button("Official download",686,300,221);
 var hint=new Label{Left=28,Top=375,Width=884,Height=76,ForeColor=dim,Font=new Font("Segoe UI",13)};f.Controls.Add(hint);
 var clear=button("Clear button",30,464,202);var appearance=button("Appearance…",247,464,221);
 appearance.Click+=(s,e)=>EditAppearance(f,styling);var cancel=button("Cancel",490,464,185);var save=button("Save",693,464,214);save.BackColor=gold;save.ForeColor=panel;
 cancel.DialogResult=DialogResult.Cancel;f.CancelButton=cancel;
 Action detectSpooner=()=>{
 var found=FindSpooner().ToArray();
 var preferred=PreferredSpoonerCopy(found);
 if(preferred!=null){targetBox.Text=preferred;hint.Text="Found a Spooner Systems copy. Verify the path, then Save.";}
 else hint.Text=found.Length>1?"Multiple copies found without a clear newest version. Browse to the one you want.":"Not detected. Browse to your copy or use Official download.";
 };
 Action sync=()=>{int i=type.SelectedIndex;bool spooner=type.Text==SpoonerAction;
 targetBox.Enabled=spooner||i>=6&&i<=10;targetBox.ReadOnly=i==10;
 browse.Enabled=spooner||i==6||i==7||i==9;pic.Enabled=reset.Enabled=spooner||i<11;
 detect.Visible=download.Visible=spooner;
 pic.Text=icon==""?"Choose icon":"Change icon";
 hint.Text=spooner?"Select SpoonerSystems.exe from the official extracted package, then Save.":i>=11?"Live display widget. Its value updates every second.":i==10?"Tap Target and press the shortcut on your keyboard. It goes to the focused app.":i==9?"Select a trusted .ps1, .cmd or .bat file. Tapping the button runs it immediately with your current permissions.":i==8?"Enter the full address starting with https:// or http://.":"Choose a label and an optional image or animated GIF.";};
 type.SelectedIndex=Math.Max(0,Array.IndexOf(actions,old.kind));sync();
 if(type.Text==SpoonerAction&&targetBox.Text.Length==0)detectSpooner();
 type.SelectedIndexChanged+=(s,e)=>{targetBox.Clear();if(old.label==""||actions.Contains(name.Text))name.Text=type.Text;sync();if(type.Text==SpoonerAction)detectSpooner();};
 detect.Click+=(s,e)=>detectSpooner();
 download.Click+=(s,e)=>{try{OpenSpoonerDownload();}catch{hint.Text="Could not open the official download page. See the link in the README.";}};
 targetBox.KeyDown+=(s,e)=>{if(type.SelectedIndex!=10)return;e.SuppressKeyPress=true;
 if(e.KeyCode==Keys.ControlKey||e.KeyCode==Keys.ShiftKey||e.KeyCode==Keys.Menu)return;
 targetBox.Text=(e.Control?"ControlKey+":"")+(e.Alt?"Menu+":"")+(e.Shift?"ShiftKey+":"")+e.KeyCode;};
 browse.Click+=(s,e)=>{int i=type.SelectedIndex;if(i==7){using(var b=new FolderBrowserDialog()){if(b.ShowDialog(f)==DialogResult.OK)targetBox.Text=b.SelectedPath;}}
 else using(var b=new OpenFileDialog{Filter=type.Text==SpoonerAction?"Spooner Systems|SpoonerSystems.exe":i==9?"Scripts|*.ps1;*.cmd;*.bat":"Apps and shortcuts|*.exe;*.lnk|All files|*.*",DereferenceLinks=false}){if(b.ShowDialog(f)==DialogResult.OK)targetBox.Text=b.FileName;}
 if(type.Text!=SpoonerAction&&targetBox.Text!=""&&(name.Text==""||actions.Contains(name.Text)))name.Text=Path.GetFileNameWithoutExtension(targetBox.Text);};
 pic.Click+=(s,e)=>{using(var b=new OpenFileDialog{Filter="Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif"})if(b.ShowDialog(f)==DialogResult.OK){icon=b.FileName;sync();}};
 reset.Click+=(s,e)=>{icon="";sync();};
 clear.Enabled=old.kind!="";clear.Click+=(s,e)=>{if(MessageBox.Show(f,"Remove this button from your deck?","Clear button",MessageBoxButtons.YesNo)==DialogResult.Yes){tiles[n]=new Tile();SaveDeck();f.Close();}};
 save.Click+=(s,e)=>{int i=type.SelectedIndex;string target=targetBox.Text.Trim().Trim('"');Uri uri;
 if(type.Text==SpoonerAction&&target.Length>0){
 target=ValidSpoonerPath(target);
 if(target==null){hint.Text="Browse to an existing local SpoonerSystems.exe from the official package.";return;}
 }
 if((i==6||i==9)&&!File.Exists(target)||i==7&&!Directory.Exists(target)||i==10&&target==""||i==8&&(!Uri.TryCreate(target,UriKind.Absolute,out uri)||(uri.Scheme!="https"&&uri.Scheme!="http"))||i==9&&!new[]{".ps1",".cmd",".bat"}.Contains(Path.GetExtension(target).ToLowerInvariant())){hint.Text="Choose a valid target for this action before saving.";return;}
 var replacement=new Tile(type.Text,name.Text.Trim()==""?type.Text:name.Text.Trim(),target,icon){
 alignment=styling.alignment,fontSize=styling.fontSize,textColor=styling.textColor,subtitle=styling.subtitle,animateGif=styling.animateGif};
 tiles[n]=replacement;if(SaveDeck())f.Close();else{tiles[n]=old;InvalidateDeckMedia();RefreshWork();}};
 var area=Screen.FromControl(this).WorkingArea;f.Size=new Size(Math.Min(f.Width,area.Width-20),Math.Min(f.Height,area.Height-20));f.ShowDialog(this);Invalidate();
 }}
}
