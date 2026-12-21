using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;

[assembly: AssemblyTitle("Orbit Community")]
[assembly: AssemblyVersion("0.2.0.0")]

partial class Orbit {
    volatile string[] drives = FixedDrives().Take(2).ToArray();
    string savedDisplay = "";
    string frameTool = "";
    Icon orbitIcon;
    Rectangle paintClip;
    volatile bool routerPing;
    volatile int interval = 1000;
    bool full;
    int orbitModalDepth;
    Rectangle window;
    int W { get { return ClientSize.Width; } }
    int H { get { return ClientSize.Height; } }
    const TextFormatFlags alignment = TextFormatFlags.HorizontalCenter |
        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
    readonly Color[] accents = {C("5DE5C2"),C("8ABEFF"),C("FFD06A"),C("D4A8FF"),C("EBC452")};
    int theme=4;
    string settingsFile {get{return Path.Combine(Path.GetDirectoryName(config),"preferences.txt");}}

    [STAThread] static void Main(string[] args) {
        if(RunOrbitUpdateHelper(args))return;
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
        orbitIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Icon=orbitIcon;
        StartPosition=FormStartPosition.CenterScreen;
        var area=Screen.PrimaryScreen.WorkingArea;
        MinimumSize=new Size(740,480);
        ClientSize=new Size(Math.Min(1240,area.Width-60),Math.Min(720,area.Height-80));
        BackColor=C("0C101C");
        DoubleBuffered=true;
        ResizeRedraw=true;
        KeyPreview=true;
        try {
            if(File.Exists(settingsFile)){
                var lines=File.ReadAllLines(settingsFile);
                if(lines.Length>=6){
                    for(int i=0;i<3;i++)if(lines[i].Length>0&&lines[i].Length<=12)profiles[i]=lines[i];
                    theme=Math.Max(0,Math.Min(accents.Length-1,int.Parse(lines[3])));
                    routerPing=lines[4]=="True";
                    interval=lines[5]=="2000"?2000:1000;
                    if(lines.Length>=8){savedDisplay=lines[6];full=lines[7]=="True";}
                    if(lines.Length>=9)checkOrbitUpdates=lines[8]!="False";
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
                else if(deck)deck=false;
                else if(full)ToggleFull();
                RefreshWork();
                Invalidate();
            }
        };
        Resize+=(s,e)=>RefreshWork();
        VisibleChanged+=(s,e)=>RefreshWork();
        clock.Interval=1000;
        clock.Tick+=(s,e)=>SamplingTick();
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
            int pageOption=Array.IndexOf(args,"--orbit-resume-deck");
            int resumeBank;
            if(pageOption>=0&&pageOption+1<args.Length&&int.TryParse(args[pageOption+1],out resumeBank)&&resumeBank>=0&&resumeBank<profiles.Length){deck=true;bank=resumeBank;}
            CheckForOrbitUpdate();
            QueueOrbitUpdateCleanup(args);
            runtimeStarted=true;
            RefreshWork();
            new Thread(Sample){IsBackground=true,Name="Orbit metrics"}.Start();
            clock.Start();
        };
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

    void RunOrbitDialog(Action show){
        orbitModalDepth++;
        try{show();}finally{orbitModalDepth--;}
    }

    void Settings(){
        using(var dialog=new Form{Text="Orbit preferences",BackColor=panel,ForeColor=ink,
            ClientSize=new Size(550,500),StartPosition=FormStartPosition.CenterParent,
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
            color.Items.AddRange(new[]{"Mint","Sky","Amber","Lilac","Gold"});
            color.SelectedIndex=theme;
            controls.Add(new Label{Text="Accent",Left=20,Top=193});
            controls.Add(color);
            var ping=new CheckBox{Text="Ping the local router",Checked=routerPing,Left=20,Top=235,Width=255};
            var slow=new CheckBox{Text="Sample every 2 seconds",Checked=interval==2000,Left=280,Top=235,Width=255};
            var fill=new CheckBox{Text="Full screen (F11)",Left=20,Top=273,Width=480,Checked=full};
            var updates=new CheckBox{Text="Check GitHub for Orbit updates",Left=20,Top=306,Width=500,Checked=checkOrbitUpdates};
            controls.AddRange(new Control[]{ping,slow,fill,updates});
            string tool=frameTool;
            var fps=new Button{Text=tool==""?"Choose PresentMon for this session…":"Stop FPS monitoring",BackColor=line,Left=20,Top=353,Width=505,Height=44};
            fps.Click+=(s,e)=>{
                if(tool!=""){tool="";fps.Text="Choose PresentMon for this session…";return;}
                using(var pick=new OpenFileDialog{Title="Choose a trusted PresentMon CLI executable",Filter="PresentMon|PresentMon*.exe"}){
                    if(pick.ShowDialog(dialog)==DialogResult.OK){tool=pick.FileName;fps.Text="Selected "+Path.GetFileName(tool)+" • click to clear";}
                }
            };
            controls.Add(fps);
            var sources=new Button{Left=20,Top=425,Width=150,Height=44,Text="Data sources",BackColor=line};
            sources.Click+=(s,e)=>Sources(dialog);
            controls.Add(sources);
            var ok=new Button{Left=365,Top=425,Width=160,Height=44,Text="Apply",BackColor=gold,ForeColor=panel,DialogResult=DialogResult.OK};
            var cancel=new Button{Left=185,Top=425,Width=160,Height=44,Text="Cancel",BackColor=line,DialogResult=DialogResult.Cancel};
            controls.AddRange(new Control[]{ok,cancel});dialog.CancelButton=cancel;
            dialog.Height=Math.Min(dialog.Height,Screen.FromControl(this).WorkingArea.Height);
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            for(int i=0;i<3;i++)if(names[i].Text.Trim()!="")profiles[i]=names[i].Text.Trim();
            routerPing=ping.Checked;interval=slow.Checked?2000:1000;theme=color.SelectedIndex;gold=accents[theme];
            if(checkOrbitUpdates!=updates.Checked){
                checkOrbitUpdates=updates.Checked;orbitUpdate=null;nextOrbitCheck=DateTime.MinValue;
                CheckForOrbitUpdate();
            }
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));
                File.WriteAllLines(settingsFile,profiles.Concat(new[]{theme.ToString(),routerPing.ToString(),interval.ToString(),screens[display.SelectedIndex].DeviceName,fill.Checked.ToString(),checkOrbitUpdates.ToString()}));
            }catch(Exception ex){MessageBox.Show(ex.Message,"Preferences could not be saved");}
            frameTool=tool;
            RefreshWork();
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
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        g=e.Graphics;
        paintClip=e.ClipRectangle;
        try{
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if(paintClip.Top<HeaderBottom)DrawOrbitHeader();
            if(paintClip.Bottom>HeaderBottom){
                if(deck)DrawDeck();else DrawDashboard();
            }
        }finally{g=null;}
    }
}
