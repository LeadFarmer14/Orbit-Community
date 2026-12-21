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
 readonly string[] profiles={"Home","Page 2","Page 3"}; bool deck,editing;
 int pressed=-1,bank;
 string note="";
 DateTime until;
 string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbitCommunity","deck-v1.txt");
 class Tile {
 public string kind,label,target,icon;
 public Tile(string k="",string l="",string t="",string i=""){kind=k;label=l;target=t;icon=i;}
 public string Encode(){return string.Join("|",new[]{kind,label,target,icon}.Select(x=>Convert.ToBase64String(Encoding.UTF8.GetBytes(x))));}
 public static Tile Decode(string line){
 var fields=line.Split('|');
 if(fields.Length!=4)throw new InvalidDataException("Invalid button data.");
 var a=fields.Select(x=>Encoding.UTF8.GetString(Convert.FromBase64String(x))).ToArray();
 return new Tile(a[0],a[1],a[2],a[3]);}
 }
 Tile[] tiles=Enumerable.Range(0,72).Select(i=>new Tile()).ToArray();
 string[] actions={"Play / pause","Previous track","Next track","Mute","Volume down","Volume up","Open file or app","Open folder","Website","Run script","Keyboard shortcut","CPU load","GPU load","GPU temperature","Memory used","Live FPS","Clock","First drive free","Second drive free","Download speed","Upload speed",SpoonerAction};
 string[] glyphs={"\uE768","\uE892","\uE893","\uE74F","\uE993","\uE995","\uE8A7","\uE8B7","\uE774","\uE756","\uE765"};
 Dictionary<string,Image> images=new Dictionary<string,Image>();
 void InitDeck(){
 for(int i=0;i<6;i++)tiles[i]=new Tile(actions[i],actions[i]);
 if(File.Exists(config))try{var saved=File.ReadAllLines(config).Select(Tile.Decode).ToArray();if(saved.Length!=tiles.Length)throw new InvalidDataException();tiles=saved;}catch{MessageBox.Show("Could not load the button layout. The original file has been preserved.");config+=".recovery";}

 MouseDown+=(s,e)=>{if(deck)pressed=Hit(e.Location);Invalidate();};
 MouseUp+=(s,e)=>{
 int start=pressed;pressed=-1;Invalidate();
 int x=e.X,y=e.Y;
 if(y<HeaderBottom){HandleHeaderClick(e.Location);return;}
 if(!deck)return;
 for(int j=0;j<3;j++)if(PageButton(j).Contains(e.Location)){bank=j;note="";RefreshWork();return;}
 int end=Hit(e.Location);if(end<0||start<0)return;
 int n=bank*24+start,m=bank*24+end;
 if(n!=m){if(editing){var temp=tiles[n];tiles[n]=tiles[m];tiles[m]=temp;SaveDeck();}return;}
 if(editing||e.Button==MouseButtons.Right||tiles[n].kind=="")RunOrbitDialog(()=>EditTile(n));else Execute(tiles[n]);
 };
 }
 protected override void WndProc(ref Message m){
 if(m.Msg==0x21&&deck&&!editing){m.Result=(IntPtr)3;return;}base.WndProc(ref m);}
 void SaveDeck(){
 PruneImages();RefreshWork();
 try{Directory.CreateDirectory(Path.GetDirectoryName(config));string tmp=config+".tmp";File.WriteAllLines(tmp,tiles.Select(x=>x.Encode()));if(File.Exists(config))File.Replace(tmp,config,config+".bak");else File.Move(tmp,config);Notify("Layout saved");}
 catch(Exception ex){MessageBox.Show(this,ex.Message,"Could not save layout");}}
 void Notify(string msg){note=msg;until=DateTime.Now.AddSeconds(3);Invalidate();}

 int Columns {get{return W>H*2.45?8:6;}}
 Rectangle Cell(int i){
 int cols=Columns,rows=24/cols,margin=UiMargin,gap=W>=1440?12:8;
 int width=(W-2*margin-(cols-1)*gap)/cols;
 int height=(H-HeaderBottom-FooterHeight-(rows-1)*gap)/rows;
 return new Rectangle(margin+(i%cols)*(width+gap),HeaderBottom+(i/cols)*(height+gap),width,height);}
 Rectangle PageButton(int i){return new Rectangle(UiMargin+i*123,H-FooterHeight+10,117,FooterHeight-15);}
 int Hit(Point p){for(int i=0;i<24;i++)if(Cell(i).Contains(p))return i;return -1;}
 string Value(string kind,Data data){
 switch(kind){
 case "CPU load":return N(data.cpu,"%");case "GPU load":return N(data.gpu,"%");
 case "GPU temperature":return N(data.heat," °C");case "Memory used":return N(data.ram," GB",1);
 case "Live FPS":return fpsText;case "Clock":return DateTime.Now.ToString("HH:mm:ss");
 case "First drive free":return N(data.free[0]," GB");case "Second drive free":return N(data.free[1]," GB");
 case "Download speed":return N(data.down," Mbps",1);case "Upload speed":return N(data.up," Mbps",1);
 default:return "";}}
 void PruneImages(){
 var referenced=new HashSet<string>(tiles.Select(tile=>tile.icon),StringComparer.Ordinal);
 foreach(string file in images.Keys.Where(file=>!referenced.Contains(file)).ToArray()){
  if(images[file]!=null)images[file].Dispose();
  images.Remove(file);
 }}
 Image Picture(string file){
 if(file=="")return null;if(!images.ContainsKey(file)){try{using(var im=Image.FromFile(file))images[file]=new Bitmap(im,80,80);}catch{images[file]=null;}}return images[file];}

 void DrawDeck(){
 for(int i=0;i<24;i++){
 var r=Cell(i);if(!paintClip.IntersectsWith(r))continue;
 var t=tiles[bank*24+i];int index=Array.IndexOf(actions,t.kind);
 Box(r.X,r.Y,r.Width,r.Height,pressed==i||editing?gold:line);
 Box(r.X+1,r.Y+1,r.Width-2,r.Height-2,pressed==i?C("222839"):panel);
 int trim=Math.Min(48,r.Width/3);
 if(index>=0)Box(r.X+(r.Width-trim)/2,r.Y,trim,2,gold);
 var inner=r;inner.Inflate(-5,-4);
 int fs=Math.Min(19,Math.Max(12,r.Height/6));
 var title=new Rectangle(inner.X,inner.Bottom-fs-10,inner.Width,fs+7);
 var body=new Rectangle(inner.X,inner.Y,inner.Width,title.Top-inner.Top);
 if(index<0)Center("+",body,25,dim);
 else if(index>=11&&t.kind!=SpoonerAction)Center(Value(t.kind,d),body,Math.Min(28,r.Width/6),gold);
 else{
 Image im=Picture(t.icon);
 int side=Math.Min(56,body.Height-4);
 if(im!=null&&side>0)g.DrawImage(im,body.X+(body.Width-side)/2,body.Y+2+(body.Height-side)/2,side,side);
 else{
   int size=Math.Max(14,Math.Min(34,side));string key="glyph_"+size;
   Font font;
   if(!fonts.TryGetValue(key,out font))fonts[key]=font=new Font("Segoe MDL2 Assets",size,GraphicsUnit.Pixel);
   TextRenderer.DrawText(g,t.kind==SpoonerAction?"\uE8A7":glyphs[index],font,body,gold,alignment);
  }
 }
 Center(index<0?"Add button":t.label,title,fs,index<0?dim:ink);
 }
 if(paintClip.Bottom<=H-FooterHeight)return;
 for(int j=0;j<3;j++)DrawButton(PageButton(j),profiles[j].ToUpperInvariant(),bank==j);
 int footLeft=PageButton(2).Right+12;
 UiText(DateTime.Now<until&&note!=""?note:editing?"TAP TO EDIT  /  DRAG TO SWAP":"ESC  /  DASHBOARD",
     new Rectangle(footLeft,H-FooterHeight+8,W-UiMargin-footLeft,FooterHeight-11),13,dim,true,true);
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
 catch(Exception ex){MessageBox.Show(this,ex.Message,"Button unavailable");}}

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
 var detect=button("Detect",523,300,148);
 var download=button("Official download",686,300,221);
 var hint=new Label{Left=28,Top=375,Width=884,Height=76,ForeColor=dim,Font=new Font("Segoe UI",13)};f.Controls.Add(hint);
 var clear=button("Clear button",30,464,230);var cancel=button("Cancel",490,464,185);var save=button("Save",693,464,214);save.BackColor=gold;save.ForeColor=panel;
 cancel.DialogResult=DialogResult.Cancel;f.CancelButton=cancel;
 Action detectSpooner=()=>{
 var found=FindSpooner().Take(2).ToArray();
 if(found.Length==1){targetBox.Text=found[0];hint.Text="Found Spooner Systems. Verify the path, then Save.";}
 else hint.Text=found.Length>1?"Multiple copies found. Browse to the one you want.":"Not detected. Browse to your copy or use Official download.";
 };
 Action sync=()=>{int i=type.SelectedIndex;bool spooner=type.Text==SpoonerAction;
 targetBox.Enabled=spooner||i>=6&&i<=10;targetBox.ReadOnly=i==10;
 browse.Enabled=spooner||i==6||i==7||i==9;pic.Enabled=reset.Enabled=spooner||i<11;
 detect.Visible=download.Visible=spooner;
 pic.Text=icon==""?"Choose icon":"Change icon";
 hint.Text=spooner?"Select SpoonerSystems.exe from the official extracted package, then Save.":i>=11?"Live display widget. Its value updates every second.":i==10?"Tap Target and press the shortcut on your keyboard. It goes to the focused app.":i==9?"Select a trusted .ps1, .cmd or .bat file. Tapping the button runs it immediately with your current permissions.":i==8?"Enter the full address starting with https:// or http://.":"Choose a label and an optional PNG or JPG icon.";};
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
 pic.Click+=(s,e)=>{using(var b=new OpenFileDialog{Filter="Images|*.png;*.jpg;*.jpeg;*.bmp"})if(b.ShowDialog(f)==DialogResult.OK){icon=b.FileName;sync();}};
 reset.Click+=(s,e)=>{icon="";sync();};
 clear.Enabled=old.kind!="";clear.Click+=(s,e)=>{if(MessageBox.Show(f,"Remove this button from your deck?","Clear button",MessageBoxButtons.YesNo)==DialogResult.Yes){tiles[n]=new Tile();SaveDeck();f.Close();}};
 save.Click+=(s,e)=>{int i=type.SelectedIndex;string target=targetBox.Text.Trim().Trim('"');Uri uri;
 if(type.Text==SpoonerAction&&target.Length>0){
 target=ValidSpoonerPath(target);
 if(target==null){hint.Text="Browse to an existing local SpoonerSystems.exe from the official package.";return;}
 }
 if((i==6||i==9)&&!File.Exists(target)||i==7&&!Directory.Exists(target)||i==10&&target==""||i==8&&(!Uri.TryCreate(target,UriKind.Absolute,out uri)||(uri.Scheme!="https"&&uri.Scheme!="http"))||i==9&&!new[]{".ps1",".cmd",".bat"}.Contains(Path.GetExtension(target).ToLowerInvariant())){hint.Text="Choose a valid target for this action before saving.";return;}
 tiles[n]=new Tile(type.Text,name.Text.Trim()==""?type.Text:name.Text.Trim(),target,icon);SaveDeck();f.Close();};
 var area=Screen.FromControl(this).WorkingArea;f.Size=new Size(Math.Min(f.Width,area.Width-20),Math.Min(f.Height,area.Height-20));f.ShowDialog(this);Invalidate();
 }}
}
