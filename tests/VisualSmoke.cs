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
        CheckDisplayRetention();
        CheckDeckTouchProtection();
        CheckFullscreenShell();
        CheckGraphMotion();
        if(args.Length>0&&args[0]=="--deck-only"){
            CheckDeckAppearance();CheckDeckDrag();CheckDeckPages();CheckDeckPageRemoval();CheckEmptyDeckTiles();CheckDeckTileOperations();CheckDeckAccessibility();CheckDeckRecoveryIntegration();CheckDeckPresets();CheckButtonPresets();CheckDeckAppearanceP1();CheckImportedIcons();CheckImportedIconEditor();CheckDeckNavigation();
            Console.WriteLine("Deck checks passed");return;
        }
        CheckFpsDialog();
        string output=args.Length>0?args[0]:"preview";
        Directory.CreateDirectory(output);
        CheckRuntimeWork();
        CheckDashboardWidgets(output);
        CheckAdvancedSensors(output);
        CheckDeckPages();
        CheckDeckPageRemoval(output);
        CheckDeckPresets(output);
        CheckDeckAppearance();
        CheckEmptyDeckTiles();
        CheckDeckDrag();
        CheckDeckTileOperations();
        CheckDeckAccessibility();
        CheckDeckRecoveryIntegration();
        CheckButtonPresets();
        CheckHardwareIdentity();
        CheckFestiveTheme();
        CheckFestiveSettings();
        CheckLiveAppearance();
        CheckCustomAppearanceEditor(output);
        CheckSpoonerDetection();
        CheckSpoonerHeaderNavigation(output);
        CheckSpoonerReturnVisibilityRegression();
        CheckSpoonerReturnNativeZOrder();
        CheckSpoonerTaskSwitch();
        CheckSpoonerPlacementCustomization();
        CheckVersionBadge(output);
        CheckDeckButtonEditor(output);
        CheckDeckAppearanceP1(output);CheckImportedIcons();CheckImportedIconEditor(output);
        CheckDeckNavigation(output);
        CheckBrandedDialogs(output);
        CheckOrbitHotkeys();
        CheckDashboardCorners();
        CheckDashboardFpsFooter();
        CheckDeckArtworkBudget();
        CheckHeaderClockSizing();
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
            SaveSpoonerPlacementPreview(form,output,new Size(2560,720),"spooner-return-placement.png");
            SaveSpoonerPlacementPreview(form,output,new Size(1920,540),"spooner-return-placement-compact.png");
            form.fpsText="51 FPS";
            SaveVisual(form,output,"dashboard-fps-live.png");
            form.fpsText="N/A";
            form.ClientSize=new Size(2560,720);
            SaveVisual(form,output,"dashboard-2560x720.png");
            form.ClientSize=new Size(1920,550);
            form.checkedVersion=OrbitVersionState.Current;
            SaveVisual(form,output,"version-current.png");
            form.checkedVersion=OrbitVersionState.Outdated;
            form.orbitUpdate=new OrbitRelease{Tag="v0.5.3-beta",Digest=new string('c',64)};
            SaveVisual(form,output,"version-outdated.png");
            form.ClientSize=new Size(740,480);
            SaveVisual(form,output,"version-outdated-compact.png");
            form.ClientSize=new Size(1920,550);
            form.checkedVersion=OrbitVersionState.NotChecked;form.orbitUpdate=null;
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
            form.ClientSize=new Size(2560,720);
            form.tiles[0].alignment=TileAlignment.Top;
            form.tiles[0].subtitle="Media";
            form.tiles[1].alignment=TileAlignment.Center;
            form.tiles[2].textColor=Color.PaleTurquoise.ToArgb();
            SaveVisual(form,output,"deck-2560x720.png");
            form.editing=true;
            SaveVisual(form,output,"deck-2560x720-edit.png");

            form.editing=false;
            form.theme=FestiveAccent;
            form.ApplyOrbitPalette();
            form.festiveMotion=true;
            form.festivePhase=3;
            form.ClientSize=new Size(1920,550);
            form.deck=false;
            SaveVisual(form,output,"festive-dashboard.png");
            form.deck=true;
            form.festivePhase=7;
            SaveVisual(form,output,"festive-deck.png");
            form.deck=false;form.ClientSize=new Size(2560,720);
            for(int phase=0;phase<8;phase++){
                form.festivePhase=phase*3;
                SaveVisual(form,output,"festive-twinkle-"+phase+".png");
            }
            form.ClientSize=new Size(1920,550);form.deck=true;
            form.editing=true;
            SaveVisual(form,output,"festive-deck-edit.png");
            form.editing=false;
            form.ClientSize=new Size(800,490);
            SaveVisual(form,output,"festive-deck-compact.png");
        }
    }

    static void Require(bool condition,string message){
        if(!condition)throw new InvalidOperationException(message);
    }
    static void CheckFpsSetup(){
        var fresh=ParseFpsSettings(new[]{"legacy-setting"});
        Require(!fresh.Enabled&&!fresh.Foreground&&fresh.Tool=="","Legacy config silently opted into FPS capture.");
        var selectedWithoutProvider=new FpsConfig{Apps=new[]{"Game.exe"}};
        var savedOff=ParseFpsSettings(WriteFpsSettings(selectedWithoutProvider));
        Require(!savedOff.Enabled&&savedOff.Tool==""&&savedOff.Apps.SequenceEqual(new[]{"Game.exe"}),
            "A remembered game silently enabled FPS without an approved provider.");
        Require(FpsSaveCaption(false)=="Save with FPS off"&&FpsSaveCaption(true)=="Enable and save FPS"&&
            FpsSetupGuidance(false,false,false,false,1).Contains("Tracking is OFF")&&
            FpsSetupError(true,false,false,false,1).Contains("PresentMon required")&&
            FpsSetupError(true,true,false,false,1).Contains("missing")&&
            FpsSetupError(true,true,true,false,0).Contains("Select")&&
            FpsSetupError(true,true,true,false,1)==""&&FpsSetupError(true,true,true,true,0)=="",
            "FPS setup failed to distinguish disabled, provider missing, target missing, and ready states.");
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
                    Button save=null;CheckBox enable=null;CheckedListBox list=null;Label status=null;
                    bool download=false,find=false,browse=false;
                    foreach(Control control in dialog.Controls){
                        if(control.Text=="Download official CLI")download=true;
                        if(control.Text=="Find")find=true;
                        if(control.Text=="Browse")browse=true;
                        if(control.Name=="FpsSave")save=control as Button;
                        if(control.Name=="FpsSetupStatus")status=control as Label;
                        if(control is CheckBox)enable=(CheckBox)control;
                        if(control is CheckedListBox)list=(CheckedListBox)control;
                    }
                    Require(download&&find&&browse&&save!=null&&status!=null&&enable!=null&&list!=null&&list.Enabled&&!enable.Checked&&
                        save.Text=="Save with FPS off"&&status.Text.Contains("Tracking is OFF"),
                        "Fresh FPS setup did not clearly expose the disabled state or default to opt-out.");
                    list.Items.Add(new FrameApp(0,"Game.exe","Synthetic game",IntPtr.Zero),false);
                    list.SetItemChecked(list.Items.Count-1,true);
                    Require(save.Text=="Save with FPS off"&&status.Text.Contains("Tracking is OFF")&&!form.fpsConfig.Enabled&&
                        form.FpsCaption().Contains("PRESENTMON REQUIRED"),
                        "Selecting a game without a provider gave the misleading impression FPS started.");
                    enable.Checked=true;
                    Require(save.Text=="Enable and save FPS"&&status.Text.Contains("PresentMon required"),
                        "Enabling FPS didn't guide the user to the missing provider.");
                    save.PerformClick();
                    Require(status.Text.Contains("PresentMon required")&&!form.fpsConfig.Enabled,
                        "Invalid setup was saved instead of explaining the missing provider.");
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
                CheckDeckGif(form);
                form.PreviewAppearance(FestiveAccent,null);
                form.festiveMotion=true;form.RefreshFestiveTimer();
                Require(form.festiveTimer.Enabled,"Visible FESTIVE did not start its light timer.");
                int phase=form.festivePhase;
                var festiveWait=System.Diagnostics.Stopwatch.StartNew();
                while(form.festivePhase==phase&&festiveWait.ElapsedMilliseconds<1800){
                    Application.DoEvents();System.Threading.Thread.Sleep(20);
                }
                Require(form.festivePhase!=phase,"Actual light timer did not advance.");
                form.WindowState=FormWindowState.Minimized;form.RefreshWork();
                Require(!form.festiveTimer.Enabled,"Minimized FESTIVE kept animating.");
                form.WindowState=FormWindowState.Normal;form.RefreshWork();
                Require(form.festiveTimer.Enabled,"Restored FESTIVE did not resume.");
                form.festiveMotion=false;form.RefreshFestiveTimer();
                Require(!form.festiveTimer.Enabled,"Reduced-motion FESTIVE kept animating.");
                form.PreviewAppearance(4,null);
                Require(!form.festiveTimer.Enabled,"Non-festive palette kept animating.");
                Console.WriteLine("FESTIVE real timer, minimize, resume, and reduced-motion gates passed.");

            }finally{form.Close();}
        }
    }

    static void CheckDeckGif(Orbit form){
        string temp=Path.Combine(Path.GetTempPath(),"OrbitGifSmoke-"+Guid.NewGuid().ToString("N")+".gif");
        string png=Path.ChangeExtension(temp,".png");
        Action<Color> savePng=color=>{
            using(var bitmap=new Bitmap(96,96))
            using(var graphics=Graphics.FromImage(bitmap)){
                graphics.Clear(color);bitmap.Save(png,ImageFormat.Png);
            }
        };
        try{
            savePng(Color.LimeGreen);
            File.WriteAllBytes(temp,new byte[]{0x47,0x49,0x46,0x38,0x39,0x61,0x01,0x00,0x01,0x00,0x80,0x00,0x00,0xff,0x00,0x00,0x00,0x00,0xff,0x21,0xff,0x0b,0x4e,0x45,0x54,0x53,0x43,0x41,0x50,0x45,0x32,0x2e,0x30,0x03,0x01,0x00,0x00,0x00,0x21,0xf9,0x04,0x04,0x04,0x00,0x00,0x00,0x2c,0x00,0x00,0x00,0x00,0x01,0x00,0x01,0x00,0x00,0x02,0x02,0x44,0x01,0x00,0x21,0xf9,0x04,0x04,0x06,0x00,0x00,0x00,0x2c,0x00,0x00,0x00,0x00,0x01,0x00,0x01,0x00,0x00,0x02,0x02,0x4c,0x01,0x00,0x3b});
            using(var probe=ReadDeckArt(temp,DeckArtBudget)){
                Require(probe!=null&&probe.IsMoving&&probe.Delays.Length==2,"A two-frame GIF did not decode.");
                var frame=probe.Frame;probe.Advance(50);
                Require(probe.Frame!=frame&&probe.Next>50,"GIF frame did not advance or preserve its delay.");
            }
            using(var still=ReadDeckArt(temp,DeckArtBudget,false))
                Require(still!=null&&!still.IsMoving,"Per-tile still mode must use the first frame only.");
            using(var still=ReadDeckArt(temp,6))
                Require(still!=null&&!still.IsMoving,"GIFs above the budget must use the first frame when it fits.");
            form.tiles[0]=new Tile("Website","Example","https://example.com",temp);
            form.tiles[1]=new Tile("Website","Static artwork","https://example.com",png);
            form.InvalidateDeckMedia();form.RefreshWork();
            var wait=System.Diagnostics.Stopwatch.StartNew();
            while((form.FindDeckArt(form.tiles[0])==null||form.FindDeckArt(form.tiles[1])==null)&&wait.ElapsedMilliseconds<7500){
                Application.DoEvents();System.Threading.Thread.Sleep(20);form.RefreshWork();
            }
            Require(form.deckAnimationTimer!=null&&form.deckAnimationTimer.Enabled,
                "The visible Deck did not schedule its GIF.");
            form.RunOrbitDialog(()=>{
                Require(!form.deckAnimationTimer.Enabled,"An open dialog did not pause the GIF timer.");
            });
            Require(form.deckAnimationTimer.Enabled,"Closing the dialog did not resume its GIF.");
            Require(form.FindDeckArt(form.tiles[1])!=null,"The static Deck artwork did not load.");
            Func<int,Color> firstPixel=slot=>{
                using(var sample=new Bitmap(form.ClientSize.Width,form.ClientSize.Height))
                using(var graphics=Graphics.FromImage(sample)){
                    form.OnPaint(new PaintEventArgs(graphics,form.ClientRectangle));
                    var art=MeasureTile(form.Cell(slot),form.tiles[slot],false).Art;
                    return sample.GetPixel(art.Left+art.Width/2,art.Top+art.Height/2);
                }
            };
            Color warmGif=firstPixel(0),warmPng=firstPixel(1);
            Require(warmGif.ToArgb()!=form.panel.ToArgb()&&warmPng.G>warmPng.R+45,"Reference frame missed synthetic artwork.");
            var gifObject=form.FindDeckArt(form.tiles[0]);
            var pngObject=form.FindDeckArt(form.tiles[1]);
            for(int pass=0;pass<4;pass++){
                form.HandleHeaderClick(form.HeaderButton(0).Location);
                Require(!form.deck&&form.deckAnimationTimer!=null&&!form.deckAnimationTimer.Enabled,
                    "Dashboard did not suspend GIF animation.");
                form.HandleHeaderClick(form.HeaderButton(1).Location);
                // Deliberately no DoEvents or wait: test the first Deck paint.
                Require(form.deck&&form.FindDeckArt(form.tiles[0])==gifObject&&form.FindDeckArt(form.tiles[1])==pngObject&&
                    firstPixel(0).ToArgb()==warmGif.ToArgb()&&firstPixel(1).ToArgb()==warmPng.ToArgb(),
                    "Warm Deck return flashed a placeholder instead of the last GIF frame or PNG.");
            }
            form.ShowDeckPage(1);form.ShowDeckPage(0);
            Require(firstPixel(1).ToArgb()==warmPng.ToArgb(),"Changing Deck pages discarded a warm cache entry.");
            form.WindowState=FormWindowState.Minimized;form.RefreshWork();
            Require(!form.deckAnimationTimer.Enabled&&form.FindDeckArt(form.tiles[0])==gifObject,
                "Minimizing did not stop animation while retaining warm artwork.");
            form.WindowState=FormWindowState.Normal;form.deck=false;form.RefreshWork();
            savePng(Color.OrangeRed);
            File.SetLastWriteTimeUtc(png,DateTime.UtcNow.AddMinutes(2));
            form.HandleHeaderClick(form.HeaderButton(1).Location);
            wait.Restart();
            while((form.FindDeckArt(form.tiles[1])==pngObject||form.FindDeckArt(form.tiles[1])==null)&&wait.ElapsedMilliseconds<7500){
                Application.DoEvents();System.Threading.Thread.Sleep(20);form.RefreshWork();
            }
            var newPng=firstPixel(1);
            Require(newPng.R>newPng.G+45,"An updated artwork file did not replace the warm bitmap.");
            form.HandleHeaderClick(form.HeaderButton(0).Location);
            File.Delete(png);
            form.HandleHeaderClick(form.HeaderButton(1).Location);
            wait.Restart();
            while(form.FindDeckArt(form.tiles[1])!=null&&wait.ElapsedMilliseconds<7500){
                Application.DoEvents();System.Threading.Thread.Sleep(20);form.RefreshWork();
            }
            Require(form.FindDeckArt(form.tiles[1])==null,"Deleted artwork stayed cached instead of falling back.");
        }finally{File.Delete(temp);File.Delete(png);}
    }

    static void CheckDeckArtworkBudget(){
        using(var form=new Orbit()){
            int half=DeckArtBudget/2;
            const string active=@"SC:\active.png",cold=@"SC:\cold.png",fresh=@"SC:\fresh.png";
            using(var placeholder=new Bitmap(1,1)){
                form.deckArtCache.Add(active,new DeckArt{Image=new Bitmap(placeholder),Cost=half,LastUse=2});
                form.deckArtCache.Add(cold,new DeckArt{Image=new Bitmap(placeholder),Cost=half,LastUse=1});
            }
            form.deckArtCost=DeckArtBudget;form.deckArtActive.Add(active);form.deckArtActive.Add(fresh);
            form.RequestDeckArt(new[]{active,fresh});
            Require(form.deckArtCache.ContainsKey(active)&&!form.deckArtCache.ContainsKey(cold)&&
                form.deckArtCost+form.requestedMedia.Budget<=DeckArtBudget,
                "Deck cache evicted the active tile or exceeded its decoded/pending budget.");
            form.DisposeDeckMedia();
            Require(form.deckArtCache.Count==0&&form.deckArtCost==0,"Closing did not release cached Deck bitmaps.");
        }
    }

    static void CheckHeaderClockSizing(){
        using(var form=new Orbit()){
            foreach(int width in new[]{740,800,1000,1120,1440,2560}){
                form.ClientSize=new Size(width,720);
                var date=form.HeaderDatePart();var time=form.HeaderTimePart();
                using(var df=new Font("Segoe UI",form.HeaderDateSize,FontStyle.Bold,GraphicsUnit.Pixel))
                using(var tf=new Font("Segoe UI",form.HeaderTimeSize,FontStyle.Bold,GraphicsUnit.Pixel)){
                    const TextFormatFlags flags=TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
                    var bounds=new Size(int.MaxValue,100);
                    int dateWidth=TextRenderer.MeasureText("WED SEP 30",df,bounds,flags).Width;
                    int timeWidth=TextRenderer.MeasureText("23:59:59",tf,bounds,flags).Width;
                    Require(dateWidth<=date.Width&&timeWidth<=time.Width&&
                        !date.IntersectsWith(time)&&!time.IntersectsWith(form.UpdateButton())&&
                        !date.IntersectsWith(form.SettingsButton()),
                        "The clock did not fit at "+width+": date "+dateWidth+"/"+date.Width+", time "+
                        timeWidth+"/"+time.Width+"; bounds "+date+" / "+time+" / "+form.UpdateButton()+" / "+form.SettingsButton());
                }
                form.deck=true;
                Require(date==form.HeaderDatePart()&&time==form.HeaderTimePart(),"Switching pages moved the clock or date.");
                form.deck=false;
            }
        }
    }

    static void CheckEmptyDeckTiles(){
        using(var form=new Orbit()){
            form.ClientSize=new Size(1280,720);
            form.deck=true;form.bank=0;form.tiles=EmptyPage();
            var cell=form.Cell(0);
            var inside=Rectangle.Inflate(cell,-4,-4);
            using(var bitmap=new Bitmap(form.ClientSize.Width,form.ClientSize.Height)){
                using(var graphics=Graphics.FromImage(bitmap)){
                    form.OnPaint(new PaintEventArgs(graphics,new Rectangle(Point.Empty,bitmap.Size)));
                    int plain=form.panel.ToArgb();
                    for(int y=inside.Top;y<inside.Bottom;y++)for(int x=inside.Left;x<inside.Right;x++)
                        Require(bitmap.GetPixel(x,y).ToArgb()==plain,"A normal-mode blank tile has a label or icon.");
                    Require(!form.CanEditTile(MouseButtons.Left)&&form.CanEditTile(MouseButtons.Right),
                        "Normal clicks must not edit; deliberate right-click should still work.");
                    form.editing=true;
                    form.OnPaint(new PaintEventArgs(graphics,new Rectangle(Point.Empty,bitmap.Size)));
                    Require(form.CanEditTile(MouseButtons.Left),"A tap in Edit mode must add the button.");
                    bool affordance=false;
                    for(int y=inside.Top;y<inside.Bottom&&!affordance;y++)for(int x=inside.Left;x<inside.Right;x++)
                        if(bitmap.GetPixel(x,y).ToArgb()!=plain){affordance=true;break;}
                    Require(affordance,"Edit mode did not render the add affordance.");
                }
            }
        }
    }

    sealed class PassiveTestWindow:Form{
        protected override bool ShowWithoutActivation{get{return true;}}
        public PassiveTestWindow(Rectangle bounds){
            ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
            FormBorderStyle=FormBorderStyle.None;Bounds=bounds;
        }
    }
    static void CheckDisplayRetention(){
        var main=new Rectangle(0,0,2560,1440);
        var selected=new Rectangle(0,1440,2560,720);
        var left=new Rectangle(-1440,-551,1440,2560);
        Require(PinnedBounds(main,selected,selected,true)==selected,"Fullscreen did not return to the chosen monitor.");
        Require(PinnedBounds(selected,left,left,true)==left,"Negative-origin monitor was lost.");
        var normal=new Rectangle(140,1500,900,500);
        Require(PinnedBounds(normal,selected,selected,false)==normal,"Window on the selected monitor moved.");
        Require(selected.Contains(PinnedBounds(main,selected,selected,false)),"Windowed recovery escaped the selected monitor.");
        var screen=SystemInformation.VirtualScreen;
        var off=new Rectangle(screen.Left-1800,screen.Top-900,800,480);
        var button=new Rectangle(off.Left+340,off.Top+10,184,34);
        using(var companion=new PassiveTestWindow(off))
        using(var other=new PassiveTestWindow(new Rectangle(off.Left-850,off.Y,800,480))){
            companion.Show();other.Show();
            Require(SpoonerReturnWindow.ReturnAreaVisible(companion.Handle,button,IntPtr.Zero),"Unrelated window hid the return control.");
            other.Bounds=off;
            Require(!SpoonerReturnWindow.ReturnAreaVisible(companion.Handle,button,IntPtr.Zero),"Return control covered another window.");
            bool overlayAbove;
            Require(SpoonerReturnWindow.ReturnAreaVisible(companion.Handle,button,other.Handle,out overlayAbove)&&overlayAbove,
                "Return control above the companion must not obscure itself.");
            other.Hide();
            Require(SpoonerReturnWindow.ReturnAreaVisible(companion.Handle,button,other.Handle,out overlayAbove)&&!overlayAbove,
                "Return control did not recover after the temporary cover.");
        }
        Console.WriteLine("Display and companion visibility checks passed.");
    }
    static void CheckFullscreenShell(){
        var main=new Rectangle(0,0,1920,1080);
        var secondary=new Rectangle(0,1080,1920,720);
        var work=new Rectangle(0,1080,1920,672);
        var left=new Rectangle(-1280,-200,1280,1024);
        Require(FullscreenShellEligible(true,true,true,false,secondary,secondary)&&
            FullscreenShellEligible(true,true,true,false,left,left),
            "Fullscreen shell mark failed on secondary/negative-origin displays.");
        Require(!FullscreenShellEligible(false,true,true,false,secondary,secondary)&&
            !FullscreenShellEligible(true,false,true,false,secondary,secondary)&&
            !FullscreenShellEligible(true,true,false,false,secondary,secondary)&&
            !FullscreenShellEligible(true,true,true,true,secondary,secondary)&&
            !FullscreenShellEligible(true,true,true,false,work,secondary)&&
            !FullscreenShellEligible(true,true,true,false,main,secondary)&&
            !FullscreenShellEligible(true,true,true,false,secondary,Rectangle.Empty),
            "Shell mark allowed windowed, hidden/minimized, closing, partial or wrong-display window.");

        var calls=new System.Collections.Generic.List<string>();
        bool available=true;
        var mark=new FullscreenShellMark((hwnd,value)=>{
            calls.Add(hwnd.ToInt64()+":"+value.ToString());return available;
        });
        var one=new IntPtr(1);var two=new IntPtr(2);
        mark.Update(one,false,false); // normal startup: do not modify taskbar
        mark.Update(one,true,false); // F11 / fullscreen startup
        mark.Update(one,true,false); // ordinary resize/location notification
        mark.Update(one,true,true);  // focus or Shell taskbar recreation
        mark.Update(one,true,false); // unchanged metrics sample
        mark.Update(one,false,false); // minimize or leave fullscreen
        mark.Update(one,false,true); // repeated notification
        mark.Update(one,true,false); // restore
        mark.ForgetDestroyedHandle();
        mark.Update(two,true,true); // new HWND
        mark.Clear(); // close
        Require(calls.SequenceEqual(new[]{"1:True","1:True","1:False","1:True","2:True","2:False"}),
            "Fullscreen lifecycle failed to re-mark focus/recreation, unmark on minimize/exit, or skip redundant calls.");

        calls.Clear();available=false;
        mark.Update(one,true,false);
        available=true;
        mark.Update(one,true,false); // retry at next real event after Explorer starts
        available=false;
        mark.Update(one,false,false); // failed clear is retried on next event
        available=true;
        mark.Update(one,false,false);
        Require(calls.SequenceEqual(new[]{"1:True","1:True","1:False","1:False"}),
            "Unavailable Shell made fullscreen marking permanent or prevented an event-driven retry.");

        // Exercise the real Windows COM boundary without requiring an interactive
        // Explorer taskbar on the hosted worker, and unmark before disposing.
        using(var dummy=new PassiveTestWindow(new Rectangle(-2000,-2000,800,480))){
            dummy.Show();
            var handle=dummy.Handle;var bounds=dummy.Bounds;
            bool top=dummy.TopMost;
            try{TryMarkShellFullscreen(handle,true);}
            finally{TryMarkShellFullscreen(handle,false);}
            Require(dummy.Handle==handle&&dummy.Bounds==bounds&&dummy.TopMost==top,
                "Shell mark rebuilt, moved, or made Orbit's window topmost.");
        }
        Console.WriteLine("Fullscreen taskbar marking checks passed.");
    }
    static void CheckGraphMotion(){
        using(var form=new Orbit()){
            form.deck=false;form.ClientSize=new Size(2560,720);
            for(int i=0;i<60;i++)form.history.Add(new Data{cpu=i%2==0?80:20,gpu=i,ram=8,total=16});
            using(var canvas=new Bitmap(form.W,form.H))
            using(var graphics=Graphics.FromImage(canvas)){
                Action paint=()=>{graphics.Clear(form.BackColor);form.OnPaint(new PaintEventArgs(graphics,form.ClientRectangle));};
                paint();
                var strip=form.graphStrip;
                Require(strip.Height>0&&strip.Height<form.H/2,"Invalid chart strip.");
                Func<int> fingerprint=()=>{
                    int code=0;
                    for(int x=strip.X;x<strip.Right;x+=3)
                        for(int y=strip.Y;y<strip.Bottom;y+=3)
                            code=unchecked(code*31+canvas.GetPixel(x,y).ToArgb());
                    return code;
                };
                int before=fingerprint();
                var first=form.history[0];
                form.history.RemoveAt(0);form.outgoing=first;
                form.history.Add(new Data{cpu=95,gpu=10,ram=9,total=16});
                form.graphPhase=0;paint();
                Require(before==fingerprint(),"Graph jumped at rollover.");
                form.graphPhase=.5f;paint();int middle=fingerprint();
                form.graphPhase=1;form.outgoing=null;paint();
                Require(middle!=before&&middle!=fingerprint(),"Graph did not render intermediate motion.");
                graphics.SetClip(strip);
                var timer=System.Diagnostics.Stopwatch.StartNew();
                for(int i=0;i<90;i++){
                    form.graphPhase=i/90f;
                    form.OnPaint(new PaintEventArgs(graphics,strip));
                }
                Console.WriteLine("Mean offscreen graph paint: "+(timer.Elapsed.TotalMilliseconds/90).ToString("F2")+" ms");
                Require(form.history.Count==60,"Animation altered sample count.");
                form.deck=true;form.RefreshGraphTimer();
                Require(!form.graphTimer.Enabled&&form.graphPhase==1,"Graph timer active outside Dashboard.");
            }
        }
    }
    static void CheckDeckDrag(){
        using(var form=new Orbit()){
            form.ClientSize=new Size(1280,720);
            form.deck=true;form.bank=0;form.profiles=new[]{"Home"};form.tiles=EmptyPage();
            var first=new Tile("Website","Example","https://example.com","synthetic.gif"){
                alignment=TileAlignment.Center,subtitle="Second line",fontSize=20,
                textColor=Color.PaleTurquoise.ToArgb(),animateGif=false};
            var other=new Tile("Clock","Timer");
            form.tiles[0]=first;form.tiles[1]=other;
            var path=Path.Combine(Path.GetTempPath(),"OrbitDragSmoke-"+Guid.NewGuid().ToString("N"));
            form.config=Path.Combine(path,"deck-pages-v3.txt");
            Action<int,int> drag=(start,end)=>{
                var from=form.Cell(start);var to=form.Cell(end);
                int x=from.Left+from.Width/2,y=from.Top+from.Height/2;
                int tx=to.Left+to.Width/2,ty=to.Top+to.Height/2;
                form.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,y,0));
                form.OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,tx,ty,0));
                if(form.editing)Require(form.dragOver==end,"Edit drag did not highlight its destination.");
                form.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,tx,ty,0));
            };
            try{
                drag(0,1);
                Require(form.tiles[0]==first&&form.tiles[1]==other&&!File.Exists(form.config),
                    "Normal-mode dragging modified the Deck.");
                form.editing=true;
                var third=new Tile("Website","Third","https://example.org","second.png");
                form.tiles[2]=third;
                var media=new Bitmap(1,1);
                form.deckArtCache.Add(DeckArtKey(first),new DeckArt{Image=media,Cost=4});
                form.deckArtCost=4;
                var startPoint=form.Cell(0).Location;var endPoint=form.Cell(2).Location;
                form.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,startPoint.X,startPoint.Y,0));
                form.OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,endPoint.X,endPoint.Y,0));
                Require(form.dragging&&form.Destination(1,0,2)==0&&form.tiles[0]==first,"Drag should preview only.");
                using(var canvas=new Bitmap(form.W,form.H))
                using(var graphics=Graphics.FromImage(canvas))form.OnPaint(new PaintEventArgs(graphics,form.ClientRectangle));
                form.CancelDrag();
                Require(!form.dragging&&!form.slideTimer.Enabled&&!File.Exists(form.config),"Cancel must discard preview.");
                drag(0,2);
                Require(form.FindDeckArt(first)==media,"Reorder cleared a cached icon.");
                Require(form.tiles[0]==other&&form.tiles[1]==third&&form.tiles[2]==first,"Insertion failed.");
                drag(2,0);
                Require(form.tiles[0]==first&&form.tiles[1]==other&&form.tiles[2]==third,"Reverse insertion failed.");
                drag(2,5);Require(form.tiles[5]==third&&form.tiles[2].kind=="","Direct move failed.");
                drag(0,1);
                Require(form.tiles[1]==first&&form.tiles[0]==other,
                    "Edit-mode drag did not swap complete occupied tiles.");
                drag(1,2);
                Require(form.tiles[2]==first&&form.tiles[1].kind=="",
                    "Edit-mode drag did not move the complete tile to the empty slot.");
                var saved=File.ReadAllLines(form.config);
                Require(saved[0]==DeckMagic,"Reordering was not saved in the current format.");
                form.ReadDeckPages(saved);
                Require(form.tiles[2].Encode()==first.Encode()&&form.tiles[0].Encode()==other.Encode(),
                    "Reordering lost the action, target, artwork, or appearance values on disk.");
            }finally{if(Directory.Exists(path))Directory.Delete(path,true);}
        }
    }

    static void CheckDeckAppearance(){
        Func<string[],string> legacyTile=args=>string.Join("|",args.Select(x=>Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(x))));
        var legacy=Tile.Decode(legacyTile(new[]{"Website","Example","https://example.com",""}));
        Require(legacy.alignment==TileAlignment.Bottom&&legacy.fontSize==0&&legacy.animateGif,"Legacy tile defaults changed.");
        legacy.alignment=TileAlignment.Top;legacy.fontSize=23;legacy.subtitle="Launch";
        legacy.textColor=Color.MediumAquamarine.ToArgb();legacy.animateGif=false;
        var restored=Tile.Decode(legacy.Encode());
        Require(restored.alignment==TileAlignment.Top&&restored.fontSize==23&&restored.subtitle=="Launch"&&
            restored.textColor==legacy.textColor&&!restored.animateGif,"Tile appearance did not round trip.");
        using(var form=new Orbit()){
            var lines=new[]{LegacyDeckMagic,"1",Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Home"))}
                .Concat(Enumerable.Repeat(legacyTile(new[]{"Website","Example","https://example.com",""}),DeckPageSize)).ToArray();
            form.ReadDeckPages(lines);
            Require(form.tiles[0].label=="Example"&&form.EncodeDeckPages().First()==DeckMagic,"Deck v2 did not migrate to v5.");
            foreach(var size in new[]{new Size(740,480),new Size(1280,720),new Size(2560,720)}){
                form.ClientSize=size;
                if(size.Width==2560)Require(form.Columns==8,"The 2560 x 720 Deck must retain its 8 x 3 grid.");
                form.deck=false;
                var controls=Enumerable.Range(0,4).Select(form.HeaderButton).Concat(new[]{form.SettingsButton()}).ToArray();
                var badge=form.UpdateButton();
                Require(badge.Width>=108&&badge.Left>form.HeaderClockBounds().Right&&
                    form.HeaderClockBounds().Left>controls[4].Right,"Version badge/clock overlaps navigation.");
                using(var canvas=new Bitmap(form.W,form.HeaderBottom))
                using(var graphics=Graphics.FromImage(canvas))form.OnPaint(new PaintEventArgs(graphics,new Rectangle(0,0,form.W,form.HeaderBottom)));
                Require(controls[3].IsEmpty&&controls[1].Right+HeaderGap==controls[2].Left&&
                    controls[2].Right+HeaderGap==controls[4].Left,"Dashboard retained an empty slot between its tabs.");
                form.HandleHeaderClick(Point.Empty);
                Require(!form.deck&&!form.editing,"The hidden Dashboard Edit slot accepted a click.");
                form.HandleHeaderClick(controls[1].Location);
                Require(form.deck&&!form.editing,"Deck did not open at the same header position.");
                var edit=form.HeaderButton(3);
                form.HandleHeaderClick(edit.Location);
                Require(form.deck&&form.editing,"Deck Edit must open the editor.");
                form.HandleHeaderClick(edit.Location);
                Require(form.deck&&!form.editing,"Done must finish editing.");
                Require(controls[0]==form.HeaderButton(0)&&controls[1]==form.HeaderButton(1)&&
                    controls[1].Right+HeaderGap==edit.Left&&edit.Right+HeaderGap==form.HeaderButton(2).Left&&
                    form.HeaderButton(2).Right+HeaderGap==form.SettingsButton().Left,
                    "Deck must keep its leading anchor and order Edit immediately after Deck.");
                form.orbitUpdate=null;
                var cells=Enumerable.Range(0,DeckPageSize).Select(form.Cell).ToArray();
                Require(cells[0].Top-form.HeaderButton(0).Bottom==14&&form.FooterLayout().Tabs[0].Top-cells.Last().Bottom==14,"Deck bar gaps must match.");
                Require(cells.All(x=>x.Width>=60&&x.Height>=48&&x.Y>=form.HeaderBottom&&x.Bottom<=size.Height-form.FooterHeight),
                    "The Deck has a clipped or too-small touch target.");
                for(int i=0;i<cells.Length;i++)for(int j=i+1;j<cells.Length;j++)
                    Require(!cells[i].IntersectsWith(cells[j]),"Deck touch targets overlap.");
                var layout=MeasureTile(cells[0],restored,false);
                Require(layout.Title.Bottom<=layout.Art.Top&&layout.Second.Top>=layout.Art.Bottom,"Edge labels overlap artwork.");
                string subtitle=restored.subtitle;
                foreach(string optional in new[]{"",subtitle}){
                    restored.subtitle=optional;
                    restored.alignment=TileAlignment.Bottom;
                    var bottom=MeasureTile(cells[0],restored,false);
                    restored.alignment=TileAlignment.Center;
                    var centered=MeasureTile(cells[0],restored,false);
                    Require(centered.Art==bottom.Art&&
                        ContainImage(centered.Art,new Size(60,30))==ContainImage(bottom.Art,new Size(60,30)),
                        "Center placement changed the icon's geometry compared to Bottom.");
                    Require(centered.Art.IntersectsWith(centered.Title)&&
                        Math.Abs((centered.Title.Top+centered.Title.Bottom)-(cells[0].Top+cells[0].Bottom))<=1,
                        "Centered text must overlay the unchanged icon.");
                    Require(optional==""?centered.Second.IsEmpty:
                        centered.Second.Top>=centered.Title.Bottom&&!centered.Art.IntersectsWith(centered.Second),
                        "The independent bottom label must remain clear of the artwork.");
                }
                restored.subtitle=subtitle;restored.alignment=TileAlignment.Top;
                var fit=ContainImage(layout.Art,new Size(60,30));
                Require(layout.Art.Contains(fit)&&Math.Abs(fit.Width-2*fit.Height)<=1,"Artwork was stretched.");
            }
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
            Require(footer.Add.Right<=footer.Manage.Left&&footer.Manage.Right<=footer.Hint.Left,
                "Compact footer controls overlap.");
            Require(form.HeaderButton(3).Right<form.SettingsButton().Left&&
                form.SettingsButton().Right<form.HeaderClockBounds().Left,"Deck Edit must precede the gear and clock.");
            var wide=new Rectangle(120,1000,2560,720);
            var preferred=new Size(240,42);
            var wideReturn=SpoonerReturnBounds(wide,preferred);
            Require(wideReturn.Size==preferred&&wide.Contains(wideReturn)&&wideReturn.Top>=wide.Top&&wideReturn.Bottom<=wide.Top+56,
                "Wide companion return did not fit the header.");
            // Newer observed header gap roughly x1838..2107 on 2560 width.
            // This is a starting position, not a guarantee for other versions.
            Require(wideReturn.Left>=wide.Left+1848&&wideReturn.Right<=wide.Left+2097,
                "Default return did not fit the newer reference header gap.");
            Require(!CompactSpoonerReturn(wideReturn,preferred),"Wide return unexpectedly compact.");
            var compact=new Rectangle(-1920,-540,1920,540);
            var compactReturn=SpoonerReturnBounds(compact,preferred);
            Require(compact.Contains(compactReturn)&&!compactReturn.IsEmpty&&CompactSpoonerReturn(compactReturn,preferred)&&compactReturn.Width>=176,
                "Compact return did not retain a usable target inside the header.");
            var highDpi=new Rectangle(-3840,0,3840,1080);
            var highDpiSize=new Size(360,63);
            var highDpiReturn=SpoonerReturnBounds(highDpi,highDpiSize);
            Require(highDpiReturn.Size==highDpiSize&&highDpi.Contains(highDpiReturn),
                "150% DPI return lost its target size.");
            Require(SpoonerReturnBounds(new Rectangle(0,0,800,480),preferred).IsEmpty&&
                SpoonerReturnBounds(new Rectangle(0,0,190,60),preferred).IsEmpty&&
                SpoonerReturnBounds(new Rectangle(0,0,2560,720),new Size(480,84)).IsEmpty,
                "Unverified/reflowed header should not be treated as a measured slot; compact fallback is chosen separately.");
            Require(SpoonerReturnFits(wide,wideReturn)&&!SpoonerReturnFits(new Rectangle(wide.Left,wide.Top,1600,wide.Height),wideReturn),
                "Clipped header slot must be rejected before choosing a visible fallback.");

        }
    }

    static void CheckDeckPageRemoval(string output=null){
        using(var form=new Orbit()){
            string path=Path.Combine(Path.GetTempPath(),"OrbitPageRemoval-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            try{
                form.config=Path.Combine(path,"deck-pages-v4.txt");
                form.ClientSize=new Size(740,490);
                form.deck=true;form.editing=true;form.bank=1;
                form.profiles=new[]{"Home","Renamed","Tools"};
                form.tiles=EmptyPage().Concat(EmptyPage()).Concat(EmptyPage()).ToArray();
                form.pageIds=new[]{Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid()};
                var ids=(Guid[])form.pageIds.Clone();
                string artwork=Path.Combine(path,"shared.gif");
                File.WriteAllText(artwork,"synthetic");
                form.tiles[0]=new Tile("Website","Kept","https://example.com",artwork){fontSize=20};
                form.tiles[DeckPageSize]=new Tile("Website","Deleted","https://example.org",artwork);
                var removed=form.DirectDeckHotkeyTarget(1);var kept=form.DirectDeckHotkeyTarget(0);
                form.hotkeyBindings[removed]=new OrbitChord(OrbitModCtrl|OrbitModShift,Keys.D3);
                form.hotkeyBindings[kept]=new OrbitChord(OrbitModCtrl|OrbitModShift,Keys.D4);
                form.hotkeyBindings["dashboard"]=new OrbitChord(OrbitModCtrl|OrbitModShift,Keys.D5);
                form.PersistDeckLayout();
                File.WriteAllLines(form.OrbitHotkeyFile,form.EncodeOrbitHotkeys(form.hotkeyBindings));
                var original=File.ReadAllLines(form.config);
                var shortcuts=File.ReadAllLines(form.OrbitHotkeyFile);
                var first=form.tiles[0].Encode();
                Action<string,Action<Form>> managerClick=(button,inspect)=>{
                    bool saw=false;
                    using(var timer=new System.Windows.Forms.Timer{Interval=30}){
                        timer.Tick+=(sender,args)=>{
                            var manager=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Name=="DeckPageManagerDialog");
                            if(manager==null)return;
                            timer.Stop();saw=true;
                            try{
                                inspect(manager);
                                if(button!=null)((Button)manager.Controls[button]).PerformClick();
                            }finally{((Button)manager.Controls["PageManagerDone"]).PerformClick();}
                        };
                        var r=form.FooterLayout().Manage;
                        var p=new Point(r.Left+r.Width/2,r.Top+r.Height/2);
                        timer.Start();
                        form.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0));
                        form.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0));
                        timer.Stop();
                    }
                    Require(saw,"Edit footer did not open Page Manager.");
                };
                Action<bool,string,int> click=(confirm,name,count)=>{
                    bool saw=false;
                    using(var nested=new System.Windows.Forms.Timer{Interval=30}){
                        nested.Tick+=(sender,args)=>{
                            var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Name=="RemoveDeckPageDialog");
                            if(dialog==null)return;
                            nested.Stop();
                            saw=dialog.Controls.OfType<Label>().Any(l=>l.Text.Contains("\""+name+"\"")&&l.Text.Contains(count+" configured button"));
                            ((Button)dialog.Controls[confirm?"ConfirmRemovePage":"CancelRemovePage"]).PerformClick();
                        };
                        managerClick("RemoveSelectedPage",manager=>{nested.Start();});
                        nested.Stop();
                    }
                    Require(saw,"Remove page confirmation did not show the selected name and count.");
                };
                form.editing=false;
                Require(form.FooterLayout().Manage.IsEmpty&&!form.CanRemoveDeckPage(),"Remove exposed in normal Deck mode.");
                form.editing=true;form.tilePointer=true;
                Require(!form.CanRemoveDeckPage()&&!form.RemoveDeckPage(ids[1]),"Removal interrupted a tile drag.");
                form.tilePointer=false;form.orbitModalDepth++;
                Require(form.orbitModalDepth!=0,"Modal guard setup failed.");
                form.orbitModalDepth--;
                click(false,"Renamed",1);
                Require(form.profiles.Length==3&&form.bank==1&&File.ReadAllLines(form.config).SequenceEqual(original)&&
                    File.ReadAllLines(form.OrbitHotkeyFile).SequenceEqual(shortcuts),"Cancel modified page or shortcuts.");
                click(true,"Renamed",1);
                Require(form.profiles.SequenceEqual(new[]{"Home","Tools"})&&form.bank==1&&
                    form.pageIds.SequenceEqual(new[]{ids[0],ids[2]})&&form.tiles[0].Encode()==first,"Removal lost another page or selected the wrong neighbor.");
                Require(File.ReadAllLines(form.config+".bak").SequenceEqual(original)&&File.Exists(artwork),"Removal lost the recovery layout or shared artwork.");
                Require(!form.hotkeyBindings.ContainsKey(removed)&&form.hotkeyBindings.ContainsKey(kept)&&
                    form.hotkeyBindings.ContainsKey("dashboard")&&!File.ReadAllLines(form.OrbitHotkeyFile).Any(row=>row.StartsWith(removed+"|")),
                    "Removal did not clear exactly the obsolete shortcut.");
                form.ReadDeckPages(File.ReadAllLines(form.config));
                Require(form.HotkeyDeckPage(kept)==0&&form.HotkeyDeckPage(removed)<0&&
                    form.ReadOrbitHotkeys(File.ReadAllLines(form.OrbitHotkeyFile)).Count==2,"Saved page IDs or hotkeys failed to reload.");
                click(true,"Tools",0);
                Require(form.bank==0&&form.profiles.SequenceEqual(new[]{"Home"})&&form.tiles[0].Encode()==first,
                    "Deleting last-position empty page did not select the preceding page.");
                Require(!form.CanRemoveDeckPage()&&!form.RemoveDeckPage(ids[0]),"Last page was removable.");
                managerClick(null,manager=>Require(!manager.Controls["RemoveSelectedPage"].Enabled&&manager.Controls["PageManagerStatus"].Text.Contains("Keep at least one page"),"Last-page guard missing from manager."));
                Require(form.profiles.Length==1,"Last page was removed.");
                Require(form.AddDeckPage("Testing"),"Could not add a page.");
                form.tiles[DeckPageSize]=new Tile("Website","Clone this","https://example.com",artwork){fontSize=22,subtitle="Caption",alignment=TileAlignment.Center,animateGif=false};
                var originalTile=form.tiles[DeckPageSize];
                var originalId=form.pageIds[1];form.hotkeyBindings[form.DirectDeckHotkeyTarget(1)]=new OrbitChord(OrbitModCtrl|OrbitModShift,Keys.D6);
                form.PersistDeckLayout();
                managerClick("DuplicateSelectedPage",manager=>{
                    if(output!=null)using(var bitmap=new Bitmap(manager.Width,manager.Height)){
                        manager.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                        bitmap.Save(Path.Combine(output,"deck-page-manager.png"),ImageFormat.Png);
                    }
                });
                Require(form.bank==2&&form.pageIds[2]!=originalId&&
                    form.tiles[2*DeckPageSize]!=originalTile&&form.tiles[2*DeckPageSize].Encode()==originalTile.Encode()&&
                    !form.hotkeyBindings.ContainsKey(form.DirectDeckHotkeyTarget(2)),"Duplicate lost independent tile appearance or copied shortcut.");
                var duplicateId=form.pageIds[2];
                managerClick("MovePageLeft",manager=>{});
                Require(form.bank==1&&form.pageIds[1]==duplicateId&&form.pageIds[2]==originalId,
                    "Moving a page did not follow its stable ID.");
                Require(form.RenameDeckPage("Moved copy")&&form.pageIds[1]==duplicateId,"Rename changed page ID.");
                Require(form.HotkeyDeckPage(PageTargetPrefix+originalId.ToString("N"))==2,"Reorder changed the original direct shortcut.");
                form.ReadDeckPages(File.ReadAllLines(form.config));form.bank=0;form.RestoreDeckSelection();
                Require(form.bank==1&&form.pageIds[form.bank]==duplicateId,"Restart did not restore selected page GUID.");
                // Force the atomic temporary layout write to fail without touching the persisted file.
                var before=File.ReadAllLines(form.config);var beforeIds=(Guid[])form.pageIds.Clone();
                Directory.CreateDirectory(form.config+".tmp");
                try{
                    Require(!form.MoveDeckPage(1)&&form.bank==1&&form.pageIds.SequenceEqual(beforeIds)&&
                        File.ReadAllLines(form.config).SequenceEqual(before),"Failed write did not preserve the previous layout.");
                }finally{Directory.Delete(form.config+".tmp");}
                form.profiles=Enumerable.Range(1,DeckPageLimit).Select(i=>"Page "+i).ToArray();
                form.pageIds=form.profiles.Select(_=>Guid.NewGuid()).ToArray();
                form.tiles=Enumerable.Range(0,DeckPageLimit).SelectMany(_=>EmptyPage()).ToArray();
                form.bank=DeckPageLimit-1;
                Require(!form.AddDeckPage("Overflow")&&!form.DuplicateDeckPage()&&!form.MoveDeckPage(1),"Page cap or boundary was ignored.");
                managerClick(null,manager=>Require(!manager.Controls["AddSelectedPage"].Enabled&&!manager.Controls["DuplicateSelectedPage"].Enabled&&!manager.Controls["MovePageRight"].Enabled,"Manager did not disable page cap/boundary actions."));
            }finally{Directory.Delete(path,true);}
        }
    }

    static void CheckDeckPresets(string output=null){
        using(var form=new Orbit()){
            string dir=Path.Combine(Path.GetTempPath(),"OrbitPresetSmoke-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try{
                form.config=Path.Combine(dir,"deck-pages-v4.txt");form.deck=true;form.editing=true;
                form.profiles=new[]{"Home"};form.pageIds=new[]{Guid.NewGuid()};form.tiles=EmptyPage();form.bank=0;
                string imagePath=Path.Combine(dir,"synthetic.gif");File.WriteAllText(imagePath,"synthetic");
                var tile=new Tile("Website","Example","https://example.com",imagePath){alignment=TileAlignment.Center,fontSize=22,
                    subtitle="Sample",textColor=Color.PaleTurquoise.ToArgb(),animateGif=false};
                form.tiles[0]=tile;form.PersistDeckLayout();
                var originalId=form.pageIds[0];string direct=form.DirectDeckHotkeyTarget(0);
                form.hotkeyBindings[direct]=new OrbitChord(OrbitModCtrl|OrbitModShift,Keys.D2);
                var presets=form.ReadDeckPresets();string error;
                Require(form.SaveSelectedDeckPreset(presets,"Sample preset",false,out error)&&presets.Count==1&&
                    presets[0].Tiles[0]!=tile&&presets[0].Tiles[0].Encode()==tile.Encode(),"Preset did not deep-copy complete tile fields.");
                Require(!form.SaveSelectedDeckPreset(presets,"Sample preset",false,out error),"Preset overwrote without approval.");
                tile.label="Changed current tile";
                Require(presets[0].Tiles[0].label=="Example","Preset retained mutable live tile.");
                Require(form.SaveSelectedDeckPreset(presets,"Sample preset",true,out error)&&presets[0].Tiles[0].label=="Changed current tile",
                    "Approved preset overwrite failed.");
                tile.label="Example";Require(form.SaveSelectedDeckPreset(presets,"Sample preset",true,out error),"Could not restore test preset.");
                Require(form.RenameDeckPreset(presets,0,"Saved page",out error)&&form.ReadDeckPresets()[0].Name=="Saved page",
                    "Preset rename was not persisted.");
                presets=form.ReadDeckPresets();
                var before=File.ReadAllLines(form.DeckPresetFile);
                Directory.CreateDirectory(form.DeckPresetFile+".tmp");
                try{
                    Require(!form.DeleteDeckPreset(presets,0,out error)&&presets.Count==1&&
                        File.ReadAllLines(form.DeckPresetFile).SequenceEqual(before),"Failed preset write altered saved state.");
                }finally{Directory.Delete(form.DeckPresetFile+".tmp");}
                // The actual native dialog is opened and its real buttons are invoked on the Windows test runner.
                Action<string,bool> click=(button,confirm)=>{
                    bool saw=false,confirmed=false;
                    using(var timer=new System.Windows.Forms.Timer{Interval=30})
                    using(var child=new System.Windows.Forms.Timer{Interval=30}){
                        child.Tick+=(sender,args)=>{
                            var prompt=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Name=="DeckPresetConfirmDialog");
                            if(prompt==null)return;
                            child.Stop();confirmed=true;
                            ((Button)prompt.Controls[confirm?"ConfirmPresetAction":"CancelPresetAction"]).PerformClick();
                        };
                        timer.Tick+=(sender,args)=>{
                            var manager=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Name=="DeckPresetManagerDialog");
                            if(manager==null)return;
                            timer.Stop();saw=true;
                            if(output!=null&&button=="LoadNewPreset")using(var bitmap=new Bitmap(manager.Width,manager.Height)){
                                manager.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                                bitmap.Save(Path.Combine(output,"deck-page-presets.png"),ImageFormat.Png);
                            }
                            if(button=="ReplaceFromPreset"||button=="DeleteSelectedPreset")child.Start();
                            ((Button)manager.Controls[button]).PerformClick();
                            child.Stop();((Button)manager.Controls["PresetManagerDone"]).PerformClick();
                        };
                        timer.Start();form.ManageDeckPresets(form);timer.Stop();
                    }
                    Require(saw&&((button!="ReplaceFromPreset"&&button!="DeleteSelectedPreset")||confirmed),"Preset control did not open the intended native dialog.");
                };
                click("LoadNewPreset",false);
                Require(form.profiles.Length==2&&form.bank==1&&form.pageIds[1]!=originalId&&
                    !form.hotkeyBindings.ContainsKey(form.DirectDeckHotkeyTarget(1))&&form.tiles[DeckPageSize].Encode()==presets[0].Tiles[0].Encode(),
                    "Load as new did not create independent page/ID or copied shortcut.");
                var duplicate=form.pageIds[1];
                form.bank=0;form.tiles[0].label="Temporary";form.PersistDeckLayout();
                click("ReplaceFromPreset",false);
                Require(form.tiles[0].label=="Temporary"&&form.pageIds[0]==originalId,"Cancel replace modified the page.");
                click("ReplaceFromPreset",true);
                Require(form.tiles[0].label=="Example"&&form.profiles[0]=="Home"&&form.pageIds[0]==originalId&&
                    form.hotkeyBindings.ContainsKey(direct)&&form.pageIds[1]==duplicate,"Replace did not preserve current name, GUID and hotkey.");
                Require(File.Exists(imagePath),"Preset load removed shared image.");
                click("DeleteSelectedPreset",false);
                Require(form.ReadDeckPresets().Count==1,"Cancel preset deletion removed it.");
                click("DeleteSelectedPreset",true);
                Require(form.ReadDeckPresets().Count==0&&form.profiles.Length==2&&File.Exists(imagePath),"Preset deletion removed layout or shared artwork.");
                var cap=Enumerable.Range(1,DeckPresetLimit).Select(i=>new DeckPreset("Preset "+i,EmptyPage())).ToList();
                Require(form.WriteDeckPresets(cap,out error)&&!form.SaveSelectedDeckPreset(cap,"Overflow",false,out error),"Preset cap ignored.");
                form.profiles=Enumerable.Range(1,DeckPageLimit).Select(i=>"Page "+i).ToArray();
                form.pageIds=form.profiles.Select(_=>Guid.NewGuid()).ToArray();
                form.tiles=Enumerable.Range(0,DeckPageLimit).SelectMany(_=>EmptyPage()).ToArray();
                form.bank=0;
                Require(!form.LoadDeckPreset(cap[0],false),"New preset load ignored page limit.");
                File.WriteAllText(form.DeckPresetFile,"invalid preset data");
                bool rejected=false;try{form.ReadDeckPresets();}catch(InvalidDataException){rejected=true;}
                Require(rejected&&File.ReadAllText(form.DeckPresetFile)=="invalid preset data","Invalid preset data was not rejected intact.");
            }finally{Directory.Delete(dir,true);}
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

    static void CheckOrbitHotkeys(){
        var chord=new OrbitChord(OrbitModCtrl|OrbitModShift,Keys.D3);
        Require(ValidOrbitChord(chord)&&!ValidOrbitChord(new OrbitChord(OrbitModAlt,Keys.Tab))&&
            !ValidOrbitChord(new OrbitChord(OrbitModCtrl|OrbitModAlt,Keys.F12))&&
            !ValidOrbitChord(new OrbitChord(OrbitModCtrl,Keys.C)),
            "Hotkey chord rules allowed a reserved or single-modifier editing shortcut.");
        using(var form=new Orbit()){
            form.profiles=new[]{"Home","Games","Tools"};
            form.tiles=EmptyPage().Concat(EmptyPage()).Concat(EmptyPage()).ToArray();
            form.EnsureDeckPageIds();
            var games=form.DirectDeckHotkeyTarget(1);
            var rows=new[]{games+"|6|51","deck|6|51","unknown|6|50","dashboard|6|27"};
            var shortcuts=form.ReadOrbitHotkeys(rows);
            Require(shortcuts.Count==1&&shortcuts[games].Equals(chord),"Duplicate, malformed or unknown hotkeys were accepted.");
            form.profiles[1]="Renamed";
            var saved=form.EncodeDeckPages().ToArray();
            var reordered=saved.Take(2).Concat(saved.Skip(2+DeckPageSize+1).Take(DeckPageSize+1))
                .Concat(saved.Skip(2).Take(DeckPageSize+1)).Concat(saved.Skip(2+2*(DeckPageSize+1))).ToArray();
            form.ReadDeckPages(reordered);
            var roundTrip=form.ReadOrbitHotkeys(form.EncodeOrbitHotkeys(shortcuts));
            Require(roundTrip.ContainsKey(games)&&form.HotkeyDeckPage(games)==0&&form.profiles[0]=="Renamed",
                "A page hotkey followed a title/index instead of the persisted ID.");
            form.bank=2;form.deck=false;
            form.orbitHotkeyIds[9000]=games;
            var input=Message.Create(form.Handle,0x0312,(IntPtr)9000,IntPtr.Zero);
            form.WndProc(ref input);
            Require(form.deck&&form.bank==0,"WM_HOTKEY did not open the selected page.");
            form.orbitHotkeyIds[9001]="dashboard";
            form.editing=true;input=Message.Create(form.Handle,0x0312,(IntPtr)9001,IntPtr.Zero);form.WndProc(ref input);
            Require(form.deck&&form.editing,"A queued global shortcut interrupted Deck edit.");
            form.editing=false;form.orbitModalDepth++;
            form.WndProc(ref input);Require(form.deck,"A queued global shortcut interrupted a dialog.");
            form.orbitModalDepth--;
            form.WndProc(ref input);Require(!form.deck,"Dashboard hotkey did not switch tabs.");
            Require(StepOrbitDeckPage(0,-1,3)==2&&StepOrbitDeckPage(2,1,3)==0,
                "Page hotkeys did not wrap in Deck order.");
            reordered[1]="2";
            form.ReadDeckPages(reordered.Take(2).Concat(reordered.Skip(2+DeckPageSize+1)).ToArray());
            Require(form.HotkeyDeckPage(games)<0&&form.ReadOrbitHotkeys(rows.Take(1)).Count==0,
                "A shortcut for a deleted page was retargeted.");
        }
        using(var a=new Form())
        using(var b=new Form()){
            bool registered=false;
            for(int v=(int)Keys.F6;v<=(int)Keys.F11&&!registered;v++){
                var key=new OrbitChord(OrbitModCtrl|OrbitModAlt,(Keys)v);
                if(!RegisterOrbitChord(a.Handle,9002,key))continue;
                registered=true;
                try{Require(!RegisterOrbitChord(b.Handle,9003,key),"Windows accepted two competing hotkeys.");}
                finally{UnregisterHotKey(a.Handle,9002);}
                try{Require(RegisterOrbitChord(b.Handle,9003,key),"Unregistering did not release the global hotkey.");}
                finally{UnregisterHotKey(b.Handle,9003);}
            }
            Require(registered,"Windows runner did not offer a free test hotkey.");
        }
    }

    static void CheckVersionBadge(string output){
        using(var form=new Orbit()){
            form.checkOrbitUpdates=true;
            form.checkedVersion=OrbitVersionState.NotChecked;
            form.UpdateVersionBadge();
            Require(!form.VersionBadgeActionable&&form.VersionBadgeText()=="NOT CHECKED",
                "ORBIT marked itself current before checking.");
            // Route a real WinForms Button activation to an isolated callback,
            // not to the downloader or the user's app.
            int activated=0;
            bool sawPrompt=false;
            var promptClock=new System.Diagnostics.Stopwatch();
            DialogResult result=DialogResult.None;
            using(var host=new Form())
            using(var cancelPrompt=new System.Windows.Forms.Timer{Interval=30})
            using(var surface=form.CreateVersionBadge(()=>{
                activated++;
                promptClock.Restart();cancelPrompt.Start();
                try{result=form.ConfirmOrbitUpdate(form.orbitUpdate);}
                finally{cancelPrompt.Stop();}
            })){
                cancelPrompt.Tick+=(sender,args)=>{
                    sawPrompt|=SyntheticUpdatePrompt.Cancel("v0.5.3-beta",
                        Path.Combine(output,"update-confirmation.png"),promptClock.ElapsedMilliseconds>1500);
                };
                host.Controls.Add(surface);host.Show();
                try{
                    surface.PerformClick();
                    Require(activated==0,"The non-outdated indicator offered an update.");
                    form.checkedVersion=OrbitVersionState.Outdated;
                    form.orbitUpdate=new OrbitRelease{Tag="v0.5.3-beta",Digest=new string('c',64)};
                    surface.PerformClick();
                    Require(activated==1&&sawPrompt&&result==DialogResult.No,
                        "The native wrench button did not open a cancelable update confirmation for the offered build.");
                }finally{host.Close();form.checkedVersion=OrbitVersionState.NotChecked;form.orbitUpdate=null;}
            }
            form.checkOrbitUpdates=false;
            Require(form.VersionBadgeText()=="CHECKS OFF","Disabled checks were not explained.");
            form.checkOrbitUpdates=true;
            foreach(int width in new[]{740,800,1000,1120,1440,2560}){
                form.ClientSize=new Size(width,720);
                foreach(bool full in new[]{false,true}){
                    form.full=full;form.LayoutVersionBadge();
                    var r=form.UpdateButton();
                    var clock=form.HeaderClockBounds();
                    var nav=Enumerable.Range(0,4).Select(form.HeaderButton).Concat(new[]{form.SettingsButton()}).Where(x=>!x.IsEmpty).ToArray();
                    Require(form.versionBadge.Bounds==r&&r.Width>=108&&r.Height>=43&&form.ClientRectangle.Contains(r)&&
                        nav.All(button=>button.Width>=44&&!button.IntersectsWith(clock)&&!button.IntersectsWith(r)),
                        "The version badge broke clock or touch navigation geometry.");
                    foreach(OrbitVersionState state in new[]{OrbitVersionState.NotChecked,OrbitVersionState.Checking,
                        OrbitVersionState.Unavailable,OrbitVersionState.Ahead,OrbitVersionState.Current,OrbitVersionState.Outdated}){
                        form.checkedVersion=state;
                        form.orbitUpdate=state==OrbitVersionState.Outdated?new OrbitRelease{Tag="v0.5.3-beta",Digest=new string('c',64)}:null;
                        form.UpdateVersionBadge();
                        Require(form.versionBadge.AccessibleName.Contains(installedVersionLabel)&&
                            form.versionBadge.AccessibleName.Contains(form.VersionBadgeText())&&
                            form.versionTip.GetToolTip(form.versionBadge)==form.versionBadge.AccessibleName,
                            "The version/status was missing from accessibility or tooltip text.");
                        bool actionable=state==OrbitVersionState.Outdated;
                        Require(form.versionBadge.TabStop==actionable&&
                            form.versionBadge.AccessibleRole==(actionable?AccessibleRole.PushButton:AccessibleRole.StaticText)&&
                            (!actionable||form.versionBadge.AccessibleName.Contains("v0.5.3-beta")),
                            "Only an update should expose the version badge as an actionable control.");
                        int calls=0;
                        form.InvokeVersionBadge(()=>calls++);
                        Require(calls==(actionable?1:0),"The update confirmation callback was not correctly gated.");
                        using(var canvas=new Bitmap(r.Width,r.Height))
                        using(var graphics=Graphics.FromImage(canvas)){
                            form.DrawVersionBadge(graphics,new Rectangle(Point.Empty,r.Size),false,false);
                            var inline=new Rectangle(Point.Empty,r.Size);
                            var pill=VersionUpdateActionArea(inline);
                            Require(inline.Contains(pill)&&canvas.GetPixel(2,2).ToArgb()==form.BackColor.ToArgb(),
                                "The update action did not fit its unobtrusive header slot.");
                            Require((canvas.GetPixel(pill.Left+1,pill.Top+1).ToArgb()==form.gold.ToArgb())==actionable,
                                "The clearly filled gold wrench button must appear only for a verified available update.");
                            int mark=r.Width>=170?15:12;
                            if(actionable){
                                var expect=r.Width>=170?"UPDATE AVAILABLE":"UPDATE";
                                Require(form.VersionBadgeDisplayText(inline)==expect,"The offered update had no explicit prompt text.");
                                int ink=0;
                                for(int y=pill.Top+(pill.Height-mark)/2;y<pill.Top+(pill.Height+mark)/2;y++)
                                    for(int x=pill.Left+7;x<pill.Left+7+mark;x++)
                                        if(canvas.GetPixel(x,y).ToArgb()==form.BackColor.ToArgb())ink++;
                                Require(ink>=6,"The gold update action did not paint its wrench icon.");
                            }else{
                                var dot=VersionStatusDot(inline);
                                Color expected=state==OrbitVersionState.Current?versionGreen:form.dim;
                                Require(canvas.GetPixel(dot.X+dot.Width/2,dot.Y+dot.Height/2).ToArgb()==expected.ToArgb(),
                                    "The clean status dot did not match the current or unknown state.");
                            }
                            const TextFormatFlags flags=TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
                            var measure=new Size(int.MaxValue,r.Height);
                            int labelWidth=TextRenderer.MeasureText(installedVersionLabel,form.VersionBadgeFont(VersionStatusVersionSize(r)),
                                measure,flags).Width;
                            int statusWidth=TextRenderer.MeasureText(actionable?(r.Width>=170?"AVAILABLE":"UPDATE"):form.VersionBadgeDisplayText(inline),
                                form.VersionBadgeFont(actionable?(r.Width>=170?13:11):VersionStatusTextSize(r)),measure,flags).Width;
                            Require(labelWidth<=VersionStatusVersionArea(inline).Width&&
                                statusWidth<=(actionable?pill.Width-mark-19:VersionStatusTextArea(inline).Width),
                                "Inline version or action text clipped at "+width+" ("+labelWidth+"/"+statusWidth+").");
                        }
                    }
                }
            }
        }
    }

    // This runs only on the isolated Windows smoke-test runner. It dismisses
    // the real confirmation with No, so no browser or download can start.
    static class SyntheticUpdatePrompt {
        delegate bool WindowProbe(IntPtr hwnd,IntPtr unused);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread,WindowProbe probe,IntPtr unused);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,WindowProbe probe,IntPtr unused);
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int GetWindowText(IntPtr hwnd,System.Text.StringBuilder text,int length);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr hwnd,int id);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wParam,IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder text,int length);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct NativeBounds {public int Left,Top,Right,Bottom;}
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out NativeBounds bounds);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);

        internal static void TryPreview(IntPtr dialog,string path){
            NativeBounds rect;
            if(!GetWindowRect(dialog,out rect))return;
            int width=rect.Right-rect.Left,height=rect.Bottom-rect.Top;
            if(width<100||height<60||width>1200||height>800)return;
            using(var bitmap=new Bitmap(width,height))
            using(var graphics=Graphics.FromImage(bitmap)){
                var dc=graphics.GetHdc();
                bool painted;
                try{painted=PrintWindow(dialog,dc,0);}finally{graphics.ReleaseHdc(dc);}
                if(painted)bitmap.Save(path,ImageFormat.Png);
            }
        }
        static string Text(IntPtr hwnd){
            var buffer=new System.Text.StringBuilder(512);
            GetWindowText(hwnd,buffer,buffer.Capacity);return buffer.ToString();
        }
        public static bool Choose(string caption,int command){
            var dialog=Application.OpenForms.OfType<OrbitDialog>().FirstOrDefault(d=>d.Text==caption);
            if(dialog==null)return false;
            var result=(DialogResult)command;
            var button=dialog.Controls.Find("OrbitDialog"+result,true).OfType<Button>().FirstOrDefault();
            if(button==null)return false;
            button.PerformClick();return true;
        }
        public static bool Cancel(string tag,string preview,bool fallback){
            var dialog=Application.OpenForms.OfType<OrbitDialog>().FirstOrDefault(d=>d.Text=="Orbit update available");
            if(dialog==null&&fallback)dialog=Application.OpenForms.OfType<OrbitDialog>().FirstOrDefault();
            if(dialog==null)return false;
            bool saw=dialog.Text=="Orbit update available"&&dialog.MessageText.Contains("Install Orbit "+tag+"?");
            if(saw)try{TryPreview(dialog.Handle,preview);}catch(System.Runtime.InteropServices.ExternalException){}
            ((Button)dialog.CancelButton).PerformClick();
            return saw;
        }
    }

    static T EditorControl<T>(Control root,string name) where T:Control {
        var matches=root.Controls.Find(name,true);
        Require(matches.Length==1&&matches[0] is T,"Missing Deck editor control "+name+".");
        return (T)matches[0];
    }

    static void CheckDeckButtonEditor(string output){
        Require(deckChoices.Select(c=>c.Kind).Distinct().Count()==26&&DeckNavigationKinds.All(kind=>deckChoices.Any(c=>c.Kind==kind))&&
            FilterDeckChoices(MediaGroup,"volume").Length==2&&
            FilterDeckChoices(editorGroups[0],"PresentMon").Any(c=>c.Kind=="Live FPS"),
            "Deck action search lost an existing action or source description.");
        var folder=Path.Combine(Path.GetTempPath(),"OrbitDeckEditor-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var shortcut=Path.Combine(folder,"Sample App.lnk");
        var art=Path.Combine(folder,"preview.png");
        File.WriteAllText(shortcut,"Synthetic path fixture, never opened.");
        using(var image=new Bitmap(160,120))
        using(var graphic=Graphics.FromImage(image))
        using(var brush=new SolidBrush(Color.FromArgb(241,194,83))){
            graphic.Clear(Color.FromArgb(18,49,55));
            graphic.FillPolygon(brush,new[]{new Point(80,14),new Point(131,60),new Point(80,106),new Point(29,60)});
            image.Save(art,ImageFormat.Png);
        }
        try{
            using(var owner=new Orbit()){
                Require(owner.actions.All(action=>deckChoices.Any(c=>c.Kind==action)),
                    "The new picker did not preserve every installed Deck action.");
                var old=new Tile("Volume down","Quiet mode","",""){
                    alignment=TileAlignment.Top,fontSize=19,textColor=Color.PaleTurquoise.ToArgb(),subtitle="Sound",animateGif=false};
                var encoded=old.Encode();
                var sizes=new[]{new Size(740,480),new Size(1280,720),new Size(2560,720)};
                foreach(var size in sizes)foreach(float dpi in new[]{96f,144f}){
                    using(var editor=new DeckButtonEditor(owner,old,"Home",5,size,dpi)){
                        editor.Show();Application.DoEvents();
                        var save=EditorControl<Button>(editor,"DeckSave");
                        var cancel=EditorControl<Button>(editor,"DeckCancel");
                        var start=editor.PointToClient(save.PointToScreen(Point.Empty));
                        Require(editor.Size.Width<=size.Width&&editor.Size.Height<=size.Height&&
                            editor.ClientRectangle.Contains(new Rectangle(start,save.Size))&&cancel.Visible&&save.Visible,
                            "Deck editor footer did not fit work area "+size+" @"+dpi+
                            ": size "+editor.Size+", client "+editor.ClientRectangle+", Save "+new Rectangle(start,save.Size)+
                            ", visible "+save.Visible+"/"+cancel.Visible+".");
                        Require(!EditorControl<TextBox>(editor,"DeckSource").Visible&&
                            !EditorControl<Button>(editor,"DeckBrowse").Visible,"A simple media action showed a source field.");
                        var chromeClose=EditorControl<Button>(editor,OrbitChrome.CloseName);
                        Require(editor.FormBorderStyle==FormBorderStyle.None&&chromeClose.Visible&&chromeClose.AccessibilityObject.Name=="Close dialog", "Deck editor has no accessible custom close.");
                        if(dpi==144f)chromeClose.PerformClick();else cancel.PerformClick();
                        Require(editor.Result==null&&old.Encode()==encoded,"Cancel changed a tile or its appearance.");
                    }
                }

                using(var editor=new DeckButtonEditor(owner,old,"Home",5,new Size(740,480),96)){
                    editor.Show();Application.DoEvents();
                    var find=EditorControl<TextBox>(editor,"DeckSearch");
                    var list=EditorControl<ListBox>(editor,"DeckActionList");
                    var field=EditorControl<TextBox>(editor,"DeckSource");
                    var save=EditorControl<Button>(editor,"DeckSave");
                    foreach(var choice in deckChoices){
                        list.SelectedItem=choice;
                        var expectsInput=choice.Input!=DeckInput.None&&choice.Input!=DeckInput.Preset&&choice.Input!=DeckInput.Page;
                        Require(EditorControl<ComboBox>(editor,"DeckPageTarget").Visible==(choice.Input==DeckInput.Page),"Page navigation showed the wrong contextual input.");
                        Require(field.Visible==expectsInput&&(!expectsInput||!string.IsNullOrEmpty(field.AccessibleName)&&field.AccessibleName!="Target"),
                            "The catalog action did not expose the right setup controls for "+choice.Title+".");
                    }
                    find.Text="website";
                    Require(list.Items.Count==1,"Search did not narrow the action list to websites.");
                    list.SelectedIndex=0;
                    Require(field.Visible&&field.AccessibleName=="Website address"&&
                        !EditorControl<Button>(editor,"DeckBrowse").Visible,
                        "Website did not expose a URL-only setup.");
                    field.Text="not a website";save.PerformClick();
                    Require(editor.Visible&&editor.Result==null&&EditorControl<Label>(editor,"DeckFeedback").Text.Contains("website"),
                        "An incomplete website was saved or did not receive guidance.");
                    field.Text="127.0.0.1";save.PerformClick();
                    Require(editor.Result!=null&&editor.Result.kind=="Website"&&editor.Result.target=="https://127.0.0.1"&&
                        editor.Result.label==old.label&&editor.Result.alignment==old.alignment&&editor.Result.textColor==old.textColor&&
                        editor.Result.fontSize==old.fontSize&&editor.Result.subtitle==old.subtitle&&editor.Result.animateGif==old.animateGif&&old.Encode()==encoded,
                        "Save lost existing tile appearance or mutated the caller before commit.");
                }
                using(var editor=new DeckButtonEditor(owner,new Tile("Open file or app","Sample app",shortcut),"Home",2,new Size(1280,720),96)){
                    editor.Show();Application.DoEvents();
                    Require(EditorControl<TextBox>(editor,"DeckSource").AccessibleName=="Application or shortcut"&&
                        EditorControl<Button>(editor,"DeckFindApps").Visible&&EditorControl<Button>(editor,"DeckBrowse").Visible,
                        "Application setup omitted supported app discovery or browse.");
                    EditorControl<Button>(editor,"DeckSave").PerformClick();
                    Require(editor.Result!=null&&editor.Result.target==shortcut&&editor.Result.kind=="Open file or app",
                        "A legacy app shortcut did not round-trip.");
                }

                using(var editor=new DeckButtonEditor(owner,new Tile("Keyboard shortcut","Find","ControlKey+F"),
                    "Home",4,new Size(740,480),96)){
                    editor.Show();Application.DoEvents();
                    var input=EditorControl<TextBox>(editor,"DeckSource");
                    Require(input.ReadOnly&&input.Text=="Ctrl + F"&&EditorControl<Button>(editor,"DeckRecordShortcut").Visible,
                        "The shortcut editor exposed raw codes or lacked clear recording controls.");
                    EditorControl<Button>(editor,"DeckSave").PerformClick();
                    Require(editor.Result!=null&&editor.Result.target=="ControlKey+F",
                        "User-friendly chord text changed the saved legacy binding.");
                }

                owner.tiles[0]=old;
                var occupied=Path.Combine(folder,"not-a-folder");
                File.WriteAllText(occupied,"Blocked path fixture.");
                owner.config=Path.Combine(occupied,"deck-pages-v4.txt");
                using(var editor=new DeckButtonEditor(owner,old,"Home",1,new Size(1280,720),96,
                    value=>owner.TryCommitEditorTile(0,value)))
                using(var confirm=new System.Windows.Forms.Timer{Interval=35}){
                    editor.Show();Application.DoEvents();
                    confirm.Tick+=(s,e)=>SyntheticUpdatePrompt.Choose("Remove Deck button",6);
                    confirm.Start();
                    EditorControl<Button>(editor,"DeckRemove").PerformClick();confirm.Stop();
                    Require(editor.Visible&&editor.Result==null&&owner.tiles[0].Encode()==encoded&&
                        EditorControl<Label>(editor,"DeckFeedback").Text.Contains("try again"),
                        "An unsuccessful confirmed removal closed the editor or lost the original tile.");
                    owner.config=Path.Combine(folder,"deck-pages-v4.txt");
                    confirm.Start();EditorControl<Button>(editor,"DeckRemove").PerformClick();confirm.Stop();
                    Require(editor.Result!=null&&editor.Result.kind==""&&owner.tiles[0].kind==""&&File.Exists(owner.config),
                        "Confirmed removal did not transactionally save an empty slot.");
                }

                SaveDeckEditorPreview(owner,new Tile("Volume down","Volume down"),new Size(2560,720),output,"editor-media.png");
                SaveDeckEditorPreview(owner,new Tile("Open file or app","Sample app",@"C:\Program Files\Sample App\Sample.exe",art){
                    alignment=TileAlignment.Center,textColor=Color.PaleTurquoise.ToArgb()
                },new Size(2560,720),output,"editor-app.png");
                SaveDeckEditorPreview(owner,new Tile("Website","Project homepage","https://example.com",art){
                    alignment=TileAlignment.Top,subtitle="FAVORITE",fontSize=19
                },new Size(2560,720),output,"editor-web.png");
                SaveDeckEditorPreview(owner,new Tile("Website","Project homepage","https://example.com"),new Size(740,480),output,"editor-compact.png");
            }
        }finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
    }

    static void CheckDeckNavigation(string output=null){
        using(var form=new Orbit()){
            string path=Path.Combine(Path.GetTempPath(),"OrbitNavSmoke-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            try{
                form.config=Path.Combine(path,"deck-pages-v4.txt");form.deck=true;form.bank=0;
                form.profiles=new[]{"Home","Studio","Tools"};form.pageIds=new[]{Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid()};
                form.tiles=EmptyPage().Concat(EmptyPage()).Concat(EmptyPage()).ToArray();
                Guid id=form.pageIds[1];
                var direct=new Tile(DeckGoToPageAction,"Studio",id.ToString("N"));
                form.Execute(new Tile(DeckPreviousPageAction,"Back"));
                Require(form.bank==2,"Previous Deck page did not wrap.");
                form.Execute(new Tile(DeckNextPageAction,"Next"));
                Require(form.bank==0,"Next Deck page did not wrap.");
                form.Execute(direct);
                Require(form.bank==1,"Direct navigation did not resolve a stable page ID.");
                form.editing=true;
                form.Execute(new Tile(DeckNextPageAction,"Next"));
                Require(form.bank==1,"Navigation executed in Edit mode.");
                Require(form.RenameDeckPage("Renamed")&&form.MoveDeckPage(1)&&form.bank==2,"Test page mutation failed.");
                form.editing=false;form.bank=0;
                form.Execute(direct);
                Require(form.bank==2&&form.profiles[2]=="Renamed","Navigation did not follow page rename/reorder.");
                form.orbitModalDepth++;
                form.Execute(new Tile(DeckNextPageAction,"Next"));
                Require(form.bank==2,"Navigation ran over a modal.");form.orbitModalDepth--;
                form.editing=true;form.tiles[0]=direct;form.PersistDeckLayout();
                form.ReadDeckPages(File.ReadAllLines(form.config));
                Require(form.tiles[0].target==id.ToString("N")&&form.DeckNavigationTarget(form.tiles[0].target)==2,"Page target failed persisted ID roundtrip.");
                Require(form.RemoveDeckPage(id),"Test target removal failed.");
                var invalid=new Tile(DeckGoToPageAction,"Missing",Guid.NewGuid().ToString("N"));
                form.editing=false;form.bank=0;form.Execute(invalid);
                Require(form.bank==0&&form.note.Contains("Page unavailable"),"Unknown target navigated to a different page.");
                form.Execute(direct);
                Require(form.bank==0&&form.DeckLinkStatus(direct).Contains("Page unavailable"),"Deleted target was not flagged for relink.");
                Require(!ValidDeckPageTarget("0")&&!ValidDeckPageTarget(Guid.Empty.ToString("N")),"Invalid target was accepted.");
                var decoded=DecodeBackupTile(direct.Encode(),form.actions);
                Require(decoded.target==direct.target,"A valid but absent GUID failed safe backup roundtrip.");
                bool rejected=false;try{DecodeBackupTile(new Tile(DeckGoToPageAction,"Bad","not a guid").Encode(),form.actions);}
                catch(InvalidDataException){rejected=true;}
                Require(rejected,"Invalid page navigation target was accepted by backup.");
                // Select a named destination through the actual ordinary editor.
                using(var editor=new DeckButtonEditor(form,direct,"Home",1,new Size(740,480),96)){
                    editor.Show();Application.DoEvents();
                    var combo=EditorControl<ComboBox>(editor,"DeckPageTarget");
                    var raw=EditorControl<TextBox>(editor,"DeckSource");
                    var save=EditorControl<Button>(editor,"DeckSave");
                    Require(combo.Visible&&!raw.Visible&&combo.SelectedIndex<0&&!save.Enabled,"Deleted page did not expose a contextual picker for relink.");
                    combo.SelectedIndex=1;
                    Require(save.Enabled&&form.bank==0,"Choosing destination changed page before save.");
                    save.PerformClick();
                    Require(editor.Result!=null&&editor.Result.target==form.pageIds[1].ToString("N")&&form.bank==0,
                        "Ordinary editor failed to save named destination GUID without navigation.");
                }
                if(output!=null)SaveDeckEditorPreview(form,new Tile(DeckGoToPageAction,"Open Tools",form.pageIds[1].ToString("N")),
                    new Size(1280,720),output,"editor-page-navigation.png");
            }finally{Directory.Delete(path,true);}
        }
    }

    static void SaveDeckEditorPreview(Orbit owner,Tile tile,Size working,string output,string name){
        using(var editor=new DeckButtonEditor(owner,tile,"Home",3,working,96)){
            editor.Show();
            var clock=System.Diagnostics.Stopwatch.StartNew();
            do{Application.DoEvents();System.Threading.Thread.Sleep(15);}while(clock.ElapsedMilliseconds<250);
            using(var image=new Bitmap(editor.Width,editor.Height)){
                editor.DrawToBitmap(image,new Rectangle(Point.Empty,editor.Size));
                image.Save(Path.Combine(output,name),ImageFormat.Png);
            }
            editor.Close();
        }
    }

    static void CheckSpoonerPlacementCustomization(){
        var area=new Rectangle(-2560,200,2560,720);
        var initial=new Rectangle(-1800,220,240,42);
        var moved=SpoonerGestureBounds(area,initial,new Point(100,100),new Point(600,330),1f,false);
        Require(moved.Location==new Point(-1300,450)&&moved.Size==initial.Size,"Explicit grip move drifted.");
        var resized=SpoonerGestureBounds(area,moved,new Point(100,100),new Point(220,145),1f,true);
        Require(resized.Location==moved.Location&&resized.Size==new Size(360,87),"Resize must anchor top-left.");
        var clamped=SpoonerGestureBounds(area,resized,Point.Empty,new Point(90000,90000),1f,false);
        Require(area.Contains(clamped)&&clamped.Right==area.Right&&clamped.Bottom==area.Bottom,"Moved control escaped display.");
        var tiny=SpoonerGestureBounds(area,resized,Point.Empty,new Point(-90000,-90000),1f,true);
        Require(tiny.Size==new Size(176,32)&&tiny.Location==resized.Location,"Resize minimum lost touch targets or anchor.");
        Require(ClampSpoonerPlacement(new Rectangle(0,0,100,30),initial,1f).IsEmpty,"Impossible client must restore Alt+Tab.");
        var saved=SpoonerPlacement.Capture(area,resized);
        Require(saved!=null&&saved.Valid&&saved.Resolve(area,1f)==resized,"Normalized position lost round-trip.");
        var changedArea=new Rectangle(200,-100,1920,540);
        Rectangle scaled=saved.Resolve(changedArea,1.5f);
        Require(changedArea.Contains(scaled)&&scaled.Width>=264&&scaled.Height>=48,"Saved custom placement did not adapt to changed DPI/client.");
        var folder=Path.Combine(Path.GetTempPath(),"OrbitReturnPlacement-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try{
            string file=Path.Combine(folder,"placements.txt");
            var store=new SpoonerPlacementStore(file);
            Require(store.Set("DISPLAY-A",saved),"Could not save normalized placement.");
            var second=SpoonerPlacement.Capture(area,initial);
            Require(store.Set("DISPLAY-B",second),"Could not store independent display placement.");
            var fresh=new SpoonerPlacementStore(file);
            Require(fresh.Find("DISPLAY-A").Resolve(area,1f)==resized&&fresh.Find("DISPLAY-B").Resolve(area,1f)==initial,
                "Restart lost independent per-display settings.");
            Require(fresh.Set("DISPLAY-A",null),"Reset did not persist.");
            var reset=new SpoonerPlacementStore(file);
            Require(reset.Find("DISPLAY-A")==null&&reset.Find("DISPLAY-B").Resolve(area,1f)==initial,"Reset changed another display.");
            File.WriteAllText(file,"RElTUExBWS1B|NaN|-1|2|Infinity");
            Require(new SpoonerPlacementStore(file).Find("DISPLAY-A")==null,"Malformed settings did not fail closed.");
            File.WriteAllText(file,new string('x',17000));
            Require(new SpoonerPlacementStore(file).Find("DISPLAY-A")==null,"Oversized settings were not ignored.");
        }finally{Directory.Delete(folder,true);}
        // The real grip mouse event path has a single commit and no return
        // callback. Pointer/touch uses the same begin/update/finish handlers.
        int begins=0,updates=0,commits=0,cancels=0;
        using(var host=new Form{ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(SystemInformation.VirtualScreen.Left+20,SystemInformation.VirtualScreen.Top+20,300,100)})
        using(var grip=new SpoonerGrip("↔","Move",Cursors.SizeAll,p=>{begins++;return true;},p=>updates++,ok=>{if(ok)commits++;else cancels++;})){
            host.Controls.Add(grip);grip.Bounds=new Rectangle(0,0,40,40);host.Show();host.Activate();Application.DoEvents();grip.CreateControl();
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            typeof(SpoonerGrip).GetMethod("OnMouseDown",flags).Invoke(grip,new object[]{new MouseEventArgs(MouseButtons.Left,1,4,4,0)});
            typeof(SpoonerGrip).GetMethod("OnMouseMove",flags).Invoke(grip,new object[]{new MouseEventArgs(MouseButtons.Left,0,30,20,0)});
            typeof(SpoonerGrip).GetMethod("OnMouseUp",flags).Invoke(grip,new object[]{new MouseEventArgs(MouseButtons.Left,1,30,20,0)});
            Require(begins==1&&updates==2&&commits==1&&cancels==0,"Move grip did not deliver exactly one committed gesture.");
        }
        Console.WriteLine("Spooner custom placement, resize, persistence, reset and grip input checks passed.");
    }

    static void CheckSpoonerTaskSwitch(){
        Require(OwnsTaskSwitchPresentation(true,true,true),
            "A Spooner view on Orbit's display should exclude Orbit from task switching.");
        Require(!OwnsTaskSwitchPresentation(true,true,false)&&
            !OwnsTaskSwitchPresentation(true,false,true)&&!OwnsTaskSwitchPresentation(false,true,true),
            "A different display, companion close/hide, or minimized Orbit should restore task switching.");
        Require(!ShouldFinishPresentation(true,true,false)&&!ShouldFinishPresentation(true,false,true)&&
            !ShouldFinishPresentation(false,true,true)&&ShouldFinishPresentation(true,true,true),
            "Unrelated foreground changes must not return to Deck; deliberate Orbit activation should.");
        const int appWindow=0x40000,toolWindow=0x80,unrelated=0x20000,topMost=8;
        Require(TaskSwitchPresentation.SwitchStyle(appWindow|unrelated,true,0)==(toolWindow|unrelated)&&
            TaskSwitchPresentation.SwitchStyle(toolWindow|unrelated|topMost,false,appWindow)==
            (appWindow|unrelated|topMost),"Spooner presentation changed unrelated extended window styles.");
        using(var owner=new Form{StartPosition=FormStartPosition.Manual}){
            owner.Bounds=new Rectangle(57,92,640,260);
            var handle=owner.Handle;
            var beforeBounds=owner.Bounds;
            var beforeStyle=TaskSwitchPresentation.ReadStyle(handle);
            var scope=new TaskSwitchPresentation(owner);
            scope.SetPresented(true);
            Require(owner.Handle==handle,"Marking the window for task switching recreated its HWND.");
            Require(owner.Bounds==beforeBounds,"Marking the window for task switching changed its bounds.");
            Require(!owner.Visible&&owner.ShowInTaskbar,"Marking the window for task switching changed its WinForms visibility settings.");
            Require(TaskSwitchPresentation.ReadStyle(handle)==TaskSwitchPresentation.SwitchStyle(beforeStyle,true,0),
                "The native HWND task-switch style did not change as intended.");
            // Repeating a visible companion sync must not change the saved style.
            scope.SetPresented(OwnsTaskSwitchPresentation(true,true,true));
            scope.SetPresented(false); // Return, dismiss, hidden companion, or exit.
            scope.SetPresented(false);
            Require(owner.Handle==handle&&owner.Bounds==beforeBounds&&TaskSwitchPresentation.ReadStyle(handle)==beforeStyle,
                "Leaving Spooner did not restore the original main window task-switcher state.");
        }
    }

    static void CheckSpoonerHeaderNavigation(string output){
        string temp=Path.Combine(Path.GetTempPath(),"Orbit-spooner-navigation-"+Guid.NewGuid().ToString("N"));
        try{
            var packages=new[]{"SpoonerSystems-Beta-0.1.74","SpoonerSystems-Beta-0.1.47","SpoonerSystems-Beta-0.1.74 (copy)"};
            var files=packages.Select(v=>Path.Combine(temp,v,"bin",SpoonerExe)).ToArray();
            foreach(var file in files){Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllBytes(file,new byte[0]);}
            using(var form=new Orbit()){
                form.full=false;form.ClientSize=new Size(1280,720);
                var launched=new System.Collections.Generic.List<string>();
                int browse=0,download=0,find=0;
                bool running=false;
                string browsePath=files[1];
                string[] found=new string[0];
                form.spoonerNavigationOverride=new SpoonerNavigationActions{
                    UseRunning=()=>{Require(form.orbitModalDepth==0,"Running discovery must precede modal scope.");return running;},FindCopies=()=>{find++;return found;},
                    Browse=hint=>{Require(hint.Contains("SpoonerSystems.exe"),"Companion browse lost official executable hint.");browse++;return browsePath;},
                    Launch=path=>launched.Add(path),Download=()=>download++
                };
                Action clickHeader=()=>{
                    var r=form.HeaderButton(2);
                    var p=new Point(r.X+r.Width/2,r.Y+r.Height/2);
                    var mouse=new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0);
                    form.DeckPointerDown(mouse);
                    form.DeckPointerUp(mouse);
                    Require(form.orbitModalDepth==0,"Companion dialog left the modal or sampling state stuck.");
                };
                Action<DialogResult,bool> choose=(choice,preview)=>{
                    bool seen=false;Exception failure=null;
                    using(var timer=new System.Windows.Forms.Timer{Interval=40}){
                        timer.Tick+=(sender,args)=>{
                            var dialog=Application.OpenForms.OfType<OrbitDialog>().FirstOrDefault();
                            if(dialog==null)return;
                            timer.Stop();seen=true;
                            try{
                                Require(dialog.Owner==form&&dialog.AccessibleName==SpoonerAction,"Companion prompt owner or label incorrect.");
                                if(dialog.MessageText.Contains("detected")){
                                    Require(dialog.Controls.Find("OrbitDialogYes",true).Length==1&&dialog.Controls.Find("OrbitDialogNo",true).Length==1&&dialog.Controls.Find("OrbitDialogCancel",true).Length==1,
                                        "Detected install prompt did not show all three independent actions.");
                                    Require(((Button)dialog.AcceptButton).DialogResult==DialogResult.Cancel&&dialog.CancelButton==dialog.AcceptButton,
                                        "Detected install prompt default was not safe Cancel.");
                                    if(preview)SyntheticUpdatePrompt.TryPreview(dialog.Handle,Path.Combine(output,"spooner-detected-choice.png"));
                                }
                                ((Button)dialog.Controls.Find("OrbitDialog"+choice,true).Single()).PerformClick();
                            }catch(Exception ex){failure=ex;dialog.Close();}
                        };
                        timer.Start();clickHeader();timer.Stop();
                    }
                    if(failure!=null)throw failure;
                    Require(seen,"Header did not open actual companion confirmation.");
                };
                // Every supported persisted layout version. Legacy four-field and
                // current eleven-field tiles both retain the exact local path.
                foreach(var magic in new[]{LegacyDeckMagic,PreviousDeckMagic,GuidDeckMagic,DeckMagic}){
                    var id=Guid.NewGuid();
                    string header=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Home"));
                    if(magic==DeckMagic||magic==GuidDeckMagic)header+="|"+id.ToString("N");
                    var tile=new Tile(SpoonerAction,"Companion",files[0]);
                    if(magic==DeckMagic){tile.hideLabels=true;}
                    string encoded=tile.Encode();
                    if(magic==LegacyDeckMagic||magic==PreviousDeckMagic)encoded=String.Join("|",encoded.Split('|').Take(4));
                    var settings=new[]{magic,"1",header,encoded}.Concat(Enumerable.Range(1,DeckPageSize-1).Select(n=>new Tile().Encode())).ToArray();
                    form.config=Path.Combine(temp,"layout-"+magic.Last()+".txt");
                    File.WriteAllLines(form.config,settings);
                    var original=File.ReadAllBytes(form.config);
                    form.ReadDeckPages(File.ReadAllLines(form.config));form.bank=0;
                    Require(form.tiles[0].target==files[0]&&form.tiles[0].kind==SpoonerAction,"Saved companion path failed legacy/current decode.");
                    if(magic==DeckMagic||magic==GuidDeckMagic)Require(form.pageIds[0]==id,"Saved page ID changed during recovery.");
                    // Alternate actual Deck and Dashboard header entry points.
                    form.deck=magic==LegacyDeckMagic||magic==DeckMagic;
                    launched.Clear();browse=download=find=0;
                    choose(DialogResult.Cancel,magic==DeckMagic);
                    Require(launched.Count==0&&browse==0&&download==0,"Cancel browsed/launched/downloaded a companion.");
                    choose(DialogResult.No,false);
                    Require(launched.SequenceEqual(new[]{files[1]})&&browse==1&&download==0,"Explicit No did not browse for the alternate copy.");
                    choose(DialogResult.Yes,false);
                    Require(launched.SequenceEqual(new[]{files[1],files[0]})&&browse==1&&download==0,"Explicit Yes did not launch only the selected official-package path.");
                    Require(original.SequenceEqual(File.ReadAllBytes(form.config))&&form.tiles[0].target==files[0],"Companion prompt modified existing saved layout.");
                }
                form.tiles=EmptyPage();form.deck=true;
                launched.Clear();browse=download=find=0;
                found=new[]{files[0],files[2]};
                clickHeader();
                Require(browse==1&&launched.SequenceEqual(new[]{files[1]})&&download==0,"Ambiguous installed copies did not route directly to Browse.");
                found=new string[0];browsePath=null;launched.Clear();browse=download=0;
                choose(DialogResult.No,false);
                Require(browse==1&&download==0&&launched.Count==0,"Declining official download triggered a side effect.");
                running=true;find=browse=download=0;
                clickHeader();
                Require(find==0&&browse==0&&download==0&&launched.Count==0,"Existing running companion did not bypass all other actions.");
                Require(File.Exists(Path.Combine(output,"spooner-detected-choice.png")),"Synthetic three-choice preview missing.");
            }
        }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
        Console.WriteLine("Spooner Deck/Dashboard pointer navigation, legacy/current settings, safe cancel, browse/confirm, ambiguity and running-copy checks passed.");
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
        Require(FestiveAccent==5&&!ShouldAdvanceFestive(false,true,true)&&
            !ShouldAdvanceFestive(true,false,true)&&!ShouldAdvanceFestive(true,true,false)&&
            ShouldAdvanceFestive(true,true,true),"Festive animation escaped the opt-in/visible/reduced-motion gates.");
        Require(FestiveBulbAlpha(1,0,false)==FestiveBulbAlpha(1,8,false)&&
            FestiveBulbAlpha(1,0,true)!=FestiveBulbAlpha(1,3,true)&&
            FestiveBulbColor(1,0,false)==FestiveBulbColor(1,8,false)&&
            FestiveBulbColor(1,0,true)!=FestiveBulbColor(1,8,true)&&
            Enumerable.Range(0,FestivePhaseCount).All(phase=>FestiveBulbAlpha(0,phase,true)>0&&
                FestiveBulbAlpha(0,phase,true)<255),"Festive motion did not remain a gentle shimmer.");
        using(var form=new Orbit()){
            form.theme=FestiveAccent;form.ApplyOrbitPalette();
            foreach(int width in new[]{740,800,1120,1920,2560}){
                form.ClientSize=new Size(width,550);
                var mark=form.BrandMarkBounds();
                var hat=form.FestiveHatBounds();
                using(var transform=form.FestiveHatTransform()){
                    var brim=new[]{new PointF(7,22),new PointF(24.5f,22),new PointF(42,22)};
                    transform.TransformPoints(brim);
                    double crown=mark.Top+mark.Width*(52.5-42)/256.0;
                    Require(hat.Top>=0&&hat.Left>=mark.Left-3&&hat.Right<=mark.Right&&
                        brim[0].Y>brim[2].Y&&brim[1].X<mark.Left+mark.Width/2.0&&
                        brim[1].Y>crown&&hat.Bottom<=mark.Top+Math.Ceiling(mark.Width*.38),
                        "FESTIVE hat does not tilt onto the upper crown without hiding the orbital ring at "+width+".");
                }
                var strip=form.FestiveStripBounds();
                Require(!strip.IsEmpty&&strip.X==form.UiMargin&&strip.Right<form.W&&strip.Height>=20&&
                    strip.Y>=form.HeaderTop+form.HeaderHeight&&strip.Bottom<=form.HeaderBottom,
                    "FESTIVE strand layout is not readable at width "+width+".");
            }
            Require(form.BackColor==C("091C14")&&form.panel==C("103421")&&form.gold==C("FF6A5F"),
                "FESTIVE did not use its red/green palette.");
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
                Require(changed,"The FESTIVE phase shift did not change the painted string lights.");
            }
            form.theme=4;form.ApplyOrbitPalette();
            Require(!form.FestiveTheme&&!form.festiveMotion&&form.festivePhase==0&&
                form.gold==C("EBC452")&&form.BackColor==C("0C101C")&&form.panel==C("141827"),
                "Switching back did not restore the original Gold preset.");
        }
    }

    static void CheckFestiveSettings(){
        string temp=Path.Combine(Path.GetTempPath(),"OrbitFestiveSmoke-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try{
            using(var form=new Orbit())
            using(var timer=new Timer{Interval=50}){
                form.config=Path.Combine(temp,"deck-v1.txt");
                form.theme=4;form.ApplyOrbitPalette();
                string error="The Settings accent control was not exercised.";
                timer.Tick+=(sender,args)=>{
                    Form dialog=null;
                    foreach(Form window in Application.OpenForms)if(window.Text=="Orbit preferences"){dialog=window;break;}
                    if(dialog==null)return;
                    timer.Stop();
                    try{
                        var dropdown=dialog.Controls.OfType<ComboBox>().Single(c=>c.Items.Contains("FESTIVE"));
                        Require(dropdown.SelectedItem.ToString()=="Gold","The default selected accent was not Gold.");
                        dropdown.SelectedItem="FESTIVE";
                        dialog.Controls.OfType<Button>().Single(b=>b.Text=="Apply").PerformClick();
                        error=null;
                    }catch(Exception ex){error=ex.Message;dialog.Close();}
                };
                timer.Start();form.Settings();
                Require(error==null,error);
                Require(form.FestiveTheme&&File.ReadAllLines(form.settingsFile)[3]==FestiveAccent.ToString(),
                    "Settings did not apply and persist the FESTIVE preset.");
            }
        }finally{Directory.Delete(temp,true);}
    }

    static void CheckLiveAppearance(){
        string temp=Path.Combine(Path.GetTempPath(),"OrbitAppearanceSmoke-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try{
            using(var form=new Orbit()){
                form.config=Path.Combine(temp,"deck-v1.txt");
                form.PreviewAppearance(4,null);
                Require(form.gold.ToArgb()==C("EBC452").ToArgb()&&form.BackColor.ToArgb()==C("0C101C").ToArgb(),"Default League theme changed.");
                for(int i=0;i<appearanceNames.Length;i++){
                    if(i==CustomAccent)continue;
                    var palette=form.PaletteFor(i);
                    Require(palette.Validation()=="","Preset is unreadable: "+appearanceNames[i]);
                }
                var custom=form.PaletteFor(4).Change(2,C("8ABEFF")).Change(1,C("182538"));
                OrbitPalette decoded;
                Require(OrbitPalette.TryDecode(custom.Encode(),out decoded)&&decoded.Encode()==custom.Encode(),"Custom palette did not round trip.");
                Require(!OrbitPalette.TryDecode("BROKEN",out decoded)&&!OrbitPalette.TryDecode("000000,000000,000000,000000,000000,000000",out decoded),"Invalid palette accepted.");
                form.PreviewAppearance(CustomAccent,custom);
                Require(form.gold.ToArgb()==C("8ABEFF").ToArgb()&&form.panel.ToArgb()==C("182538").ToArgb(),"Custom theme not applied immediately.");
                string record=form.AppearancePreference();
                form.PreviewAppearance(4,null);
                form.LoadAppearance(new[]{"","","","4","False","1000","","False","True",record});
                form.ApplyOrbitPalette();
                Require(form.theme==CustomAccent&&form.customPalette.Encode()==custom.Encode(),"Custom palette persistence failed.");
                form.PreviewAppearance(4,null);
                // Preview through the actual Settings dropdown before committing.
                foreach(bool apply in new[]{false,true}){
                    using(var timer=new Timer{Interval=50}){
                        string error="Settings was not exercised.";
                        timer.Tick+=(sender,args)=>{
                            var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Orbit preferences");
                            if(dialog==null)return;timer.Stop();
                            try{
                                var dropdown=dialog.Controls.OfType<ComboBox>().Single(c=>c.Items.Contains("Ocean"));
                                dropdown.SelectedItem="Ocean";
                                Require(form.theme==8&&form.BackColor.ToArgb()==C("071B25").ToArgb(),"Settings did not live-preview the selected preset.");
                                Require(!File.Exists(form.settingsFile),"Preview wrote to disk before Apply.");
                                dialog.Controls.OfType<Button>().Single(b=>b.Text==(apply?"Apply":"Cancel")).PerformClick();
                                error=null;
                            }catch(Exception ex){error=ex.Message;dialog.Close();}
                        };
                        timer.Start();form.Settings();Require(error==null,error);
                        if(!apply)Require(form.theme==4&&!File.Exists(form.settingsFile),"Cancel failed to restore the original theme.");
                        else{
                            Require(form.theme==8&&File.Exists(form.settingsFile),"Apply did not save theme.");
                            Require(File.ReadAllLines(form.settingsFile)[9].StartsWith("appearance-v1|8|"),"Theme preference is missing.");
                        }
                    }
                }
            }
        }finally{Directory.Delete(temp,true);}
    }

    static void CheckCustomAppearanceEditor(string output){
        string temp=Path.Combine(Path.GetTempPath(),"OrbitCustomEditorSmoke-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try{
            using(var form=new Orbit())
            using(var timer=new Timer{Interval=80}){
                form.config=Path.Combine(temp,"deck.txt");
                form.PreviewAppearance(4,null);
                int stage=0;string error=null;
                timer.Tick+=(s,e)=>{
                    try{
                        Form settings=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Orbit preferences");
                        Form editor=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Name=="OrbitAppearanceEditor");
                        if(stage==0&&settings!=null){
                            settings.Controls.OfType<ComboBox>().Single(c=>c.Items.Contains("Ocean")).SelectedItem="Ocean";
                            stage=1;settings.Controls.OfType<Button>().Single(b=>b.Name=="OrbitCustomizeAppearance").PerformClick();
                        }else if(stage==1&&editor!=null){
                            var hex=editor.Controls.OfType<TextBox>().Single(t=>t.Name=="OrbitColorHex2");
                            var apply=editor.Controls.OfType<Button>().Single(b=>b.Name=="OrbitUseColors");
                            Require(hex.Text=="#6EE2F1","Custom editor did not copy the active palette.");
                            hex.Text="#XYZ";Require(!apply.Enabled,"Malformed hex could be saved.");
                            hex.Text="#000000";Require(!apply.Enabled,"Unreadable accent could be saved.");
                            hex.Text="#C9A7FF";
                            Require(apply.Enabled&&form.gold.ToArgb()==C("C9A7FF").ToArgb(),"Valid hex did not live-preview.");
                            using(var preview=new Bitmap(editor.ClientSize.Width,editor.ClientSize.Height)){
                                editor.DrawToBitmap(preview,editor.ClientRectangle);
                                preview.Save(Path.Combine(output,"appearance-custom.png"),ImageFormat.Png);
                            }
                            editor.Controls.OfType<Button>().Single(b=>b.Text=="Reset colors").PerformClick();
                            Require(form.BackColor.ToArgb()==C("0C101C").ToArgb(),"Reset did not restore League colors.");
                            stage=2;editor.Controls.OfType<Button>().Single(b=>b.Text=="Cancel").PerformClick();
                        }else if(stage==2&&editor==null&&settings!=null){
                            Require(form.theme==8&&form.BackColor.ToArgb()==C("071B25").ToArgb(),"Nested editor Cancel did not restore the prior theme.");
                            stage=3;settings.Controls.OfType<Button>().Single(b=>b.Name=="OrbitCustomizeAppearance").PerformClick();
                        }else if(stage==3&&editor!=null){
                            editor.Controls.OfType<TextBox>().Single(t=>t.Name=="OrbitColorHex2").Text="#C9A7FF";
                            stage=4;editor.Controls.OfType<Button>().Single(b=>b.Name=="OrbitUseColors").PerformClick();
                        }else if(stage==4&&editor==null&&settings!=null){
                            Require(form.theme==CustomAccent&&form.gold.ToArgb()==C("C9A7FF").ToArgb()&&!File.Exists(form.settingsFile),"Custom edit was not staged safely.");
                            stage=5;settings.Controls.OfType<Button>().Single(b=>b.Text=="Apply").PerformClick();timer.Stop();
                        }
                    }catch(Exception ex){
                        error=ex.Message;timer.Stop();
                        foreach(var dialog in Application.OpenForms.Cast<Form>().Where(f=>f!=form).ToArray())dialog.Close();
                    }
                };
                timer.Start();form.Settings();
                Require(error==null,error);
                Require(stage==5&&File.ReadAllLines(form.settingsFile)[9].StartsWith("appearance-v1|6|"),"Custom color lifecycle was not persisted.");
                Console.WriteLine("Global appearance preview, hex validation, custom/reset/cancel and persistence checks passed.");
            }
        }finally{Directory.Delete(temp,true);}
    }

    static void CheckDashboardFpsFooter(){
        using(var form=new Orbit()){
            form.deck=false;
            form.fpsConfig.Enabled=false;
            form.fpsConfig.Tool="";
            foreach(int width in new[]{740,1920}){
                form.ClientSize=new Size(width,550);
                form.fpsText="N/A";
                Require(form.FpsCaption().Contains("PRESENTMON REQUIRED"),"Unavailable FPS lost its setup guidance.");
                var withCaption=form.FpsFooterReadout(true);
                form.fpsText="51 FPS";
                form.frameDetail="Capturing";
                Require(form.FpsCaption()=="","A valid FPS reading repeated its provider name.");
                var onlyNumber=form.FpsFooterReadout(false);
                Require(withCaption.Location==onlyNumber.Location&&withCaption.Width==onlyNumber.Width&&
                    onlyNumber.Bottom==form.H&&withCaption.Bottom<onlyNumber.Bottom,
                    "The numeric FPS readout was not centered in the existing Dashboard footer.");
            }
        }
    }

    static void CheckDashboardCorners(){
        using(var form=new Orbit()){
            form.deck=false;
            foreach(int width in new[]{740,800,1920,2560}){
                form.ClientSize=new Size(width,width>=1440?720:480);
                var mark=form.BrandMarkBounds();
                Require(mark.X>=form.UiMargin+3&&mark.Y>=10&&form.HeaderBottom-mark.Bottom>=10&&
                    mark.Right<=form.HeaderButton(0).Left-8&&form.HeaderBottom-form.HeaderButton(0).Bottom>=8,
                    "ORBIT Heritage mark or Dashboard header had cramped edge or navigation spacing.");
                foreach(int accent in new[]{4,FestiveAccent}){
                    form.theme=accent;form.ApplyOrbitPalette();
                    int gap=width>=1440?20:12,margin=form.UiMargin;
                    int body=form.H-form.HeaderBottom-form.FooterHeight-gap,top=body*59/100;
                    int panelWidth=form.W-2*margin,card=(panelWidth-2*gap)/3,half=(panelWidth-gap)/2;
                    var cards=new[]{
                        new Rectangle(margin,form.HeaderBottom,card,top),
                        new Rectangle(margin+card+gap,form.HeaderBottom,card,top),
                        new Rectangle(margin+2*(card+gap),form.HeaderBottom,panelWidth-2*(card+gap),top),
                        new Rectangle(margin,form.HeaderBottom+top+gap,half,body-top),
                        new Rectangle(margin+half+gap,form.HeaderBottom+top+gap,panelWidth-half-gap,body-top)
                    };
                    int inkColor=form.gold.ToArgb();
                    using(var canvas=new Bitmap(form.W,form.H))
                    using(var graphics=Graphics.FromImage(canvas)){
                        form.OnPaint(new PaintEventArgs(graphics,form.ClientRectangle));
                        // The Heritage planet must stay visible in both palettes and
                        // all supported header widths, even beneath the festive hat.
                        int brandPixels=0;
                        for(int y=mark.Top;y<mark.Bottom;y++)
                            for(int x=mark.Left;x<mark.Right;x++){
                                Color pixel=canvas.GetPixel(x,y),brand=form.BrandMarkColor;
                                if(Math.Abs(pixel.R-brand.R)<12&&Math.Abs(pixel.G-brand.G)<12&&
                                    Math.Abs(pixel.B-brand.B)<12&&pixel.A>=230)brandPixels++;
                            }
                        Require(brandPixels>=8,"Heritage planet became invisible at "+width+" / "+accent);
                        foreach(var r in cards){
                            int arm=Math.Min(width>=1440?24:16,Math.Min(r.Width,r.Height)/4);
                            int stroke=width>=1440?2:1;
                            for(int y=0;y<arm;y++)for(int x=0;x<arm;x++){
                                bool edge=(y<stroke||x<stroke);
                                // The card title can legitimately use gold in the
                                // corner's inner quadrant; only sample the frame.
                                if(!edge&&x>stroke&&y>stroke)continue;
                                Require((canvas.GetPixel(r.Left+x,r.Top+y).ToArgb()==inkColor)==edge&&
                                    (canvas.GetPixel(r.Right-1-x,r.Top+y).ToArgb()==inkColor)==edge&&
                                    (canvas.GetPixel(r.Left+x,r.Bottom-1-y).ToArgb()==inkColor)==edge&&
                                    (canvas.GetPixel(r.Right-1-x,r.Bottom-1-y).ToArgb()==inkColor)==edge,
                                    "Dashboard corner marks did not mirror exactly at "+width+" / "+accent+
                                    " / "+r+" / "+x+","+y+"; "+canvas.GetPixel(r.Left+x,r.Top+y)+
                                    ", "+canvas.GetPixel(r.Right-1-x,r.Top+y)+", "+
                                    canvas.GetPixel(r.Left+x,r.Bottom-1-y)+", "+canvas.GetPixel(r.Right-1-x,r.Bottom-1-y));
                            }
                            Require(canvas.GetPixel(r.Left+arm,r.Top).ToArgb()!=inkColor&&
                                canvas.GetPixel(r.Right-1-arm,r.Bottom-1).ToArgb()!=inkColor,
                                "A corner mark exceeded its arm length.");
                        }
                    }
                    var clip=new Rectangle(cards[0].Left,cards[0].Top,12,6);
                    using(var partial=new Bitmap(form.W,form.H))
                    using(var g=Graphics.FromImage(partial)){
                        g.SetClip(clip);
                        form.OnPaint(new PaintEventArgs(g,clip));
                        Require(partial.GetPixel(clip.Left,clip.Top).ToArgb()==inkColor&&
                            partial.GetPixel(clip.Right,clip.Top).A==0&&partial.GetPixel(clip.Left,clip.Bottom).A==0,
                            "Dashboard corners did not respect a small window repaint.");
                    }
                }
            }
        }
    }

    static void SaveSpoonerPlacementPreview(Orbit owner,string output,Size companionSize,string name){
        // Generic header geometry only; actual Orbit controls, no third-party
        // assets, screen capture, or vendor code.
        using(var overlay=new SpoonerReturnWindow(owner,System.Diagnostics.Process.GetCurrentProcess(),false,IntPtr.Zero,true)){
            var companion=new Rectangle(Point.Empty,companionSize);
            var desired=new Size(240,42);
            var position=SpoonerReturnBounds(companion,desired);
            Require(!position.IsEmpty,"Synthetic reference header slot unavailable.");
            overlay.UpdateReturnAppearance(1f,position);
            overlay.ClientSize=position.Size;
            var screen=SystemInformation.VirtualScreen;
            overlay.Location=new Point(screen.Left-1800,screen.Top-900);
            overlay.Show();overlay.PerformLayout();
            var controlsList=overlay.Controls.Cast<Control>().Where(c=>c.Visible).ToArray();
            Require(controlsList.Length==5&&controlsList.Any(c=>c.Name=="SpoonerMoveGrip")&&
                controlsList.Any(c=>c.Name=="SpoonerResizeGrip")&&controlsList.Any(c=>c.Name=="SpoonerResetPlacementButton")&&
                controlsList.Any(c=>c.Name=="SpoonerDismissButton")&&controlsList.Any(c=>c.Name=="SpoonerReturnButton"),
                "Return, movement, resize, reset and dismiss must remain separately available.");
            for(int i=0;i<controlsList.Length;i++)
                for(int j=i+1;j<controlsList.Length;j++)
                    Require(!controlsList[i].Bounds.IntersectsWith(controlsList[j].Bounds),"Companion control targets overlap.");
            using(var controls=new Bitmap(position.Width,position.Height))
            using(var header=new Bitmap(companion.Width,128))
            using(var g=Graphics.FromImage(header))
            using(var captionFont=new Font("Segoe UI",13f,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var labelFont=new Font("Segoe UI",12f,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var border=new Pen(Color.FromArgb(90,104,116))){
                overlay.DrawToBitmap(controls,new Rectangle(Point.Empty,controls.Size));
                var palette=new System.Collections.Generic.HashSet<int>();
                for(int y=0;y<controls.Height;y++)for(int x=0;x<controls.Width;x++)
                    palette.Add(controls.GetPixel(x,y).ToArgb());
                Require(palette.Count>=3,"Actual return control preview was blank.");
                g.Clear(Color.FromArgb(15,19,27));
                TextRenderer.DrawText(g,"SYNTHETIC COMPANION HEADER  /  ORBIT RETURN PLACEMENT",captionFont,
                    new Rectangle(18,64,companion.Width-36,23),Color.Gainsboro,
                    TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g,"Reference markers only — not a Spooner screenshot",labelFont,
                    new Rectangle(18,90,companion.Width-36,20),Color.Silver,
                    TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
                int markerEnd=(int)Math.Round(companion.Width*0.718);
                int updaterStart=(int)Math.Floor(companion.Width*0.823);
                var left=new Rectangle(Math.Max(0,markerEnd-140),position.Top,139,position.Height-1);
                var right=new Rectangle(updaterStart,position.Top,130,position.Height-1);
                g.DrawRectangle(border,left);g.DrawRectangle(border,right);
                TextRenderer.DrawText(g,"NEARBY CONTROLS",labelFont,left,Color.Silver,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g,"STATUS AREA",labelFont,right,Color.Silver,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
                g.DrawImageUnscaled(controls,position.Left,position.Top);
                header.Save(Path.Combine(output,name),ImageFormat.Png);
            }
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
