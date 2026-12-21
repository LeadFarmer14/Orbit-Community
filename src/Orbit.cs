using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;

[assembly: AssemblyTitle("Orbit Community")]
[assembly: AssemblyVersion("0.1.0.0")]

partial class Orbit {
    volatile string[] drives = FixedDrives().Take(2).ToArray();
    string savedDisplay = "";
    string frameTool = "";
    volatile bool routerPing;
    volatile int interval = 1000;
    bool full;
    Rectangle window;
    int W { get { return ClientSize.Width; } }
    int H { get { return ClientSize.Height; } }
    int WidthNav { get { return (W - 360) / 2; } }
    const TextFormatFlags alignment = TextFormatFlags.HorizontalCenter |
        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
    readonly Color[] accents = {C("5DE5C2"),C("8ABEFF"),C("FFD06A"),C("D4A8FF")};
    int theme;
    string settingsFile {get{return Path.Combine(Path.GetDirectoryName(config),"preferences.txt");}}

    [STAThread] static void Main() {
        SetProcessDPIAware();
        bool first;
        using(var gate=new Mutex(true,@"Local\OrbitCommunityDesktop",out first)){
            if(!first)return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Orbit());
        }
    }

    public Orbit(){
        Text="Orbit Community";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen;
        var area=Screen.PrimaryScreen.WorkingArea;
        MinimumSize=new Size(740,480);
        ClientSize=new Size(Math.Min(1240,area.Width-60),Math.Min(720,area.Height-80));
        BackColor=C("0B111A");
        DoubleBuffered=true;
        ResizeRedraw=true;
        KeyPreview=true;
        try {
            if(File.Exists(settingsFile)){
                var lines=File.ReadAllLines(settingsFile);
                if(lines.Length>=6){
                    for(int i=0;i<3;i++)if(lines[i].Length>0&&lines[i].Length<=12)profiles[i]=lines[i];
                    theme=Math.Max(0,Math.Min(3,int.Parse(lines[3])));
                    routerPing=lines[4]=="True";
                    interval=lines[5]=="2000"?2000:1000;
                    if(lines.Length>=8){savedDisplay=lines[6];full=lines[7]=="True";}
                }
            }
        } catch(Exception ex){MessageBox.Show(ex.Message,"Preferences unavailable");}
        gold=accents[theme];
        LoadSources();
        InitDeck();
        KeyDown+=(s,e)=>{
            if(e.KeyCode==Keys.F11)ToggleFull();
            if(e.KeyCode==Keys.Escape){
                if(editing)editing=false;
                else if(full)ToggleFull();
                else deck=false;
                Invalidate();
            }
        };
        clock.Interval=1000;
        clock.Tick+=(s,e)=>{if(monitor!=null)UpdateFrames();Invalidate();};
        Shown+=(s,e)=>{
            var screen = Screen.AllScreens.FirstOrDefault(sc=>sc.DeviceName==savedDisplay);
            var args = Environment.GetCommandLineArgs();
            int displayIndex;
            int option=Array.IndexOf(args,"--display");
            if(option>=0 && option<args.Length-1 && int.TryParse(args[option+1],out displayIndex) &&
                displayIndex>0 && displayIndex<=Screen.AllScreens.Length)screen=Screen.AllScreens[displayIndex-1];
            if(screen!=null)MoveToDisplay(screen);
            bool startFull=full||args.Contains("--fullscreen");
            full=false;
            if(startFull)ToggleFull();
            clock.Start();
            new Thread(Sample){IsBackground=true}.Start();
            new Thread(Check){IsBackground=true}.Start();
            new Thread(ReadEngines){IsBackground=true}.Start();
        };
        FormClosed+=(s,e)=>{StopFrames();foreach(var font in fonts.Values)font.Dispose();};
    }

    void MoveToDisplay(Screen screen){
        var area=screen.WorkingArea;
        WindowState=FormWindowState.Normal;
        Size=new Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));
        Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
    }

    void ToggleFull(){
        var display=Screen.FromControl(this);
        if(!full){
            window=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
            WindowState=FormWindowState.Normal;
            FormBorderStyle=FormBorderStyle.None;
            Bounds=display.Bounds;
        }else{
            FormBorderStyle=FormBorderStyle.Sizable;
            Bounds=window;
        }
        full=!full;
    }

    void Settings(){
        using(var dialog=new Form{Text="Orbit preferences",BackColor=panel,ForeColor=ink,
            ClientSize=new Size(550,460),StartPosition=FormStartPosition.CenterParent,
            AutoScroll=true,MinimizeBox=false,MaximizeBox=false,Font=new Font("Segoe UI",11)}){
            var controls=dialog.Controls;
            var names=new TextBox[3];
            for(int i=0;i<3;i++){
                controls.Add(new Label{Text="Deck page "+(i+1),Left=20,Top=24+i*42,Width=160});
                names[i]=new TextBox{Left=193,Top=20+i*42,Width=330,Text=profiles[i],MaxLength=12};
                controls.Add(names[i]);
            }
            var display=new ComboBox{Left=193,Top=149,Width=330,DropDownStyle=ComboBoxStyle.DropDownList};
            var screens=Screen.AllScreens;
            foreach(var sc in screens)display.Items.Add(sc.DeviceName+"   "+sc.Bounds.Width+" × "+sc.Bounds.Height);
            display.SelectedIndex=Math.Max(0,Array.FindIndex(screens,s=>s.DeviceName==Screen.FromControl(this).DeviceName));
            controls.Add(new Label{Text="Display",Left=20,Top=153});
            controls.Add(display);
            var color=new ComboBox{Left=193,Top=189,Width=330,DropDownStyle=ComboBoxStyle.DropDownList};
            color.Items.AddRange(new[]{"Mint","Sky","Amber","Lilac"});
            color.SelectedIndex=theme;
            controls.Add(new Label{Text="Accent",Left=20,Top=193});
            controls.Add(color);
            var ping=new CheckBox{Text="Ping the local router",Checked=routerPing,Left=20,Top=235,Width=255};
            var slow=new CheckBox{Text="Sample every 2 seconds",Checked=interval==2000,Left=280,Top=235,Width=255};
            var fill=new CheckBox{Text="Full screen (F11)",Left=20,Top=273,Width=480,Checked=full};
            controls.AddRange(new Control[]{ping,slow,fill});
            string tool=frameTool;
            var fps=new Button{Text=tool==""?"Choose PresentMon for this session…":"Stop FPS monitoring",BackColor=line,Left=20,Top=318,Width=505,Height=44};
            fps.Click+=(s,e)=>{
                if(tool!=""){tool="";fps.Text="Choose PresentMon for this session…";return;}
                using(var pick=new OpenFileDialog{Title="Choose a trusted PresentMon CLI executable",Filter="PresentMon|PresentMon*.exe"}){
                    if(pick.ShowDialog(dialog)==DialogResult.OK){tool=pick.FileName;fps.Text="Selected "+Path.GetFileName(tool)+" • click to clear";}
                }
            };
            controls.Add(fps);
            var sources=new Button{Left=20,Top=390,Width=150,Height=44,Text="Data sources",BackColor=line};
            sources.Click+=(s,e)=>Sources(dialog);
            controls.Add(sources);
            var ok=new Button{Left=365,Top=390,Width=160,Height=44,Text="Apply",BackColor=gold,ForeColor=panel,DialogResult=DialogResult.OK};
            var cancel=new Button{Left=185,Top=390,Width=160,Height=44,Text="Cancel",BackColor=line,DialogResult=DialogResult.Cancel};
            controls.AddRange(new Control[]{ok,cancel});dialog.CancelButton=cancel;
            dialog.Height=Math.Min(dialog.Height,Screen.FromControl(this).WorkingArea.Height);
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            for(int i=0;i<3;i++)if(names[i].Text.Trim()!="")profiles[i]=names[i].Text.Trim();
            routerPing=ping.Checked;interval=slow.Checked?2000:1000;theme=color.SelectedIndex;gold=accents[theme];
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));
                File.WriteAllLines(settingsFile,profiles.Concat(new[]{theme.ToString(),routerPing.ToString(),interval.ToString(),screens[display.SelectedIndex].DeviceName,fill.Checked.ToString()}));
            }catch(Exception ex){MessageBox.Show(ex.Message,"Preferences could not be saved");}
            if(tool!=frameTool){
                StopFrames();monitor=null;frameTool=tool;fpsText="— FPS";
                if(tool!="")StartFrames();
            }
            var chosen=screens[display.SelectedIndex];
            if(full)ToggleFull();
            if(Screen.FromControl(this).DeviceName!=chosen.DeviceName)MoveToDisplay(chosen);
            if(fill.Checked)ToggleFull();
            Invalidate();
        }
    }

    string N(double value,string unit="",int digits=0){
        return value<0?"—":value.ToString("F"+digits)+unit;
    }
    void Center(string text,Rectangle area,int size,Color color){
        using(var f=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
            TextRenderer.DrawText(g,text,f,area,color,alignment);
    }
    void ButtonAt(int x,int y,int width,string text,bool active){
        Box(x,y,width,42,active?gold:panel);
        Center(text,new Rectangle(x,y,width,42),14,active?BackColor:ink);
    }
    void Metric(int col,string label,string value,string detail,Func<Data,double> read){
        int w=(W-52)/3,x=14+col*(w+12),h=(H-130)*55/100;
        Box(x,66,w,h,panel);
        Box(x,66,45,3,gold);
        T(label,x+15,77,15,gold,true);
        T(value,x+12,98,Math.Min(48,Math.Min(w/6,h/4)),ink,true);
        int bottom=66+h-42,height=Math.Max(22,h/3);
        Box(x+16,bottom,w-32,1,line);
        using(var pen=new Pen(gold,2)){
            Point? lastPoint=null;
            for(int i=0;i<history.Count;i++){
                double v=read(history[i]);
                if(v<0){lastPoint=null;continue;}
                var pt=new Point(x+w-16-(history.Count-i-1)*(w-32)/59,bottom-(int)(height*Math.Min(1,v/100)));
                if(lastPoint.HasValue)g.DrawLine(pen,lastPoint.Value,pt);
                lastPoint=pt;
            }
        }
        Center(detail,new Rectangle(x+6,bottom+4,w-12,32),14,dim);
    }
    protected override void OnPaint(PaintEventArgs e){
        g=e.Graphics;
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using(var p=new Pen(gold,3)){
            g.DrawEllipse(p,17,18,26,26);
            g.DrawArc(p,10,25,41,13,160,235);
        }
        T("ORBIT",59,15,22,ink,true);
        ButtonAt(WidthNav,10,114,"Dashboard",!deck);
        ButtonAt(WidthNav+120,10,114,"Deck",deck);
        ButtonAt(WidthNav+240,10,114,"Settings",false);
        if(deck){ButtonAt(W-107,10,93,editing?"Done":"Edit",editing);DrawDeck();return;}
        T(DateTime.Now.ToString("HH:mm:ss"),W-16,19,17,dim,true,true);
        Metric(0,"CPU",N(d.cpu,"%"),Environment.ProcessorCount+" logical processors",v=>v.cpu);
        if(d.gpu>=0)Metric(1,d.gpuSource,N(d.gpu,"%"),d.heat>=0||d.power>=0||d.vr>=0?
            N(d.heat," °C")+"   /   "+N(d.power," W")+"   /   "+N(d.vr," GB VRAM",1):"Busiest 3D engine",v=>v.gpu);
        else Metric(1,"FREE MEMORY",N(d.ram<0?-1:d.total-d.ram," GB",1),"Available to apps",v=>v.total>0?100*(1-v.ram/v.total):-1);
        Metric(2,"MEMORY USED",N(d.ram," GB",1),N(d.total," GB total",1),v=>v.total>0?100*v.ram/v.total:-1);
        int y=78+(H-130)*55/100,w=(W-40)/2,x=w+26,h=H-y-49;
        Box(14,y,w,h,panel);Box(x,y,w,h,panel);
        T("NETWORK",29,y+10,15,gold,true);
        T("STORAGE",x+15,y+10,15,gold,true);
        int step=(h-36)/3;
        string[] values={"Down   "+N(d.down," Mbps",1),"Up   "+N(d.up," Mbps",1),routerPing?"Router   "+N(d.ping," ms"):d.net};
        for(int i=0;i<3;i++)Center(values[i],new Rectangle(22,y+34+i*step,w-16,step),Math.Min(20,step-4),i==2?dim:ink);
        var activeDrives=d.driveNames;
        for(int j=0;j<activeDrives.Length;j++){
            int top=y+34+step*j;
            Center(activeDrives[j]+"     "+N(d.free[j]," GB free",1),new Rectangle(x+15,top,w-30,step-4),15,ink);
            Box(x+20,top+step-4,w-40,3,line);
            if(d.size[j]>0)Box(x+20,top+step-4,(int)((w-40)*(1-d.free[j]/d.size[j])),3,gold);
        }
        Center(d.health,new Rectangle(x+6,y+34+step*2,w-12,step),14,dim);
        Center(monitor==null?"F11   /   Full screen":fpsText,new Rectangle(0,H-48,W,48),16,gold);
    }
}
