using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

static class OrbitVisualSmoke {
    [STAThread] static void Main(string[] args){Orbit.RunVisualSmoke(args);}
}

partial class Orbit {
    public static void RunVisualSmoke(string[] args){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string output=args.Length>0?args[0]:"preview";
        Directory.CreateDirectory(output);
        CheckRuntimeWork();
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
            form.profiles[0]="Home";form.profiles[1]="Page 2";form.profiles[2]="Page 3";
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
        }
    }

    static void Require(bool condition,string message){
        if(!condition)throw new InvalidOperationException(message);
    }
    static void CheckRuntimeWork(){
        using(var form=new Orbit()){
            form.deck=true;form.bank=0;form.checkOrbitUpdates=false;form.gpuMode=3;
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
