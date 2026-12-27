using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;

[assembly: AssemblyTitle("Orbit Community")]
[assembly: AssemblyVersion("0.7.6.0")]

partial class Orbit {
    volatile string[] drives = FixedDrives().Take(2).ToArray();
    string savedDisplay = "";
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
    readonly Color[] accents = {C("5DE5C2"),C("8ABEFF"),C("FFD06A"),C("D4A8FF"),C("EBC452"),C("FF6A5F")};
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
                    for(int i=0;i<3;i++)if(lines[i].Length>0&&lines[i].Length<=12)legacyProfiles[i]=lines[i];
                    theme=Math.Max(0,Math.Min(accents.Length-1,int.Parse(lines[3])));
                    routerPing=lines[4]=="True";
                    interval=lines[5]=="2000"?2000:1000;
                    if(lines.Length>=8){savedDisplay=lines[6];full=lines[7]=="True";}
                    if(lines.Length>=9)checkOrbitUpdates=lines[8]!="False";
                    LoadAppearance(lines);
                    if(lines.Length>=11)protectDeckTouch=lines[10]!="False";
                }
            }
        } catch(Exception ex){OrbitDialog.Show(ex.Message,"Preferences unavailable");}
        ApplyOrbitPalette();
        LoadSources();
        LoadAdvancedSettings();
        LoadFpsSettings();
        InitDeck();
        LoadDashboardLayout();
        InitializeDashboardToolbar();
        RestoreDeckSelection();
        InitializeOrbitHotkeys();
        InitializeVersionBadge();
        InitializeDeckAccessibility();
        InitializeFullscreenShell();
        KeyDown+=(s,e)=>{
            if(e.KeyCode==Keys.F11)ToggleFull();
            if(!deck&&e.KeyCode==Keys.F2&&!DashboardEditing){BeginDashboardEditing();e.Handled=true;return;}
            if(e.KeyCode==Keys.Escape){
                if(DashboardEditing){if(dashDragIndex>=0)CancelDashboardDrag();else CancelDashboardEditing();e.Handled=true;return;}
                ClearDeckKeyboardFocus();
                if(tilePointer){CancelDrag();return;}
                if(editing)editing=false;
                else if(deck)deck=false;
                else if(full)ToggleFull();
                RefreshWork();
                Invalidate();
            }
        };
        Resize+=(s,e)=>RefreshWork();
        VisibleChanged+=(s,e)=>{RefreshWork();QueueDisplayCheck(true);};
        clock.Interval=1000;
        clock.Tick+=(s,e)=>{
            RestoreSelectedDisplay();
            if(spoonerReturn!=null)spoonerReturn.RecheckVisibility();
            SamplingTick();
        };
        Activated+=(s,e)=>QueueDisplayCheck(true);
        Deactivate+=(s,e)=>QueueDisplayCheck(true);
        LocationChanged+=(s,e)=>{QueueDisplayCheck();if(runtimeStarted)RefreshTouchProtection();};
        Resize+=(s,e)=>QueueDisplayCheck();
        graphTimer.Tick+=(s,e)=>AdvanceGraph();
        festiveTimer.Tick+=(s,e)=>AdvanceFestiveLights();
        Disposed+=(s,e)=>graphTimer.Dispose();
        Shown+=(s,e)=>{
            var screen = Screen.AllScreens.FirstOrDefault(sc=>sc.DeviceName==savedDisplay);
            var args = Environment.GetCommandLineArgs();
            int displayIndex;
            int option=Array.IndexOf(args,"--display");
            if(option>=0 && option<args.Length-1 && int.TryParse(args[option+1],out displayIndex) &&
                displayIndex>0 && displayIndex<=Screen.AllScreens.Length)screen=Screen.AllScreens[displayIndex-1];
            if(screen!=null){savedDisplay=screen.DeviceName;MoveToDisplay(screen);}
            bool startFull=full||args.Contains("--fullscreen");
            full=false;
            if(startFull)ToggleFull();
            int pageOption=Array.IndexOf(args,"--orbit-resume-deck");
            int resumeBank;
            if(pageOption>=0&&pageOption+1<args.Length&&int.TryParse(args[pageOption+1],out resumeBank)&&resumeBank>=0&&resumeBank<profiles.Length){deck=true;bank=resumeBank;}
            CheckForOrbitUpdate();
            QueueOrbitUpdateCleanup(args);
            runtimeStarted=true;
            SyncFullscreenTaskbar(true);
            RefreshWork();
            new Thread(Sample){IsBackground=true,Name="Orbit metrics"}.Start();
            clock.Start();
        };
    }

    bool displayCheckQueued,adjustingDisplay,fullscreenRefreshQueued;
    Screen SelectedDisplay(){
        return Screen.AllScreens.FirstOrDefault(sc=>sc.DeviceName==savedDisplay);
    }
    void QueueDisplayCheck(bool refreshFullscreen=false){
        if(!runtimeStarted||closing||adjustingDisplay||!IsHandleCreated)return;
        fullscreenRefreshQueued|=refreshFullscreen;
        if(displayCheckQueued)return;
        displayCheckQueued=true;
        try{
            BeginInvoke((MethodInvoker)(()=>{
                bool refresh=fullscreenRefreshQueued;
                displayCheckQueued=false;fullscreenRefreshQueued=false;
                if(closing||!IsHandleCreated)return;
                bool moved=RestoreSelectedDisplay();
                if(!moved)SyncFullscreenTaskbar(refresh);
            }));
        }catch(InvalidOperationException){displayCheckQueued=false;fullscreenRefreshQueued=false;}
    }
    static Rectangle PinnedBounds(Rectangle current,Rectangle monitor,Rectangle work,bool fill){
        if(fill)return monitor;
        if(monitor.Contains(new Point(current.Left+current.Width/2,current.Top+current.Height/2)))return current;
        int width=Math.Min(work.Width,current.Width),height=Math.Min(work.Height,current.Height);
        return new Rectangle(work.Left+(work.Width-width)/2,work.Top+(work.Height-height)/2,width,height);
    }
    bool RestoreSelectedDisplay(){
        if(!runtimeStarted||closing||adjustingDisplay||!RenderingVisible||orbitModalDepth!=0||savedDisplay=="")return false;
        var target=SelectedDisplay();
        if(target==null)return false; // Keep the choice through transient game mode switches.
        var next=PinnedBounds(Bounds,target.Bounds,target.WorkingArea,full);
        if(next==Bounds)return false;
        adjustingDisplay=true;
        try{
            bool maximize=WindowState==FormWindowState.Maximized;
            if(maximize)WindowState=FormWindowState.Normal;
            Bounds=next;
            if(maximize&&!full)WindowState=FormWindowState.Maximized;
        }finally{adjustingDisplay=false;}
        // Only an actual recovery from off-monitor bounds re-marks the Shell;
        // the existing routine's periodic no-op does not call COM.
        SyncFullscreenTaskbar(true);
        return true;
    }

    void MoveToDisplay(Screen screen){
        var area=screen.WorkingArea;
        WindowState=FormWindowState.Normal;
        Size=new Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));
        Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
    }

    void ToggleFull(){
        var display=SelectedDisplay()??Screen.FromControl(this);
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
        SyncFullscreenTaskbar(true);
        LayoutVersionBadge();
    }

    internal Color DialogAccent {get{return gold;}}
    internal DialogResult ShowOwnedOrbitPrompt(Func<DialogResult> show){
        if(!runtimeStarted||orbitModalDepth!=0)return show();
        DialogResult result=DialogResult.None;
        RunOrbitDialog(()=>{result=show();});
        return result;
    }
    void RunOrbitDialog(Action show){
        orbitModalDepth++;
        RefreshWork();
        try{show();}finally{orbitModalDepth--;RefreshWork();}
    }

    void Settings(){
        int savedTheme=theme;var savedCustom=customPalette;bool applied=false;
        try{
        using(var dialog=new Form{Text="Orbit preferences",BackColor=panel,ForeColor=ink,
            ClientSize=new Size(550,607),StartPosition=FormStartPosition.CenterParent,
            AutoScroll=true,MinimizeBox=false,MaximizeBox=false,Font=new Font("Segoe UI",11)}){
            var controls=dialog.Controls;
            var display=new ComboBox{Left=193,Top=34,Width=330,DropDownStyle=ComboBoxStyle.DropDownList};
            var screens=Screen.AllScreens;
            foreach(var sc in screens)display.Items.Add(sc.DeviceName+"   "+sc.Bounds.Width+" × "+sc.Bounds.Height);
            display.SelectedIndex=Math.Max(0,Array.FindIndex(screens,s=>s.DeviceName==(SelectedDisplay()??Screen.FromControl(this)).DeviceName));
            controls.Add(new Label{Text="Display",Left=20,Top=38});
            controls.Add(display);
            var color=new ComboBox{Left=193,Top=74,Width=180,DropDownStyle=ComboBoxStyle.DropDownList};
            color.Items.AddRange(appearanceNames);
            color.SelectedIndex=theme;
            controls.Add(new Label{Text="Appearance",Left=20,Top=78,Width=165});
            controls.Add(color);
            var customize=new Button{Name="OrbitCustomizeAppearance",Text="Customize…",Left=380,Top=72,Width=145,Height=30};
            controls.Add(customize);
            var preview=new Panel{Name="OrbitThemePreview",Left=20,Top=367,Width=505,Height=106,AccessibleName="Live Dashboard and Deck appearance preview"};
            preview.Paint+=(s,e)=>DrawAppearancePreview(e.Graphics,preview.ClientRectangle);
            controls.Add(preview);
            var ping=new CheckBox{Text="Ping the local router",Checked=routerPing,Left=20,Top=120,Width=255};
            var slow=new CheckBox{Text="Sample every 2 seconds",Checked=interval==2000,Left=280,Top=120,Width=255};
            var fill=new CheckBox{Text="Full screen (F11)",Left=20,Top=158,Width=255,Checked=full};
            var touchProtection=new CheckBox{Name="OrbitProtectDeckTouch",Text="Keep main cursor on touch",AccessibleDescription="Protect the main-display cursor and foreground app when using the Deck on a separate touchscreen.",Left=280,Top=158,Width=255,Checked=protectDeckTouch};
            var updates=new CheckBox{Text="Check GitHub for Orbit updates",Left=20,Top=191,Width=350,Checked=checkOrbitUpdates};
            var checkNow=new Button{Text="Check now",BackColor=line,Left=390,Top=183,Width=135,Height=32};
            var checkStatus=new Label{Text="Installed build: "+OrbitVersionLabel(installedOrbitBuild),
                ForeColor=dim,Left=20,Top=215,Width=505,Height=20};
            checkNow.Click+=(s,e)=>{
                checkStatus.Text="Checking GitHub…";
                checkNow.Enabled=false;
                BeginOrbitUpdateCheck(result=>{
                    if(dialog.IsDisposed)return;
                    checkStatus.Text=result;checkNow.Enabled=true;
                });
            };
            controls.AddRange(new Control[]{ping,slow,fill,touchProtection,updates,checkNow,checkStatus});
            var fps=new Button{Text="FPS setup…",BackColor=line,Left=20,Top=238,Width=505,Height=44};
            fps.Click+=(s,e)=>ConfigureFps(dialog);
            controls.Add(fps);
            var hotkeys=new Button{Left=20,Top=282,Width=505,Height=34,Text="Hotkeys…",BackColor=line};
            hotkeys.Click+=(s,e)=>ConfigureOrbitHotkeys(dialog);
            controls.Add(hotkeys);
            var backup=new Button{Left=20,Top=322,Width=505,Height=34,Text="Deck backup and recovery…",BackColor=line};
            backup.Click+=(s,e)=>ConfigureDeckBackups(dialog);
            controls.Add(backup);
            var startup=OrbitStartup.ForApplication();
            StartupApproval startupApproval;
            var startupRegistration=startup.Read(out startupApproval);
            bool startupRegistered=startupRegistration==StartupRegistration.Current||startupRegistration==StartupRegistration.Previous;
            var launch=new CheckBox{Name="OrbitLaunchOnWindows",Text="Launch ORBIT on Windows startup",Left=20,Top=476,Width=505,
                Height=24,Checked=startupRegistered,Enabled=startupRegistered||(startup.Eligible&&startupRegistration==StartupRegistration.Off)};
            var launchStatus=new Label{Text=OrbitStartup.Describe(startupRegistration,startupApproval,startup.Eligible),
                ForeColor=dim,Left=22,Top=503,Width=503,Height=39};
            launch.AccessibleDescription=launchStatus.Text;
            controls.AddRange(new Control[]{launch,launchStatus});
            var sources=new Button{Left=20,Top=547,Width=150,Height=44,Text="Data sources",BackColor=line};
            sources.Click+=(s,e)=>Sources(dialog);
            controls.Add(sources);
            var ok=new Button{Left=365,Top=547,Width=160,Height=44,Text="Apply",BackColor=gold,ForeColor=panel,DialogResult=DialogResult.OK};
            var cancel=new Button{Left=185,Top=547,Width=160,Height=44,Text="Cancel",BackColor=line,DialogResult=DialogResult.Cancel};
            controls.AddRange(new Control[]{ok,cancel});dialog.CancelButton=cancel;
            bool settingColor=false;
            Action restyle=()=>{
                dialog.BackColor=panel;dialog.ForeColor=ink;
                StyleAppearanceDialog(dialog,ok);
                preview.BackColor=BackColor;preview.Invalidate();
            };
            color.SelectedIndexChanged+=(s,e)=>{
                if(settingColor||color.SelectedIndex<0)return;
                if(color.SelectedIndex==CustomAccent&&customPalette==null)customPalette=CurrentPalette();
                PreviewAppearance(color.SelectedIndex,customPalette);restyle();
            };
            customize.Click+=(s,e)=>{
                if(CustomizeAppearance(dialog)){
                    settingColor=true;try{color.SelectedIndex=CustomAccent;}finally{settingColor=false;}
                }
                restyle();
            };
            restyle();
            dialog.Height=Math.Min(dialog.Height,Screen.FromControl(this).WorkingArea.Height);
            OrbitChrome.Apply(dialog,this,BackColor,ink,gold);
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));
                File.WriteAllLines(settingsFile,legacyProfiles.Concat(new[]{(theme<accents.Length?theme:4).ToString(),ping.Checked.ToString(),(slow.Checked?2000:1000).ToString(),screens[display.SelectedIndex].DeviceName,fill.Checked.ToString(),updates.Checked.ToString(),AppearancePreference(),touchProtection.Checked.ToString()}));
            }catch(Exception ex){OrbitDialog.Show(ex.Message,"Preferences could not be saved");return;}
            applied=true;
            string startupMessage=launch.Checked!=startupRegistered?startup.Set(launch.Checked,startupRegistration):null;
            routerPing=ping.Checked;interval=slow.Checked?2000:1000;protectDeckTouch=touchProtection.Checked;
            if(checkOrbitUpdates!=updates.Checked){
                checkOrbitUpdates=updates.Checked;orbitUpdate=null;priorOrbitLookup=null;orbitPoll.ResetPreference();
                orbitCheckGeneration++;
                checkedVersion=OrbitVersionState.NotChecked;
                UpdateVersionBadge();
                CheckForOrbitUpdate();
            }
            RefreshWork();
            var chosen=screens[display.SelectedIndex];
            savedDisplay=chosen.DeviceName;
            if(full)ToggleFull();
            if(Screen.FromControl(this).DeviceName!=chosen.DeviceName)MoveToDisplay(chosen);
            if(fill.Checked)ToggleFull();
            Invalidate();
            if(startupMessage!=null)OrbitDialog.Show(startupMessage,"Windows startup");
        }
        }finally{if(!applied)PreviewAppearance(savedTheme,savedCustom);}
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
            if(FestiveTheme)DrawFestiveDetails();
        }finally{g=null;}
    }
}
