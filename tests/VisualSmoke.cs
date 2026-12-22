using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

static class OrbitVisualSmoke {
    [STAThread] static void Main(string[] args){Orbit.RunVisualSmoke(args);}
}

partial class Orbit {
    public static void RunVisualSmoke(string[] args){
        CheckFpsSetup();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        CheckFpsDialog();
        string output=args.Length>0?args[0]:"preview";
        Directory.CreateDirectory(output);
        CheckRuntimeWork();
        CheckDeckPages();
        CheckHardwareIdentity();
        CheckFestiveTheme();
        CheckSpoonerDetection();
        using(var form=new Orbit()){
            form.FormBorderStyle=FormBorderStyle.None;
            form.ClientSize=new Size(1920,550);
            form.theme=4;
            form.gold=form.accents[4];
            form.routerPing=true;
            form.d=new Data{cpu=19,gpu=32,gpuSource="GPU • SAMPLE",heat=53,power=82,
                ram=11.2,total=31.8,vr=3.2,vt=8,down=24.1,up=2.6,ping=3,
                net="Sample adapter",health="Sample data",driveNames=new[]{"System volume","Data volume"},
                free=new[]{340.0,640.0},size=new[]{512.0,1024.0}};
            for(int i=0;i<60;i++)form.history.Add(new Data{
                cpu=18+8*Math.Sin(i*.25)+2*Math.Cos(i*1.95),
                gpu=32+12*Math.Sin(i*.14)+3*Math.Cos(i*1.45),ram=11+i*.01,total=31.8});
            form.CreateControl();
            SaveVisual(form,output,"dashboard.png");
            form.deck=true;
            form.profiles=new[]{"Home"};
            form.tiles[6]=new Tile("CPU load","CPU load");
            form.tiles[7]=new Tile("GPU temperature","GPU temp");
            form.tiles[8]=new Tile("Clock","Clock");
            form.tiles[9]=new Tile("Memory used","Memory used");
            SaveVisual(form,output,"deck.png");
            form.deck=false;
            form.ClientSize=new Size(800,490);
            SaveVisual(form,output,"dashboard-compact.png");
            form.deck=true;
            SaveVisual(form,output,"deck-compact.png");

            form.theme=ChristmasAccent;
            form.ApplyOrbitPalette();
            form.festiveMotion=true; // deterministic samples of the actual preset renderer
            form.festivePhase=3;
            form.ClientSize=new Size(1920,550);
            form.deck=false;
            SaveVisual(form,output,"christmas-dashboard.png");
            form.deck=true;
            form.festivePhase=7;
            SaveVisual(form,output,"christmas-deck.png");
            form.ClientSize=new Size(800,490);
            SaveVisual(form,output,"christmas-deck-compact.png");
        }
    }

    static void Require(bool condition,string message){
        if(!condition)throw new InvalidOperationException(message);
    }
    static void CheckFpsSetup(){
        var fresh=ParseFpsSettings(new[]{"legacy-setting"});
        Require(!fresh.Enabled&&!fresh.Foreground&&fresh.Tool=="","Legacy config silently opted into FPS capture.");
        string tool=Path.Combine(Path.GetPathRoot(Path.GetTempPath()),"OrbitSmoke","PresentMon-2.6.1-x64.exe");
        var enabled=new FpsConfig{Enabled=true,Foreground=false,Tool=tool,Digest=new string('a',64),Apps=new[]{"Game.exe"}};
        var persisted=ParseFpsSettings(WriteFpsSettings(enabled));
        Require(persisted.Enabled&&!persisted.Foreground&&persisted.Tool==tool&&persisted.Apps.Length==1,"FPS choices did not persist.");
        var noApproval=WriteFpsSettings(enabled);noApproval[4]="";
        Require(!ParseFpsSettings(noApproval).Enabled,"Unapproved provider could auto-launch.");
        Require(NormalizeFpsApps(new[]{@"..\Game.exe",@"\\host\Game.exe","GAME.exe","game.exe","not-an-exe"}).Length==1,
            "App selection did not constrain executable basenames or remove duplicates.");
        Require(!EligibleFrameName("explorer.exe")&&!EligibleFrameName("Orbit.exe")&&EligibleFrameName("Game.exe"),"System shell was eligible.");
        var game=new FrameApp(123,"game.exe","Game",IntPtr.Zero);
        var other=new FrameApp(234,"editor.exe","Editor",IntPtr.Zero);
        Require(ChooseFrameApp(persisted,other,null,new[]{game,other})==game&&
            ChooseFrameApp(persisted,other,game,new FrameApp[0])==game&&
            ChooseFrameApp(persisted,other,null,new[]{other})==null,"Selected app target did not start, retain, or stop safely.");
        persisted.Foreground=true;
        Require(ChooseFrameApp(persisted,other,game,new[]{game})==other,"Foreground mode retained the wrong PID.");
        int pid,chain,time;
        Require(TryFrameHeader(CsvFrameFields("CPUStartQPCTime,Application,SwapChainAddress,ProcessID"),out pid,out chain,out time),
            "Known PresentMon 2.x CSV schema was not accepted.");
        var first=ReadFrameFields(CsvFrameFields("1000,\"Game, Test.exe\",foo,123"),pid,chain,time,123);
        var second=ReadFrameFields(CsvFrameFields("1200,Game.exe,foo,123"),pid,chain,time,123);
        var third=ReadFrameFields(CsvFrameFields("1400,Game.exe,foo,123"),pid,chain,time,123);
        Require(first!=null&&second!=null&&third!=null&&FrameRate(new[]{first,second,third})==5,
            "FPS was not calculated from millisecond timestamps.");
        Require(ReadFrameFields(CsvFrameFields("1500,Other.exe,foo,456"),pid,chain,time,123)==null&&
            ReadFrameFields(CsvFrameFields("NaN,Game.exe,foo,123"),pid,chain,time,123)==null,
            "Unrelated or malformed frames were accepted.");
        var official=new Uri("https://github.com/GameTechDev/PresentMon/releases/download/v2.6.1/"+PresentMonAsset);
        Require(PresentMonRedirect(official,"https://release-assets.githubusercontent.com/example").Port==443,
            "Official asset redirect was not permitted.");
        foreach(string unsafeUrl in new[]{"https://example.com/presentmon.exe","http://release-assets.githubusercontent.com/not-https","https://release-assets.githubusercontent.com:8443/x"}){
            bool rejected=false;
            try{PresentMonRedirect(official,unsafeUrl);}catch(IOException){rejected=true;}
            Require(rejected,"An unapproved download redirect was accepted.");
        }
        // Actual status lines from official 2.6.1 while PID-targeted capture succeeds without elevation.
        Require(PresentMonDiagnostic("warning: PresentMon requires elevated privilege in order to query processes that are")==FrameDiagnostic.None&&
            PresentMonDiagnostic("be listed as <unknown> and they can't be targeted by --process_name nor trigger")==FrameDiagnostic.None,
            "A benign other-account warning blocked successful FPS capture.");
        var optionError=PresentMonDiagnostic("error: unrecognized option '--not-real'.");
        var permissionError=PresentMonDiagnostic("error: access is denied");
        Require(optionError==FrameDiagnostic.UnsupportedOption&&permissionError==FrameDiagnostic.Permission&&
            DescribeFrameResult("Game.exe",-1,"",optionError,true,false).Contains("required capture option")&&
            DescribeFrameResult("Game.exe",-1,"",permissionError,true,false).Contains("Windows denied"),
            "Actual provider errors lost their diagnostics.");
        Require(DescribeFrameResult("Game.exe",FrameRate(new[]{first,second,third}),"",optionError,false,true)=="Capturing Game.exe"&&
            DescribeFrameResult("Game.exe",60,"",permissionError,false,true)=="Capturing Game.exe",
            "Valid frames did not take priority over a diagnostic.");
        string args=CaptureArguments(123);
        Require(args.Contains("--process_id 123")&&args.Contains("--no_track_gpu")&&args.Contains("--no_track_input")&&
            args.Contains("--no_track_display")&&!args.Contains("--restart_as_admin"),"Capture arguments were not scoped to one PID.");
    }

    static void CheckFpsDialog(){
        using(var owner=new Form())
        using(var form=new Orbit())
        using(var timer=new Timer{Interval=50}){
            form.fpsConfig=new FpsConfig();
            string error="FPS setup window was not exercised.";
            timer.Tick+=(s,e)=>{
                Form dialog=null;
                foreach(Form option in Application.OpenForms)if(option.Text=="FPS setup"){dialog=option;break;}
                if(dialog==null)return;
                timer.Stop();
                try{
                    Button save=null;CheckBox enable=null;CheckedListBox list=null;
                    bool download=false,find=false,browse=false;
                    foreach(Control control in dialog.Controls){
                        if(control.Text=="Download official CLI")download=true;
                        if(control.Text=="Find")find=true;
                        if(control.Text=="Browse")browse=true;
                        if(control.Text=="Save FPS setup")save=control as Button;
                        if(control is CheckBox)enable=(CheckBox)control;
                        if(control is CheckedListBox)list=(CheckedListBox)control;
                    }
                    Require(download&&find&&browse&&save!=null&&enable!=null&&list!=null&&list.Enabled&&!enable.Checked,
                        "Fresh FPS setup did not expose the novice workflow or default to opt-out.");
                    enable.Checked=true;save.PerformClick();
                    bool explains=false;
                    foreach(Control control in dialog.Controls)if(control.Text=="Choose or find PresentMon first.")explains=true;
                    Require(explains&&!form.fpsConfig.Enabled,"Invalid setup was saved instead of explaining the missing provider.");
                    error=null;
                }catch(Exception ex){error=ex.Message;}
                finally{dialog.Close();}
            };
            timer.Start();
            form.ConfigureFps(owner);
            Require(error==null,error);
        }
    }

    static void CheckRuntimeWork(){
        using(var form=new Orbit()){
            form.deck=true;form.bank=0;form.checkOrbitUpdates=false;form.gpuMode=3;
            form.profiles=new[]{"Home","Live"};form.tiles=EmptyPage().Concat(EmptyPage()).ToArray();
            for(int i=0;i<form.tiles.Length;i++)form.tiles[i]=new Tile();
            form.tiles[0]=new Tile("Open file or app","Launcher");
            Require(form.NeededReadings(true)==Reading.None,"A launcher-only Deck requested telemetry.");
            form.tiles[24]=new Tile("CPU load","CPU");
            form.tiles[25]=new Tile("Clock","Time");
            form.tiles[26]=new Tile("Live FPS","FPS");
            form.Show();
            try{
                Application.DoEvents();
                Require(form.readPlan!=null&&form.readPlan.Mask==Reading.None,"The collector did not start idle.");
                form.bank=1;form.RefreshWork();
                Require(form.NeededReadings(true)==(Reading.Cpu|Reading.Fps),"Deck requested unrelated telemetry.");
                Require(form.readPlan.Mask==Reading.Cpu&&form.frameDemand.Tool=="","Unconfigured capture was not opt-in.");
                var timeout=System.Diagnostics.Stopwatch.StartNew();
                while(form.d.cpu<0&&timeout.ElapsedMilliseconds<8000){
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(20);
                }
                Require(form.d.cpu>=0,"The active Deck CPU widget did not receive a real Windows sample.");
                form.WindowState=FormWindowState.Minimized;
                form.RefreshWork();
                Require(form.readPlan.Mask==Reading.None,"Minimizing did not pause the collector.");
                form.WindowState=FormWindowState.Normal;
                form.bank=1;form.RefreshWork();
                Require(form.readPlan.Mask==Reading.Cpu,"Restoring did not resume the widget.");
                form.bank=0;form.RefreshWork();
                Require(form.readPlan.Mask==Reading.None,"Changing to a launcher page did not pause the collector.");
                var retained=new Bitmap(8,8);
                form.tiles[0].icon="active-icon.png";
                form.images["active-icon.png"]=retained;
                form.images["old-icon.png"]=new Bitmap(8,8);
                form.PruneImages();
                Require(form.images.Count==1&&form.images["active-icon.png"]==retained,"Unused Deck icons were not evicted.");
            }finally{form.Close();}
        }
    }

    static void CheckDeckPages(){
        using(var form=new Orbit()){
            var old=EmptyPage().Concat(EmptyPage()).Concat(EmptyPage()).ToArray();
            old[2*DeckPageSize]=new Tile("Website","Example","https://example.com");
            form.MigrateDeckPages(new[]{"Home","Page 2","Studio"},old);
            Require(form.profiles.SequenceEqual(new[]{"Home","Studio"}),"Migration did not drop only the empty placeholder.");
            Require(form.tiles[DeckPageSize].label=="Example","Migration did not preserve the configured button.");
            form.profiles=new[]{"Home","Studio","Research"};
            form.tiles=form.tiles.Concat(EmptyPage()).ToArray();
            var saved=form.EncodeDeckPages().ToArray();
            form.profiles=new[]{"Home"};form.tiles=EmptyPage();
            form.ReadDeckPages(saved);
            Require(form.profiles.Length==3&&form.profiles[2]=="Research"&&form.tiles[DeckPageSize].label=="Example",
                "The versioned format did not restore the added page and existing button.");
            form.profiles=Enumerable.Range(1,DeckPageLimit).Select(i=>"Page "+i).ToArray();
            form.tiles=Enumerable.Range(0,DeckPageLimit).SelectMany(i=>EmptyPage()).ToArray();
            form.deck=true;form.editing=true;form.bank=DeckPageLimit-1;
            form.ClientSize=new Size(740,490);
            var footer=form.FooterLayout();
            Require(footer.First<=form.bank&&footer.First+footer.Tabs.Length>form.bank,
                "The active tab was not visible in the compact overflow strip.");
            Require(footer.Add.Right<=footer.Rename.Left&&footer.Rename.Right<=footer.Hint.Left,
                "Compact footer controls overlap.");
            Require(form.HeaderButton(3).Right<form.SettingsButton().Left&&
                form.SettingsButton().Right<form.HeaderClockBounds().Left,"Deck Edit must precede the gear and clock.");
            var area=new Rectangle(-1920,-160,1000,300);
            var control=SpoonerReturnBounds(area,new Size(245,52));
            Require(area.Contains(control)&&control.Bottom==area.Bottom,"Spooner return control did not sit flush inside the chosen display.");
        }
    }

    static void CheckHardwareIdentity(){
        var sockets=new[]{new CpuIdentity(" Sample(R) Compute    8-Core Processor @ 4.00GHz ",8,16),
            new CpuIdentity("Sample Compute 8-Core Processor",8,16)};
        var cpu=ResolveCpu(sockets);
        Require(cpu.Model=="Sample Compute"&&cpu.Cores==16&&cpu.Threads==32,"CPU model/topology did not normalize.");
        var generic=ResolveCpu(new[]{sockets[0],new CpuIdentity("Different model",8,0)});
        Require(generic.Model==""&&generic.Threads==0&&ResolveCpu(new CpuIdentity[0]).Model=="",
            "Unknown or mixed CPU identity was presented as a single model.");

        var roots=new[]{"C:\\","D:\\","E:\\","F:\\","G:\\"};
        var partition=new PartitionIdentity{Letter="c",Number=0,GptType=basicDataGpt.ToString(),Online=true};
        var disk=new DiskIdentity{Number=0,Style=2,Bus=17,Model="Example  NVMe Disk Device",Online=true};
        var parts=new[]{partition,
            new PartitionIdentity{Letter="D",Number=1,MbrType=7,Online=true},
            new PartitionIdentity{Letter="D",Number=0,GptType=basicDataGpt.ToString(),Online=true},
            new PartitionIdentity{Letter="E",Number=2,GptType=basicDataGpt.ToString(),Online=true},
            new PartitionIdentity{Letter="F",Number=0,GptType="AF9B60A0-1431-4F62-BC68-3311714A69AD",Online=true},
            new PartitionIdentity{Letter="G",Number=9,GptType=basicDataGpt.ToString(),Online=true}};
        var disks=new[]{disk,new DiskIdentity{Number=1,Style=1,Bus=11,Model="Second",Online=true},
            new DiskIdentity{Number=2,Style=2,Bus=8,Model="RAID disk",Online=true}};
        var models=ResolveDisks(roots,parts,disks);
        Require(models.Count==1&&models["C"]=="Example"&&DriveCaption(roots[0],models["C"])=="C:   Example",
            "Drive model was not matched to a unique direct disk.");
        Require(DriveCaption(roots[1],"")=="D:"&&ResolveDisks(roots,new PartitionIdentity[0],disks).Count==0,
            "Ambiguous or missing volume did not fall back to a bare drive label.");
        Require(ResolveDisks(roots,new[]{partition},new[]{disk,disk}).Count==0,
            "Duplicate disk numbers must not be considered a match.");
        disk.Bus=16;
        Require(ResolveDisks(roots,parts,disks).Count==0,"Storage Spaces must fall back to drive labels.");
        var nvidia=new Data{gpuSource="GPU • NVIDIA",gpuModel="Example GPU"};
        var windows=new Data{gpuSource="GPU • WINDOWS",gpuModel="Do not use"};
        Require(GpuHeading(nvidia).Contains("Example GPU")&&GpuHeading(windows)=="GPU  /  WINDOWS",
            "GPU name did not stay scoped to the actual telemetry provider.");
    }

    static void CheckSpoonerDetection(){
        string temp=Path.Combine(Path.GetTempPath(),"Orbit-spooner-smoke-"+Guid.NewGuid().ToString("N"));
        try{
            var versions=new[]{"SpoonerSystems-Beta-0.1.47","SpoonerSystems-Beta-0.1.74","SpoonerSystems-Beta-0.1.74 (copy)"};
            var files=versions.Select(v=>Path.Combine(temp,v,"bin",SpoonerExe)).ToArray();
            foreach(var file in files){Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllBytes(file,new byte[0]);}
            Require(PreferredSpoonerCopy(new[]{files[0],files[1]})==files[1],"Detection chose a stale Spooner package.");
            Require(PreferredSpoonerCopy(files)==null,"Tied newest Spooner packages should require a user choice.");
            var package=Directory.GetParent(Path.GetDirectoryName(files[0])).FullName;
            File.WriteAllText(Path.Combine(package,"VERSION"),"0.1.76");
            Require(PreferredSpoonerCopy(files)==files[0],"Installed package VERSION did not override the older folder name.");
        }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
    }

    static void CheckFestiveTheme(){
        Require(ChristmasAccent==5&&!ShouldAdvanceFestive(false,true,true)&&
            !ShouldAdvanceFestive(true,false,true)&&!ShouldAdvanceFestive(true,true,false)&&
            ShouldAdvanceFestive(true,true,true),"Festive animation escaped the opt-in/visible/reduced-motion gates.");
        Require(FestiveBulbAlpha(1,0,false)==FestiveBulbAlpha(1,8,false)&&
            FestiveBulbAlpha(1,0,true)!=FestiveBulbAlpha(1,8,true)&&
            Enumerable.Range(0,FestivePhaseCount).All(phase=>FestiveBulbAlpha(0,phase,true)>0&&
                FestiveBulbAlpha(0,phase,true)<255),"Festive motion did not remain a gentle shimmer.");
        using(var form=new Orbit()){
            form.theme=ChristmasAccent;form.ApplyOrbitPalette();
            foreach(int width in new[]{740,800,1120,1920,2560}){
                form.ClientSize=new Size(width,550);
                var strip=form.FestiveStripBounds();
                Require(!strip.IsEmpty&&strip.X>=form.UiMargin+form.BrandReserve&&strip.Right<form.W&&
                    strip.Y>=form.HeaderTop+form.HeaderHeight&&strip.Bottom<=form.HeaderBottom,
                    "Festive lights overlap brand, navigation, or content at width "+width+".");
            }
            form.ClientSize=new Size(1000,550);
            var bounds=form.FestiveStripBounds();
            using(var background=new Bitmap(form.W,form.HeaderBottom))
            using(var animated=new Bitmap(form.W,form.HeaderBottom))
            using(var first=Graphics.FromImage(background))
            using(var next=Graphics.FromImage(animated)){
                first.Clear(form.BackColor);next.Clear(form.BackColor);
                form.festiveMotion=true;
                form.g=first;
                form.festivePhase=0;form.DrawFestiveStrip(bounds);
                form.g=next;
                form.festivePhase=5;form.DrawFestiveStrip(bounds);
                form.g=null;
                bool changed=false;
                for(int y=0;y<form.HeaderBottom;y++)
                    for(int x=0;x<form.W;x++)
                        if(background.GetPixel(x,y)!=animated.GetPixel(x,y)){
                            Require(bounds.Contains(x,y),"Decorative repaint escaped its dirty rectangle.");
                            changed=true;
                        }
                Require(changed,"The Christmas phase shift did not change the painted string lights.");
            }
            form.theme=4;form.ApplyOrbitPalette();
            Require(!form.ChristmasTheme&&!form.festiveMotion&&form.festivePhase==0&&
                form.gold==C("EBC452")&&form.BackColor==C("0C101C")&&form.panel==C("141827"),
                "Switching back did not restore the original Gold preset.");
        }
    }

    static void SaveVisual(Orbit form,string output,string name){
        using(var bitmap=new Bitmap(form.ClientSize.Width,form.ClientSize.Height)){
            using(var graphics=Graphics.FromImage(bitmap)){
                graphics.Clear(form.BackColor);
                form.OnPaint(new PaintEventArgs(graphics,new Rectangle(Point.Empty,form.ClientSize)));
            }
            int painted=0,total=0;
            var colors=new System.Collections.Generic.HashSet<int>();
            int background=form.BackColor.ToArgb();
            for(int y=8;y<bitmap.Height;y+=11)
                for(int x=8;x<bitmap.Width;x+=11){
                    int argb=bitmap.GetPixel(x,y).ToArgb();
                    colors.Add(argb);
                    if(argb!=background)painted++;
                    total++;
                }
            if(colors.Count<5||painted<total/4)
                throw new InvalidOperationException("The render was blank or incomplete: "+name);
            bitmap.Save(Path.Combine(output,name),ImageFormat.Png);
        }
    }
}
