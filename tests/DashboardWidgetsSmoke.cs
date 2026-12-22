using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Orbit {
    static void CheckDashboardWidgets(string output){
        var stock=DefaultDashboardWidgets();
        Require(DashValidBoard(stock)&&stock.Length==5,"Default Dashboard board is invalid.");
        DashWidget added;
        Require(!DashTryPlace(stock,DashKind.Fps,DashMode.Number,out added),"A full Dashboard silently overlapped a widget.");
        var swapped=DashMove(stock,0,stock[1].Grid,false);
        Require(swapped!=null&&swapped[0].Grid==stock[1].Grid&&swapped[1].Grid==stock[0].Grid,"Same-size drag did not swap occupied cards.");
        Require(DashMove(stock,0,new Rectangle(1,0,4,6),false)==null,"An overlapping move was accepted.");
        Require(DashMove(stock,0,new Rectangle(0,0,2,2),true)==null,"A too-small resize was accepted.");
        Require(!DashAllowedSize(DashKind.Fps,DashMode.Number,new Size(12,10))&&!DashAllowedSize(DashKind.Cpu,DashMode.Graph,new Size(3,8))&&
            !DashAllowedSize(DashKind.Network,DashMode.Detailed,new Size(4,4))&&!DashAllowedSize(DashKind.Vram,DashMode.Bar,new Size(4,7)),
            "A distorted or unreadable widget size was accepted.");
        Require(DashAllowedSize(DashKind.Fps,DashMode.Number,new Size(4,6))&&DashAllowedSize(DashKind.Cpu,DashMode.Graph,new Size(6,5))&&
            DashAllowedSize(DashKind.Network,DashMode.Detailed,new Size(6,4)),"Useful widget proportions were restricted.");
        var stopped=DashSnapResize(stock,0,new Size(12,10));
        Require(stopped==stock[0].Grid,"Resizing through neighboring cards did not stop safely.");
        var single=new[]{new DashWidget(DashKind.Fps,DashMode.Number,new Rectangle(0,0,4,4))};
        var large=DashSnapResize(single,0,new Size(12,10));var small=DashSnapResize(single,0,new Size(1,1));
        Require(large.Width<=8&&large.Height<=6&&DashAllowedSize(DashKind.Fps,DashMode.Number,large.Size)&&small.Size==new Size(3,3),
            "Resize did not snap to the safe size envelope.");
        var shrunk=DashMove(stock,0,new Rectangle(0,0,4,4),true);
        Require(shrunk!=null,"A valid resize failed.");
        var partial=stock.Skip(1).ToArray();
        Require(DashTryPlace(partial,DashKind.Fps,DashMode.Number,out added)&&DashValidBoard(partial.Concat(new[]{added}).ToArray()),"Widget auto-placement failed.");
        DashWidget[] decoded;DashPreset[] presets;
        var layout=new[]{new DashPreset("Gaming",swapped)};
        Require(DashDecodeState(DashEncodeState(stock,layout),out decoded,out presets)&&DashEqual(decoded,stock)&&DashEqual(presets[0].Widgets,swapped),"Named Dashboard layouts did not round trip.");
        Require(!DashDecode("0,0,2147483647,0,4,6",out decoded)&&!DashDecode("0,0,0,0,4,6;1,0,0,0,4,6",out decoded),"Invalid coordinates or overlapping stored layout was accepted.");

        string temp=Path.Combine(Path.GetTempPath(),"OrbitDashboardWidgetSmoke-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try{
            using(var form=new Orbit()){
                form.config=Path.Combine(temp,"deck.txt");form.dashboardWidgets=stock;form.dashboardPresets=new DashPreset[0];
                form.checkOrbitUpdates=false;form.gpuMode=3;form.fpsConfig.Enabled=false;form.FormBorderStyle=FormBorderStyle.None;
                form.ClientSize=new Size(1240,550);
                form.d=new Data{cpu=36,gpu=62,ram=11.2,total=31.8,heat=53,power=82,vt=8,vr=4,down=24.1,up=2.6,
                    driveNames=new[]{"System volume","Data volume"},free=new[]{340.0,640.0},size=new[]{512.0,1024.0}};
                foreach(int width in new[]{740,800,1120,1920,2560}){
                    form.ClientSize=new Size(width,width>=1440?720:480);
                    Require(form.DashboardBoard.All(w=>form.DashboardBody().Contains(form.DashboardWidgetBounds(w.Grid))),"Dashboard grid escaped display at "+width);
                    foreach(int palette in new[]{4,FestiveAccent}){
                        form.PreviewAppearance(palette,null);
                        foreach(var kind in (DashKind[])Enum.GetValues(typeof(DashKind)))foreach(var style in DashModes(kind)){
                            var min=DashMinimum(kind,style);
                            var box=form.DashboardWidgetBounds(new Rectangle(0,0,min.Width,min.Height));
                            Require(box.Width>=155&&box.Height>=68,"Widget minimum is too small on "+width+" / "+kind+" / "+style);
                            if(kind==DashKind.Network||kind==DashKind.Storage)
                                Require(box.Width>=300&&box.Height>=100,"Detailed status panel was too narrow or short.");
                        }
                    }
                }
                form.Show();Application.DoEvents();
                form.ClientSize=new Size(1240,550);
                form.PreviewAppearance(4,null);
                Require(form.DashboardStock&&form.DashboardNeededReadings()==Dashboard,"Stock metrics changed.");
                form.BeginDashboardEditing();
                Require(form.DashboardEditing&&form.dashboardDraft!=form.dashboardWidgets,"Edit did not stage a separate draft.");
                var bounds=form.DashboardWidgetBounds(stock[0].Grid);
                var grip=form.DashboardGrip(bounds);var gripStart=new Point(grip.Right-6,grip.Bottom-6);
                form.DashboardPointerDown(new MouseEventArgs(MouseButtons.Left,1,gripStart.X,gripStart.Y,0));
                form.DashboardPointerMove(new MouseEventArgs(MouseButtons.Left,0,gripStart.X+form.W,gripStart.Y+form.H,0));
                Require(form.dashPlacement!=null&&form.dashPlacement[0].Grid==stock[0].Grid,"Real resize did not stop at neighboring cards.");
                form.DashboardPointerUp(new MouseEventArgs(MouseButtons.Left,1,gripStart.X+form.W,gripStart.Y+form.H,0));
                var target=form.DashboardWidgetBounds(stock[1].Grid);
                Point start=new Point(bounds.Left+40,bounds.Top+45),end=new Point(target.Left+40,target.Top+45);
                form.DashboardPointerDown(new MouseEventArgs(MouseButtons.Left,1,start.X,start.Y,0));
                form.DashboardPointerMove(new MouseEventArgs(MouseButtons.Left,0,end.X,end.Y,0));
                Require(form.dashPlacement!=null&&form.dashPlacement[0].Grid==stock[1].Grid&&DashEqual(form.DashboardBoard,stock),"Dragging did not present a non-destructive swap preview. index="+form.dashDragIndex+" candidate="+form.dashCandidate+" captured="+form.Capture);
                form.DashboardPointerUp(new MouseEventArgs(MouseButtons.Left,1,end.X,end.Y,0));
                Require(form.DashboardBoard[0].Grid==stock[1].Grid&&!File.Exists(form.DashboardLayoutFile),"Widget drop wrote before Done.");
                form.CancelDashboardEditing();
                Require(form.DashboardStock&&DashEqual(form.dashboardWidgets,stock),"Cancel did not restore the layout.");
                form.BeginDashboardEditing();
                using(var timer=new Timer{Interval=70}){
                    string error="Widget editor was not exercised.";
                    timer.Tick+=(sender,args)=>{
                        var editor=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Dashboard · Add widget");
                        if(editor==null)return;timer.Stop();
                        try{
                            editor.Controls.OfType<ComboBox>().Single(c=>c.Name=="DashboardWidgetKind").SelectedItem="Live FPS";
                            var save=editor.Controls.OfType<Button>().Single(b=>b.Name=="DashboardWidgetSave");
                            Require(!save.Enabled,"Full board unexpectedly allowed an overlapping add.");
                            editor.Controls.OfType<ComboBox>().Single(c=>c.Name=="DashboardWidgetPlacement").SelectedIndex=1;
                            Require(save.Enabled,"Replacement of an occupied card was unavailable.");
                            using(var bitmap=new Bitmap(editor.ClientSize.Width,editor.ClientSize.Height)){
                                editor.DrawToBitmap(bitmap,editor.ClientRectangle);bitmap.Save(Path.Combine(output,"dashboard-widget-library.png"));
                            }
                            save.PerformClick();error=null;
                        }catch(Exception ex){error=ex.Message;editor.Close();}
                    };
                    timer.Start();form.DashboardWidgetDialog(-1);Require(error==null,error);
                }
                Require(form.DashboardBoard[0].Kind==DashKind.Fps&&!File.Exists(form.DashboardLayoutFile),"Replacement did not stage the selected widget.");
                form.SetDashboardDraft(new[]{new DashWidget(DashKind.Fps,DashMode.Number,new Rectangle(0,0,4,4)),
                    new DashWidget(DashKind.Clock,DashMode.Number,new Rectangle(4,0,4,4)),
                    new DashWidget(DashKind.GpuTemperature,DashMode.Graph,new Rectangle(0,4,6,6)),
                    new DashWidget(DashKind.Vram,DashMode.Bar,new Rectangle(6,4,6,6))});
                Require(form.DashboardNeededReadings()==(Reading.Fps|Reading.Temperature|Reading.GpuDetails),"Dashboard demanded hidden sensors.");
                form.dashboardPresetDraft=new[]{new DashPreset("Gaming",(DashWidget[])form.DashboardBoard.Clone())};
                form.fpsText="82 FPS";form.ClientSize=new Size(1920,720);
                form.d=new Data{heat=58,vr=9.7,vt=16};
                form.history.Clear();
                for(int i=0;i<60;i++)form.history.Add(new Data{heat=55+3*Math.Sin(i*.12)+2*Math.Cos(i*.37)});
                Require(!form.DashboardAddSlot().IsEmpty,"Edit mode did not expose a free-space add target.");
                SaveVisual(form,output,"dashboard-widget-edit.png");
                Require(DashTryPlace(form.DashboardBoard,DashKind.Uptime,DashMode.Number,out added),"Free-space widget placement failed.");
                form.SetDashboardDraft(form.DashboardBoard.Concat(new[]{added}).ToArray());
                form.dashboardPresetDraft=new[]{new DashPreset("Gaming",(DashWidget[])form.DashboardBoard.Clone())};
                Require(form.SaveDashboardEditing()&&File.Exists(form.DashboardLayoutFile),"Done did not persist the Dashboard draft.");
                Require(!form.DashboardEditing&&form.dashboardPresets.Length==1,"Done left the board in edit mode.");
                form.d=new Data{heat=58,vr=9.7,vt=16};
                SaveVisual(form,output,"dashboard-widget-custom.png");
                form.dashboardWidgets=stock;form.dashboardPresets=new DashPreset[0];form.LoadDashboardLayout();
                Require(form.dashboardWidgets.Length==5&&form.dashboardWidgets[0].Kind==DashKind.Fps&&form.dashboardPresets[0].Name=="Gaming","Dashboard did not restore saved layout and preset.");
                form.BeginDashboardEditing();
                form.SetDashboardDraft(new[]{
                    new DashWidget(DashKind.Network,DashMode.Detailed,new Rectangle(0,0,6,4)),
                    new DashWidget(DashKind.Storage,DashMode.Detailed,new Rectangle(6,0,6,4)),
                    new DashWidget(DashKind.Cpu,DashMode.Graph,new Rectangle(0,4,4,6)),
                    new DashWidget(DashKind.Fps,DashMode.Number,new Rectangle(4,4,4,6)),
                    new DashWidget(DashKind.Download,DashMode.Number,new Rectangle(8,4,4,6))});
                form.ClientSize=new Size(740,480);
                form.d=new Data{cpu=42,down=9876.5,up=1234.5,ping=27,driveNames=new[]{"System volume","Data volume"},free=new[]{1000.0,2048.0},size=new[]{2000.0,4096.0}};
                form.fpsText="1234 FPS";
                using(var bitmap=new Bitmap(180,100))using(var graphics=Graphics.FromImage(bitmap)){
                    form.g=graphics;
                    int pixel=form.FitWidgetText("9876.5 Mbps",155,70,54);
                    var measured=TextRenderer.MeasureText(graphics,"9876.5 Mbps",form.fonts[pixel+"_True"],new Size(int.MaxValue,int.MaxValue),TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
                    Require(measured.Width<=155&&measured.Height<=70,"Long metric value did not scale to its card.");
                    form.g=null;
                }
                SaveVisual(form,output,"dashboard-compact-sizing.png");
                form.SetDashboardDraft(DefaultDashboardWidgets());form.CancelDashboardEditing();
                Require(form.dashboardWidgets[0].Kind==DashKind.Fps,"Cancel overwrote saved custom layout.");
                Require(form.DashboardNeededReadings()==(Reading.Fps|Reading.Temperature|Reading.GpuDetails),"Restored layout started hidden sensors.");
            }
        }finally{Directory.Delete(temp,true);}
        Console.WriteLine("Dashboard widget grid, live drag, replacement, edit/cancel/done, presets and demand checks passed.");
    }
}
