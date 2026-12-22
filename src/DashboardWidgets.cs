using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

partial class Orbit {
    const int DashboardColumns=12, DashboardRows=10, DashboardMaxWidgets=20, DashboardMaxPresets=12;
    const string DashboardMagic="ORBIT-DASHBOARD-1";
    enum DashKind {Cpu,Gpu,Memory,Network,Storage,Fps,GpuTemperature,GpuPower,Vram,Download,Upload,RouterPing,Drive1,Drive2,Clock,Uptime,SystemInfo,CpuTemperature,CpuPower,CpuClock,GpuClock,GpuHotspot,FanSpeed,SsdTemperature,GpuSensorTemperature,GpuSensorPower,AdvancedSensor}
    enum DashMode {Detailed,Number,Graph,Bar}
    sealed class DashWidget {
        internal readonly DashKind Kind;
        internal readonly DashMode Mode;
        internal readonly Rectangle Grid;
        internal readonly string SensorId,SensorType,SensorCaption;
        internal DashWidget(DashKind kind,DashMode mode,Rectangle grid,string sensorId="",string sensorType="",string sensorCaption=""){
            Kind=kind;Mode=mode;Grid=grid;SensorId=sensorId;SensorType=sensorType;SensorCaption=sensorCaption;
        }
        internal DashWidget With(Rectangle grid){return new DashWidget(Kind,Mode,grid,SensorId,SensorType,SensorCaption);}
        internal DashWidget WithSensor(LhmSensor sensor){return new DashWidget(Kind,Mode,Grid,sensor.Id,sensor.Type,AdvancedText(sensor.Caption));}
    }
    sealed class DashPreset {
        internal readonly string Name;
        internal readonly DashWidget[] Widgets;
        internal DashPreset(string name,DashWidget[] widgets){Name=name;Widgets=widgets;}
    }
    static readonly DashWidget[] StockDashboardWidgets=new[]{
            new DashWidget(DashKind.Cpu,DashMode.Detailed,new Rectangle(0,0,4,6)),
            new DashWidget(DashKind.Gpu,DashMode.Detailed,new Rectangle(4,0,4,6)),
            new DashWidget(DashKind.Memory,DashMode.Detailed,new Rectangle(8,0,4,6)),
            new DashWidget(DashKind.Network,DashMode.Detailed,new Rectangle(0,6,6,4)),
            new DashWidget(DashKind.Storage,DashMode.Detailed,new Rectangle(6,6,6,4))
        };
    static DashWidget[] DefaultDashboardWidgets(){return (DashWidget[])StockDashboardWidgets.Clone();}
    DashWidget[] dashboardWidgets=DefaultDashboardWidgets(),dashboardDraft;
    DashPreset[] dashboardPresets=new DashPreset[0],dashboardPresetDraft;
    DashWidget[] DashboardBoard {get{return dashboardDraft??dashboardWidgets;}}
    DashPreset[] DashboardPresets {get{return dashboardPresetDraft??dashboardPresets;}}
    bool DashboardEditing {get{return dashboardDraft!=null&&!deck;}}
    string DashboardLayoutFile {get{return Path.Combine(Path.GetDirectoryName(config),"dashboard-layout-v1.txt");}}
    static string DashName(DashKind kind){
        switch(kind){
            case DashKind.Cpu:return "CPU usage";
            case DashKind.Gpu:return "GPU usage";
            case DashKind.Memory:return "Memory";
            case DashKind.Network:return "Network overview";
            case DashKind.Storage:return "Storage overview";
            case DashKind.Fps:return "Live FPS";
            case DashKind.GpuTemperature:return "GPU temperature";
            case DashKind.GpuPower:return "GPU power";
            case DashKind.Vram:return "Video memory (VRAM)";
            case DashKind.Download:return "Download speed";
            case DashKind.Upload:return "Upload speed";
            case DashKind.RouterPing:return "Router ping";
            case DashKind.Drive1:return "First drive free";
            case DashKind.Drive2:return "Second drive free";
            case DashKind.Clock:return "Clock";
            case DashKind.Uptime:return "PC uptime";
            case DashKind.CpuTemperature:return "CPU temperature";
            case DashKind.CpuPower:return "CPU package power";
            case DashKind.CpuClock:return "CPU clock speed";
            case DashKind.GpuClock:return "GPU clock speed";
            case DashKind.GpuHotspot:return "GPU hotspot temperature";
            case DashKind.FanSpeed:return "Fan speed (RPM)";
            case DashKind.SsdTemperature:return "Drive temperature";
            case DashKind.GpuSensorTemperature:return "GPU temperature (advanced)";
            case DashKind.GpuSensorPower:return "GPU power (advanced)";
            case DashKind.AdvancedSensor:return "Any advanced hardware sensor";
            default:return "System information";
        }
    }
    static string DashDescription(DashKind kind){
        if(IsAdvancedWidget(kind))return "Choose the exact sensor from LibreHardwareMonitor (optional).";
        switch(kind){
            case DashKind.Cpu:return "Processor load and recent usage history";
            case DashKind.Gpu:return "Graphics load and supported GPU metrics";
            case DashKind.Memory:return "Used and available system memory";
            case DashKind.Network:return "Download, upload and optional router latency";
            case DashKind.Storage:return "Free space and health of selected drives";
            case DashKind.Fps:return "Live FPS from your configured capture source";
            case DashKind.GpuTemperature:case DashKind.GpuPower:case DashKind.Vram:return "Available with a supported GPU monitoring source";
            case DashKind.RouterPing:return "Uses the optional router ping setting";
            case DashKind.Clock:return "Local date and time";
            case DashKind.Uptime:return "Time since Windows started";
            case DashKind.SystemInfo:return "Processor, GPU and installed memory";
            default:return "Live reading from the configured data source";
        }
    }
    static bool DashDetailed(DashKind kind){return kind==DashKind.Cpu||kind==DashKind.Gpu||kind==DashKind.Memory||kind==DashKind.Network||kind==DashKind.Storage;}
    static bool DashPercentage(DashKind kind){return kind==DashKind.Cpu||kind==DashKind.Gpu||kind==DashKind.Memory||kind==DashKind.Vram||kind==DashKind.Drive1||kind==DashKind.Drive2;}
    static DashMode[] DashModes(DashKind kind){
        if(kind==DashKind.Network||kind==DashKind.Storage)return new[]{DashMode.Detailed};
        if(DashDetailed(kind))return new[]{DashMode.Detailed,DashMode.Number,DashMode.Graph,DashMode.Bar};
        if(kind==DashKind.Vram)return new[]{DashMode.Number,DashMode.Graph,DashMode.Bar};
        if(kind==DashKind.GpuTemperature||IsAdvancedWidget(kind))return new[]{DashMode.Number,DashMode.Graph};
        if(DashPercentage(kind))return new[]{DashMode.Number,DashMode.Bar};
        return new[]{DashMode.Number};
    }
    // Grid units are responsive. Each family has a minimum readable footprint,
    // a deliberate maximum, and sensible shape ratios. No arbitrary 1-cell
    // slivers or giant full-board numbers can be stored or created.
    static Size DashMinimum(DashKind kind,DashMode mode){
        if(kind==DashKind.Network||kind==DashKind.Storage)return new Size(6,4);
        if(kind==DashKind.SystemInfo||mode==DashMode.Detailed||mode==DashMode.Graph)return new Size(4,4);
        if(mode==DashMode.Bar)return new Size(4,3);
        return new Size(3,3);
    }
    static Size DashMaximum(DashKind kind,DashMode mode){
        if(kind==DashKind.Network||kind==DashKind.Storage)return new Size(12,6);
        if(mode==DashMode.Graph)return new Size(12,7);
        if(mode==DashMode.Bar)return new Size(10,6);
        if(mode==DashMode.Detailed)return new Size(8,7);
        return new Size(8,6);
    }
    static bool DashAllowedSize(DashKind kind,DashMode mode,Size size){
        Size min=DashMinimum(kind,mode),max=DashMaximum(kind,mode);
        if(size.Width<min.Width||size.Height<min.Height||size.Width>max.Width||size.Height>max.Height)return false;
        bool requiresWidth=kind==DashKind.Network||kind==DashKind.Storage||mode==DashMode.Bar;
        if(requiresWidth&&size.Width<size.Height)return false;
        // Maintain a usable portrait/landscape balance in grid units, independently of the monitor's aspect.
        if(size.Width*3<size.Height*2)return false;
        int maxRatio=mode==DashMode.Graph||mode==DashMode.Bar||kind==DashKind.Network||kind==DashKind.Storage?3:2;
        return size.Width<=size.Height*maxRatio;
    }
    static Size DashPreferred(DashKind kind,DashMode mode){
        if(kind==DashKind.Network||kind==DashKind.Storage)return new Size(6,4);
        if(mode==DashMode.Detailed)return new Size(4,6);
        if(kind==DashKind.SystemInfo)return new Size(5,4);
        return new Size(4,4);
    }
    // Choose the nearest legal footprint at the existing top-left anchor.
    // In-use space is a hard boundary: resizing stays at the last usable shape
    // rather than leaving an invalid preview or pushing adjacent cards around.
    static Rectangle DashSnapResize(DashWidget[] board,int index,Size desired){
        var original=board[index];var grid=original.Grid;
        var min=DashMinimum(original.Kind,original.Mode);var max=DashMaximum(original.Kind,original.Mode);
        Rectangle best=grid;int score=int.MaxValue,area=-1;
        for(int h=min.Height;h<=Math.Min(max.Height,DashboardRows-grid.Y);h++)
            for(int w=min.Width;w<=Math.Min(max.Width,DashboardColumns-grid.X);w++){
                if(!DashAllowedSize(original.Kind,original.Mode,new Size(w,h)))continue;
                var r=new Rectangle(grid.X,grid.Y,w,h);bool occupied=false;
                for(int i=0;i<board.Length;i++)if(i!=index&&r.IntersectsWith(board[i].Grid)){occupied=true;break;}
                if(occupied)continue;
                int dx=w-desired.Width,dy=h-desired.Height,distance=dx*dx+dy*dy;
                if(distance<score||(distance==score&&w*h>area)){score=distance;area=w*h;best=r;}
            }
        return best;
    }
    static string DashSizeGuide(DashKind kind,DashMode mode){
        var min=DashMinimum(kind,mode);var max=DashMaximum(kind,mode);
        return "Safe footprint: "+min.Width+"–"+max.Width+" columns, "+min.Height+"–"+max.Height+" rows. Proportions and neighboring cards are protected.";
    }
    static bool DashValid(DashWidget widget){
        if(widget==null||!Enum.IsDefined(typeof(DashKind),widget.Kind)||!DashModes(widget.Kind).Contains(widget.Mode))return false;
        if(IsAdvancedWidget(widget.Kind)){
            if(!AdvancedId(widget.SensorId)||AdvancedUnit(widget.SensorType)==""||String.IsNullOrWhiteSpace(widget.SensorCaption)||widget.SensorCaption.Length>100||widget.SensorCaption.Any(char.IsControl))return false;
        }else if(widget.SensorId!=""||widget.SensorType!=""||widget.SensorCaption!="")return false;
        var r=widget.Grid;
        return r.X>=0&&r.Y>=0&&DashAllowedSize(widget.Kind,widget.Mode,r.Size)&&r.Width<=DashboardColumns&&r.Height<=DashboardRows&&
            r.X<=DashboardColumns-r.Width&&r.Y<=DashboardRows-r.Height;
    }
    static bool DashValidBoard(DashWidget[] board){
        if(board==null||board.Length>DashboardMaxWidgets)return false;
        for(int i=0;i<board.Length;i++){
            if(!DashValid(board[i]))return false;
            for(int j=0;j<i;j++)if(board[i].Grid.IntersectsWith(board[j].Grid))return false;
        }
        return true;
    }
    static bool DashEqual(DashWidget[] a,DashWidget[] b){
        if(a.Length!=b.Length)return false;
        for(int i=0;i<a.Length;i++)if(a[i].Kind!=b[i].Kind||a[i].Mode!=b[i].Mode||a[i].Grid!=b[i].Grid||a[i].SensorId!=b[i].SensorId||a[i].SensorType!=b[i].SensorType||a[i].SensorCaption!=b[i].SensorCaption)return false;
        return true;
    }
    bool DashboardStock {get{return !DashboardEditing&&DashEqual(dashboardWidgets,StockDashboardWidgets);}}
    static bool DashTryPlace(DashWidget[] board,DashKind kind,DashMode mode,out DashWidget placed){
        placed=null;if(board.Length>=DashboardMaxWidgets)return false;
        Size preferred=DashPreferred(kind,mode),min=DashMinimum(kind,mode);
        foreach(Size size in new[]{preferred,min}.Distinct()){
            for(int y=0;y<=DashboardRows-size.Height;y++)for(int x=0;x<=DashboardColumns-size.Width;x++){
                var candidate=new DashWidget(kind,mode,new Rectangle(x,y,size.Width,size.Height));
                if(board.All(w=>!w.Grid.IntersectsWith(candidate.Grid))){placed=candidate;return true;}
            }
        }
        return false;
    }
    // A full board is still easy to rearrange: a same-sized occupied destination swaps
    // with the dragged widget, while partial overlaps are rejected rather than displaced.
    static DashWidget[] DashMove(DashWidget[] board,int index,Rectangle target,bool resize){
        if(index<0||index>=board.Length)return null;
        var next=(DashWidget[])board.Clone();var original=board[index];
        next[index]=original.With(target);
        if(!resize){
            for(int i=0;i<board.Length;i++)if(i!=index&&board[i].Grid==target&&target.Size==original.Grid.Size){
                next[i]=board[i].With(original.Grid);break;
            }
        }
        return DashValidBoard(next)?next:null;
    }
    static string DashEncode(DashWidget[] widgets){
        return string.Join(";",widgets.Select(w=>{
            string row=string.Join(",",new[]{((int)w.Kind).ToString(CultureInfo.InvariantCulture),((int)w.Mode).ToString(CultureInfo.InvariantCulture),
                w.Grid.X.ToString(CultureInfo.InvariantCulture),w.Grid.Y.ToString(CultureInfo.InvariantCulture),w.Grid.Width.ToString(CultureInfo.InvariantCulture),w.Grid.Height.ToString(CultureInfo.InvariantCulture)});
            if(IsAdvancedWidget(w.Kind))row+=","+Convert.ToBase64String(Encoding.UTF8.GetBytes(w.SensorId))+","+Convert.ToBase64String(Encoding.UTF8.GetBytes(w.SensorType))+","+Convert.ToBase64String(Encoding.UTF8.GetBytes(w.SensorCaption));
            return row;
        }));
    }
    static bool DashDecode(string raw,out DashWidget[] board){
        board=null;if(raw.Length==0){board=new DashWidget[0];return true;}
        var rows=raw.Split(';');if(rows.Length>DashboardMaxWidgets)return false;
        var list=new List<DashWidget>();
        foreach(string row in rows){
            var items=row.Split(',');if(items.Length!=6&&items.Length!=9)return false;
            var n=new int[6];for(int i=0;i<n.Length;i++)if(!int.TryParse(items[i],NumberStyles.None,CultureInfo.InvariantCulture,out n[i]))return false;
            try{
                if(items.Length==9)list.Add(new DashWidget((DashKind)n[0],(DashMode)n[1],new Rectangle(n[2],n[3],n[4],n[5]),
                    Encoding.UTF8.GetString(Convert.FromBase64String(items[6])),Encoding.UTF8.GetString(Convert.FromBase64String(items[7])),Encoding.UTF8.GetString(Convert.FromBase64String(items[8]))));
                else list.Add(new DashWidget((DashKind)n[0],(DashMode)n[1],new Rectangle(n[2],n[3],n[4],n[5])));
            }catch(FormatException){return false;}
        }
        var result=list.ToArray();if(!DashValidBoard(result))return false;
        board=result;return true;
    }
    static string[] DashEncodeState(DashWidget[] board,DashPreset[] presets){
        return new[]{DashboardMagic,DashEncode(board)}.Concat(presets.Select(p=>Convert.ToBase64String(Encoding.UTF8.GetBytes(p.Name))+"|"+DashEncode(p.Widgets))).ToArray();
    }
    static bool DashDecodeState(string[] lines,out DashWidget[] board,out DashPreset[] presets){
        board=null;presets=null;
        if(lines==null||lines.Length<2||lines.Length>DashboardMaxPresets+2||lines[0]!=DashboardMagic||!DashDecode(lines[1],out board))return false;
        var list=new List<DashPreset>();
        try{
            for(int i=2;i<lines.Length;i++){
                var parts=lines[i].Split('|');DashWidget[] layout;
                if(parts.Length!=2||!DashDecode(parts[1],out layout))return false;
                string name=Encoding.UTF8.GetString(Convert.FromBase64String(parts[0]));
                if(name.Length==0||name.Length>32||name.Trim()!=name||name.Any(char.IsControl)||list.Any(p=>p.Name.Equals(name,StringComparison.OrdinalIgnoreCase)))return false;
                list.Add(new DashPreset(name,layout));
            }
        }catch(FormatException){return false;}
        presets=list.ToArray();return true;
    }
    void LoadDashboardLayout(){
        try{
            if(!File.Exists(DashboardLayoutFile))return;
            var file=new FileInfo(DashboardLayoutFile);
            DashWidget[] board;DashPreset[] presets;
            if(file.Length<=65536&&DashDecodeState(File.ReadAllLines(DashboardLayoutFile),out board,out presets)){
                dashboardWidgets=board;dashboardPresets=presets;
            }
            else Notify("Saved Dashboard layout is unreadable. Default shown; original file preserved.");
        }catch(IOException){Notify("Dashboard layout unavailable; default shown.");}
         catch(UnauthorizedAccessException){Notify("Dashboard layout unavailable; default shown.");}
    }
    void BeginDashboardEditing(){
        if(deck||dashboardDraft!=null)return;
        dashboardDraft=(DashWidget[])dashboardWidgets.Clone();
        dashboardPresetDraft=(DashPreset[])dashboardPresets.Clone();
        CancelDashboardDrag();RefreshDashboardToolbar();RefreshWork();Invalidate();
    }
    void CancelDashboardEditing(){
        CancelDashboardDrag();dashboardDraft=null;dashboardPresetDraft=null;
        RefreshDashboardToolbar();RefreshWork();Invalidate();
    }
    bool SaveDashboardEditing(){
        if(dashboardDraft==null||!DashValidBoard(dashboardDraft))return false;
        string path=DashboardLayoutFile,tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllLines(tmp,DashEncodeState(dashboardDraft,dashboardPresetDraft));
            if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
        }catch(Exception ex){OrbitDialog.Show(this,ex.Message,"Dashboard layout not saved");return false;}
        finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        dashboardWidgets=dashboardDraft;dashboardPresets=dashboardPresetDraft;
        dashboardDraft=null;dashboardPresetDraft=null;CancelDashboardDrag();
        RefreshDashboardToolbar();RefreshWork();Invalidate();return true;
    }
    void SetDashboardDraft(DashWidget[] widgets){
        if(dashboardDraft==null||!DashValidBoard(widgets))return;
        dashboardDraft=widgets;RefreshWork();Invalidate();
    }

    int DashGap {get{return W>=1440?20:12;}}
    Rectangle DashboardBody(){return new Rectangle(UiMargin,HeaderBottom,Math.Max(1,W-2*UiMargin),Math.Max(1,H-HeaderBottom-FooterHeight));}
    int DashGridX(int col){var r=DashboardBody();return r.Left+(r.Width+DashGap)*col/DashboardColumns;}
    int DashGridY(int row){
        var r=DashboardBody();int split=(r.Height-DashGap)*59/100+DashGap;
        return r.Top+(row<=6?split*row/6:split+(r.Height+DashGap-split)*(row-6)/4);
    }
    Rectangle DashboardWidgetBounds(Rectangle grid){
        int x=DashGridX(grid.X),y=DashGridY(grid.Y);
        return Rectangle.FromLTRB(x,y,Math.Max(x+1,DashGridX(grid.Right)-DashGap),Math.Max(y+1,DashGridY(grid.Bottom)-DashGap));
    }
    static int NearestTrack(int coordinate,Func<int,int> track,int limit){
        int best=0,dist=int.MaxValue;
        for(int i=0;i<=limit;i++){int d=Math.Abs(coordinate-track(i));if(d<dist){best=i;dist=d;}}
        return best;
    }
    int DashboardHit(Point location){
        for(int i=DashboardBoard.Length-1;i>=0;i--)if(DashboardWidgetBounds(DashboardBoard[i].Grid).Contains(location))return i;
        return -1;
    }
    Rectangle DashboardGrip(Rectangle card){return new Rectangle(card.Right-23,card.Bottom-23,23,23);}
    Rectangle DashboardOptions(Rectangle card){return new Rectangle(card.Right-34,card.Top+3,30,25);}
    int dashDragIndex=-1;
    Point dashDragStart,dashPointer;
    bool dashResize,dashMoved,dashEmptyPressed;
    Rectangle dashCandidate;
    DashWidget[] dashPlacement;
    Rectangle DashboardAddSlot(){
        if(!DashboardEditing)return Rectangle.Empty;
        DashWidget slot;
        return DashTryPlace(DashboardBoard,DashKind.Fps,DashMode.Number,out slot)?DashboardWidgetBounds(slot.Grid):Rectangle.Empty;
    }
    void CancelDashboardDrag(){
        dashEmptyPressed=false;Cursor=Cursors.Default;
        if(dashDragIndex<0)return;
        dashDragIndex=-1;dashMoved=false;dashPlacement=null;dashCandidate=Rectangle.Empty;
        if(Capture)Capture=false;
        Invalidate(DashboardBody());
    }
    bool DashboardPointerDown(MouseEventArgs e){
        if(!DashboardEditing||!DashboardBody().Contains(e.Location))return false;
        downPoint=e.Location;
        int index=DashboardHit(e.Location);
        if(e.Button==MouseButtons.Right){if(index>=0)RunOrbitDialog(()=>DashboardWidgetDialog(index));return true;}
        if(e.Button!=MouseButtons.Left)return true;
        if(index<0){dashEmptyPressed=DashboardAddSlot().Contains(e.Location);return true;}
        var widget=DashboardBoard[index];var rect=DashboardWidgetBounds(widget.Grid);
        dashDragIndex=index;dashDragStart=e.Location;dashPointer=e.Location;dashResize=DashboardGrip(rect).Contains(e.Location);
        dashCandidate=widget.Grid;dashPlacement=DashboardBoard;dashMoved=false;
        Capture=true;return true;
    }
    bool DashboardPointerMove(MouseEventArgs e){
        if(!DashboardEditing)return false;
        if(dashDragIndex<0){
            int hover=DashboardHit(e.Location);
            Cursor=hover>=0?(DashboardGrip(DashboardWidgetBounds(DashboardBoard[hover].Grid)).Contains(e.Location)?Cursors.SizeNWSE:Cursors.SizeAll):
                DashboardAddSlot().Contains(e.Location)?Cursors.Hand:Cursors.Default;
            return false;
        }
        if(e.Button!=MouseButtons.Left){CancelDashboardDrag();return true;}
        var original=DashboardBoard[dashDragIndex].Grid;
        var rect=DashboardWidgetBounds(original);
        int dx=e.X-dashDragStart.X,dy=e.Y-dashDragStart.Y;
        if(!dashMoved&&Math.Abs(dx)<4&&Math.Abs(dy)<4)return true;
        dashMoved=true;dashPointer=e.Location;
        Rectangle candidate=original;
        if(dashResize){
            int right=NearestTrack(rect.Right+DashGap+dx,DashGridX,DashboardColumns);
            int bottom=NearestTrack(rect.Bottom+DashGap+dy,DashGridY,DashboardRows);
            candidate=DashSnapResize(DashboardBoard,dashDragIndex,new Size(Math.Max(1,right-original.X),Math.Max(1,bottom-original.Y)));
        }else{
            candidate.X=Math.Min(DashboardColumns-original.Width,NearestTrack(rect.Left+dx,DashGridX,DashboardColumns));
            candidate.Y=Math.Min(DashboardRows-original.Height,NearestTrack(rect.Top+dy,DashGridY,DashboardRows));
        }
        if(candidate!=dashCandidate){
            dashCandidate=candidate;dashPlacement=DashMove(DashboardBoard,dashDragIndex,candidate,dashResize);
        }
        // The lifted card follows the pointer, while the outlined target snaps to the grid.
        Invalidate(DashboardBody());
        return true;
    }
    bool DashboardPointerUp(MouseEventArgs e){
        if(dashDragIndex<0){
            bool add=dashEmptyPressed&&e.Button==MouseButtons.Left&&DashboardAddSlot().Contains(e.Location);
            dashEmptyPressed=false;
            if(add){RunOrbitDialog(()=>DashboardWidgetDialog(-1));return true;}
            return DashboardEditing&&DashboardBody().Contains(e.Location);
        }
        int index=dashDragIndex;bool moved=dashMoved;
        var placement=dashPlacement;
        CancelDashboardDrag();
        if(e.Button!=MouseButtons.Left)return true;
        if(moved){if(placement!=null)SetDashboardDraft(placement);else Notify("That space is occupied. Try another position.");}
        else if(index<DashboardBoard.Length&&DashboardHit(e.Location)==index)RunOrbitDialog(()=>DashboardWidgetDialog(index));
        return true;
    }
    static Reading DashReadings(DashKind kind){
        switch(kind){
            case DashKind.Cpu:return Reading.Cpu;
            case DashKind.Gpu:return Reading.Gpu|Reading.GpuDetails|Reading.Temperature;
            case DashKind.Memory:return Reading.Memory;
            case DashKind.Network:case DashKind.Download:case DashKind.Upload:case DashKind.RouterPing:return Reading.Network;
            case DashKind.Storage:return Drives|Reading.Health;
            case DashKind.Fps:return Reading.Fps;
            case DashKind.GpuTemperature:return Reading.Temperature;
            case DashKind.GpuPower:case DashKind.Vram:return Reading.GpuDetails;
            case DashKind.Drive1:return Reading.FirstDrive;
            case DashKind.Drive2:return Reading.SecondDrive;
            case DashKind.SystemInfo:return Reading.Gpu|Reading.Memory;
            default:return Reading.None;
        }
    }
    Reading DashboardNeededReadings(){
        Reading result=Reading.Fps; // Existing optional footer FPS remains available.
        foreach(var widget in DashboardBoard)
            result|=widget.Kind==DashKind.Gpu&&widget.Mode!=DashMode.Detailed?Reading.Gpu:DashReadings(widget.Kind);
        return result;
    }
    void InvalidateDashboardWidgets(Data previous,bool sampled,bool fpsChanged){
        if(DashboardStock){if(sampled)Invalidate(DashboardBody());return;}
        if(DashboardEditing&&dashMoved)return;
        foreach(var widget in DashboardBoard){
            bool liveClock=widget.Kind==DashKind.Clock||widget.Kind==DashKind.Uptime;
            bool dynamic=widget.Kind==DashKind.Fps?fpsChanged:sampled&&(
                widget.Mode==DashMode.Detailed||widget.Mode==DashMode.Graph||widget.Kind==DashKind.SystemInfo||
                DashValue(widget.Kind,previous)!=DashValue(widget.Kind,d)||DashPercent(widget.Kind,previous)!=DashPercent(widget.Kind,d));
            if(liveClock||dynamic)Invalidate(DashboardWidgetBounds(widget.Grid));
        }
    }
    [DllImport("kernel32.dll")]static extern ulong GetTickCount64();
    string DashValue(DashKind kind,Data data){
        switch(kind){
            case DashKind.Cpu:return N(data.cpu,"%");
            case DashKind.Gpu:return N(data.gpu,"%");
            case DashKind.Memory:return N(data.ram," GB",1);
            case DashKind.Fps:return fpsText;
            case DashKind.GpuTemperature:return N(data.heat," °C");
            case DashKind.GpuPower:return N(data.power," W");
            case DashKind.Vram:return N(data.vr," GB",1);
            case DashKind.Download:return N(data.down," Mbps",1);
            case DashKind.Upload:return N(data.up," Mbps",1);
            case DashKind.RouterPing:return routerPing?N(data.ping," ms"):"OFF";
            case DashKind.Drive1:return N(data.free[0]," GB",1);
            case DashKind.Drive2:return N(data.free[1]," GB",1);
            case DashKind.Clock:return DateTime.Now.ToString("HH:mm:ss");
            case DashKind.Uptime:var t=TimeSpan.FromMilliseconds(GetTickCount64());return t.Days>0?t.Days+"d "+t.Hours+"h":t.Hours+"h "+t.Minutes+"m";
            default:return "—";
        }
    }
    static double DashPercent(DashKind kind,Data data){
        switch(kind){
            case DashKind.Cpu:return data.cpu;
            case DashKind.Gpu:return data.gpu;
            case DashKind.Memory:return data.ram>=0&&data.total>0?100*data.ram/data.total:-1;
            case DashKind.Vram:return data.vr>=0&&data.vt>0?100*data.vr/data.vt:-1;
            case DashKind.GpuTemperature:return data.heat;
            case DashKind.Drive1:case DashKind.Drive2:int i=kind==DashKind.Drive1?0:1;return data.free[i]>=0&&data.size[i]>0?100*data.free[i]/data.size[i]:-1;
            default:return -1;
        }
    }
    string DashAside(DashKind kind){
        switch(kind){
            case DashKind.Memory:return N(d.total>0?d.total:-1," GB usable",1);
            case DashKind.Vram:return N(d.vt>0?d.vt:-1," GB total",1);
            case DashKind.Drive1:case DashKind.Drive2:int i=kind==DashKind.Drive1?0:1;return i<d.driveNames.Length?d.driveNames[i]+" free":"No drive selected";
            case DashKind.GpuTemperature:case DashKind.GpuPower:return d.heat<0&&d.power<0?"Supported GPU source required":"GPU sensor";
            case DashKind.Fps:return FpsCaption();
            case DashKind.Clock:return DateTime.Now.ToString("ddd MMM dd",CultureInfo.InvariantCulture).ToUpperInvariant();
            default:return "";
        }
    }
    void DrawDashboardWidget(DashWidget widget,Rectangle r){
        if(!paintClip.IntersectsWith(r))return;
        var state=g.Save();try{
            g.SetClip(r,CombineMode.Intersect);
            if(IsAdvancedWidget(widget.Kind)){DrawAdvancedWidget(widget,r);return;}
            if(widget.Kind==DashKind.Network){NetworkCard(r);return;}
            if(widget.Kind==DashKind.Storage){StorageCard(r);return;}
            if(widget.Mode==DashMode.Detailed&&r.Height>=160&&r.Width>=395){
                DrawDefaultMetric(widget.Kind,r);return;
            }
            PanelFrame(r);
            int p=Math.Max(5,Math.Min(W>=1440?18:12,r.Width/10)),top=Math.Min(25,r.Height/3);
            UiText(DashName(widget.Kind).ToUpperInvariant(),new Rectangle(r.X+p,r.Y+3,Math.Max(0,r.Width-2*p-(DashboardEditing?34:0)),top),Math.Min(15,Math.Max(10,r.Width/12)),gold,true);
            if(widget.Kind==DashKind.SystemInfo){
                var identity=hardwareIdentity;var cpu=identity==null?genericCpu:identity.Cpu;
                int h=Math.Max(10,(r.Height-top-7)/3);
                UiText(cpu.Model==""?"CPU · "+cpu.Topology():cpu.Model,new Rectangle(r.X+p,r.Y+top+5,r.Width-2*p,h),Math.Min(16,h-1),ink,true);
                UiText(GpuHeading(d),new Rectangle(r.X+p,r.Y+top+5+h,r.Width-2*p,h),Math.Min(15,h-1),dim);
                UiText(N(d.total>0?d.total:-1," GB memory",1),new Rectangle(r.X+p,r.Y+top+5+2*h,r.Width-2*p,h),Math.Min(15,h-1),dim);return;
            }
            string value=DashValue(widget.Kind,d),aside=DashAside(widget.Kind);
            bool graph=widget.Mode==DashMode.Graph||widget.Mode==DashMode.Detailed,bar=widget.Mode==DashMode.Bar;
            int bottom=r.Bottom-(aside.Length>0?20:5),available=Math.Max(10,bottom-r.Y-top-5);
            int valueHeight=graph?Math.Max(20,available*48/100):bar?Math.Max(20,available-15):available;
            int pixel=FitWidgetText(value,r.Width-2*p,valueHeight,54);
            UiText(value,new Rectangle(r.X+p,r.Y+top+4,r.Width-2*p,valueHeight),pixel,ink,true);
            if(bar){
                int y=bottom-10;Box(r.X+p,y,r.Width-2*p,6,line);
                double percent=DashPercent(widget.Kind,d);
                if(percent>=0)Box(r.X+p,y,(int)((r.Width-2*p)*Math.Max(0,Math.Min(1,percent/100))),6,gold);
            }else if(graph){
                int chartTop=r.Y+top+valueHeight+6,chartBottom=bottom-2;
                if(chartBottom>chartTop+6){
                    Box(r.X+p,chartBottom,r.Width-2*p,1,line);
                    using(var pen=new Pen(gold,2)){
                        PointF? last=null;
                        for(int i=0;i<history.Count;i++){
                            double v=DashPercent(widget.Kind,history[i]);if(v<0){last=null;continue;}
                            float x=r.X+p+(r.Width-2*p)*(59-history.Count+1+i)/59f,y=chartBottom-(float)((chartBottom-chartTop)*Math.Max(0,Math.Min(1,v/100)));
                            var pt=new PointF(x,y);if(last.HasValue)g.DrawLine(pen,last.Value,pt);last=pt;
                        }
                    }
                }
            }
            if(aside.Length>0)UiText(aside,new Rectangle(r.X+p,r.Bottom-22,r.Width-2*p,20),11,dim);
        }finally{g.Restore(state);}
    }
    void DrawCustomDashboard(){
        graphStrip=Rectangle.Empty;
        if(DashboardEditing){
            var body=DashboardBody();using(var gridPen=new Pen(Color.FromArgb(95,line))){
                gridPen.DashStyle=DashStyle.Dot;
                for(int x=0;x<=DashboardColumns;x++)g.DrawLine(gridPen,Math.Min(body.Right,DashGridX(x)),body.Top,Math.Min(body.Right,DashGridX(x)),body.Bottom);
                for(int y=0;y<=DashboardRows;y++)g.DrawLine(gridPen,body.Left,Math.Min(body.Bottom,DashGridY(y)),body.Right,Math.Min(body.Bottom,DashGridY(y)));
            }
        }
        var board=DashboardEditing&&dashMoved&&dashResize&&dashPlacement!=null?dashPlacement:DashboardBoard;
        bool lifted=DashboardEditing&&dashMoved&&!dashResize&&dashDragIndex>=0;
        for(int i=0;i<board.Length;i++){
            var r=DashboardWidgetBounds(board[i].Grid);DrawDashboardWidget(board[i],r);
            if(DashboardEditing&&paintClip.IntersectsWith(r)){
                using(var outline=new Pen(Color.FromArgb(160,gold),1))g.DrawRectangle(outline,Rectangle.Inflate(r,-1,-1));
                var option=DashboardOptions(r);Box(option.X,option.Y,option.Width,option.Height,BackColor);Center("•••",option,13,gold);
                if(lifted&&i==dashDragIndex){
                    using(var veil=new SolidBrush(Color.FromArgb(135,BackColor)))g.FillRectangle(veil,r);
                }
                var grip=DashboardGrip(r);
                using(var pen=new Pen(gold,1.8f)){
                    g.DrawLine(pen,grip.Right-4,grip.Top+5,grip.Left+5,grip.Bottom-4);
                    g.DrawLine(pen,grip.Right-4,grip.Top+12,grip.Left+12,grip.Bottom-4);
                }
            }
        }
        if(DashboardEditing&&dashMoved&&!dashCandidate.IsEmpty){
            var r=DashboardWidgetBounds(dashCandidate);
            var valid=dashPlacement!=null;Color signal=valid?gold:Color.Tomato;
            using(var fill=new SolidBrush(Color.FromArgb(valid?25:55,signal)))g.FillRectangle(fill,r);
            using(var pen=new Pen(signal,2))g.DrawRectangle(pen,Rectangle.Inflate(r,-1,-1));
        }
        if(lifted){
            var r=DashboardWidgetBounds(DashboardBoard[dashDragIndex].Grid);
            r.Offset(dashPointer.X-dashDragStart.X,dashPointer.Y-dashDragStart.Y);
            var state=g.Save();
            try{
                g.SetClip(DashboardBody(),CombineMode.Intersect);
                using(var shadow=new SolidBrush(Color.FromArgb(135,Color.Black)))g.FillRectangle(shadow,new Rectangle(r.X+5,r.Y+5,r.Width,r.Height));
                DrawDashboardWidget(DashboardBoard[dashDragIndex],r);
                using(var border=new Pen(gold,2))g.DrawRectangle(border,Rectangle.Inflate(r,-1,-1));
            }finally{g.Restore(state);}
        }else if(DashboardEditing&&!dashMoved){
            var slot=DashboardAddSlot();
            if(!slot.IsEmpty&&paintClip.IntersectsWith(slot)){
                using(var pen=new Pen(Color.FromArgb(140,gold),1)){pen.DashStyle=DashStyle.Dash;g.DrawRectangle(pen,Rectangle.Inflate(slot,-1,-1));}
                Center("+",new Rectangle(slot.X,slot.Y+3,slot.Width,Math.Max(20,slot.Height*2/3-3)),Math.Min(36,slot.Height/2),gold);
                Center("ADD WIDGET",new Rectangle(slot.X,slot.Y+slot.Height*2/3,slot.Width,Math.Max(16,slot.Height/3)),12,dim);
            }
        }
        if(board.Length==0&&!DashboardEditing)Center("Your Dashboard is empty. Choose Edit Dashboard.",DashboardBody(),18,dim);
    }

    Button[] dashToolbar;
    readonly string[] dashEditButtons={"ADD WIDGET","WIDGETS","LAYOUTS","CANCEL","DONE"};
    Rectangle DashToolbarBounds(int index,bool edit){
        var body=DashboardBody();int top=H-FooterHeight+(FooterHeight-34)/2;
        if(!edit)return new Rectangle(body.Left,top,Math.Min(168,body.Width/3),34);
        int gap=6,width=Math.Min(126,(body.Width-4*gap)/5);
        return new Rectangle(body.Left+index*(width+gap),top,width,34);
    }
    Font DashboardToolbarFont(){
        const string key="14_True";Font font;
        if(!fonts.TryGetValue(key,out font))fonts[key]=font=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
        return font;
    }
    void InitializeDashboardToolbar(){
        dashToolbar=new Button[6];
        for(int i=0;i<dashToolbar.Length;i++){
            int action=i;var b=new Button{Name="OrbitDashboardAction"+i,Text=i==0?"EDIT DASHBOARD":dashEditButtons[i-1],FlatStyle=FlatStyle.Flat,Font=DashboardToolbarFont(),
                UseVisualStyleBackColor=false,AccessibleRole=AccessibleRole.PushButton,TabStop=true};
            b.Click+=(s,e)=>DashboardToolbarAction(action);
            dashToolbar[i]=b;Controls.Add(b);
        }
        Resize+=(s,e)=>CancelDashboardDrag();
        Deactivate+=(s,e)=>CancelDashboardDrag();
        MouseCaptureChanged+=(s,e)=>{if(!Capture)CancelDashboardDrag();};
        RefreshDashboardToolbar();
    }
    void RefreshDashboardToolbar(){
        if(dashToolbar==null||IsDisposed)return;
        for(int i=0;i<dashToolbar.Length;i++){
            var button=dashToolbar[i];bool shown=!deck&&(DashboardEditing?i>0:i==0);
            button.Visible=shown;button.TabStop=shown;
            if(shown){
                button.Bounds=DashToolbarBounds(DashboardEditing?i-1:0,DashboardEditing);
                button.BackColor=i==5?gold:panel;button.ForeColor=i==5?AccentInk:ink;
                button.FlatAppearance.BorderColor=i==5?gold:line;
            }
        }
    }
    void DashboardToolbarAction(int action){
        if(deck)return;
        if(action==0){BeginDashboardEditing();return;}
        if(!DashboardEditing)return;
        switch(action){
            case 1:RunOrbitDialog(()=>DashboardWidgetDialog(-1));break;
            case 2:RunOrbitDialog(DashboardWidgetManager);break;
            case 3:RunOrbitDialog(DashboardLayoutManager);break;
            case 4:CancelDashboardEditing();break;
            case 5:SaveDashboardEditing();break;
        }
    }
    void DrawDashboardToolbar(){
        if(paintClip.Bottom<=H-FooterHeight)return;
        if(DashboardEditing){
            for(int i=0;i<dashEditButtons.Length;i++)DrawButton(DashToolbarBounds(i,true),dashEditButtons[i],i==4);
            var end=DashToolbarBounds(4,true).Right+12;
            if(W-end-UiMargin>=190)UiText(DateTime.Now<until&&note!=""?note:"Drag to move · corner to resize safely · click to edit",new Rectangle(end,H-FooterHeight,W-end-UiMargin,FooterHeight),13,dim);
        }else DrawButton(DashToolbarBounds(0,false),"EDIT DASHBOARD",false);
    }

    // Native, branded dialog also provides precise keyboard-accessible placement.
    Button DashDialogButton(string caption,int x,int y,int width,DialogResult result=DialogResult.None){
        var b=new Button{Text=caption,Left=x,Top=y,Width=width,Height=37,DialogResult=result,FlatStyle=FlatStyle.Flat,BackColor=panel,ForeColor=ink,UseVisualStyleBackColor=false};
        b.FlatAppearance.BorderColor=line;return b;
    }
    Form DashDialog(string title,Size size){
        return new Form{Text=title,StartPosition=FormStartPosition.CenterParent,ClientSize=size,BackColor=panel,ForeColor=ink,Font=new Font("Segoe UI",10),MinimizeBox=false,MaximizeBox=false,AutoScroll=true};
    }
    void DashLabel(Form dialog,string name,int x,int y,int width=120){dialog.Controls.Add(new Label{Text=name,Left=x,Top=y,Width=width,Height=24});}
    void DashboardWidgetDialog(int index){
        if(!DashboardEditing)return;
        bool add=index<0;
        if(!add&&index>=DashboardBoard.Length)return;
        var original=add?new DashWidget(DashKind.Fps,DashMode.Number,Rectangle.Empty):DashboardBoard[index];
        using(var dialog=DashDialog(add?"Dashboard · Add widget":"Dashboard · Edit widget",new Size(590,370))){
            var kind=new ComboBox{Name="DashboardWidgetKind",Left=20,Top=35,Width=550,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Widget"};
            var kinds=(DashKind[])Enum.GetValues(typeof(DashKind));kind.Items.AddRange(kinds.Select(DashName).Cast<object>().ToArray());kind.SelectedIndex=(int)original.Kind;
            DashLabel(dialog,"Widget",20,12);
            var description=new Label{Left=20,Top=68,Width=550,Height=32,ForeColor=dim};
            var chooseSensor=DashDialogButton("Choose sensor…",20,64,550);chooseSensor.Name="DashboardChooseSensor";chooseSensor.Height=32;
            LhmSensor chosenSensor=IsAdvancedWidget(original.Kind)?new LhmSensor(original.SensorId,original.SensorCaption,"",original.SensorType,null):null;
            var mode=new ComboBox{Name="DashboardWidgetMode",Left=20,Top=123,Width=550,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Display style"};
            DashLabel(dialog,"Display style",20,102);
            var coords=new NumericUpDown[4];
            string[] labels={"Column","Row","Width","Height"};
            for(int i=0;i<4;i++){
                int x=20+i*142;
                DashLabel(dialog,labels[i],x,170);
                coords[i]=new NumericUpDown{Name="DashboardWidget"+labels[i],Left=x,Top=194,Width=124,Minimum=1,Maximum=i%2==0?DashboardColumns:DashboardRows,AccessibleName=labels[i]};
                coords[i].Enabled=!add;dialog.Controls.Add(coords[i]);
            }
            var placement=new ComboBox{Name="DashboardWidgetPlacement",Left=20,Top=194,Width=550,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Placement"};
            if(add){
                foreach(var coord in coords)coord.Visible=false;
                foreach(var label in dialog.Controls.OfType<Label>().Where(l=>l.Top==170))label.Visible=false;
                DashLabel(dialog,"Placement",20,170);placement.Items.Add("First open space");
                placement.Items.AddRange(DashboardBoard.Select(w=>"Replace "+DashName(w.Kind)+"  ·  "+(w.Grid.X+1)+", "+(w.Grid.Y+1)).Cast<object>().ToArray());
                placement.SelectedIndex=0;dialog.Controls.Add(placement);
            }
            var status=new Label{Name="DashboardWidgetStatus",Left=20,Top=236,Width=550,Height=48,ForeColor=dim};
            var save=DashDialogButton(add?"Add widget":"Save widget",390,314,180,DialogResult.OK);save.Name="DashboardWidgetSave";save.BackColor=gold;save.ForeColor=AccentInk;
            var cancel=DashDialogButton("Cancel",207,314,170,DialogResult.Cancel);dialog.CancelButton=cancel;
            var remove=DashDialogButton("Remove widget",20,314,170);remove.Visible=!add;
            DashWidget[] proposed=null;bool updating=false;
            Action validate=()=>{
                if(updating||kind.SelectedIndex<0||mode.SelectedIndex<0)return;
                DashKind chosen=kinds[kind.SelectedIndex];DashMode style=DashModes(chosen)[mode.SelectedIndex];
                if(!add){
                    Size min=DashMinimum(chosen,style),max=DashMaximum(chosen,style);
                    updating=true;
                    try{
                        // Reset broader ranges before tightening, so a style change cannot
                        // produce a numeric control range exception.
                        coords[2].Minimum=1;coords[3].Minimum=1;
                        coords[2].Maximum=max.Width;coords[3].Maximum=max.Height;
                        coords[2].Minimum=min.Width;coords[3].Minimum=min.Height;
                    }finally{updating=false;}
                }
                bool advanced=IsAdvancedWidget(chosen);
                if(advanced&&(chosenSensor==null||!AdvancedId(chosenSensor.Id))){
                    proposed=null;save.Enabled=false;status.Text="Choose a local hardware sensor first.";return;
                }
                Func<DashWidget,DashWidget> attachSensor=w=>advanced?w.WithSensor(chosenSensor):w;
                DashWidget candidate;
                if(add){
                    int replace=placement.SelectedIndex-1;
                    if(replace>=0&&replace<DashboardBoard.Length){
                        var next=(DashWidget[])DashboardBoard.Clone();
                        next[replace]=attachSensor(new DashWidget(chosen,style,next[replace].Grid));
                        proposed=DashValidBoard(next)?next:null;
                    }else if(DashTryPlace(DashboardBoard,chosen,style,out candidate))
                        proposed=DashboardBoard.Concat(new[]{attachSensor(candidate)}).ToArray();
                    else proposed=null;
                }else if(!add){
                    candidate=attachSensor(new DashWidget(chosen,style,new Rectangle((int)coords[0].Value-1,(int)coords[1].Value-1,(int)coords[2].Value,(int)coords[3].Value)));
                    var next=(DashWidget[])DashboardBoard.Clone();next[index]=candidate;proposed=DashValidBoard(next)?next:null;
                }else proposed=null;
                save.Enabled=proposed!=null;
                status.Text=save.Enabled?(add?(placement.SelectedIndex>0?"This replaces the selected widget in your draft.":"ORBIT will place this widget in the first open space."):DashSizeGuide(chosen,style)):
                    (add?"Not enough usable space. Choose another placement or resize/remove a widget.":"That footprint is too narrow, tall, or overlaps another widget. "+DashSizeGuide(chosen,style));
            };
            Action changeKind=()=>{
                if(kind.SelectedIndex<0)return;updating=true;
                try{
                    DashKind chosen=kinds[kind.SelectedIndex];var available=DashModes(chosen);
                    description.Text=DashDescription(chosen);description.Visible=!IsAdvancedWidget(chosen);chooseSensor.Visible=IsAdvancedWidget(chosen);
                    if(chosen!=original.Kind)chosenSensor=null;
                    chooseSensor.Text=chosenSensor==null?"Choose sensor (LibreHardwareMonitor)…":chosenSensor.Caption;
                    mode.Items.Clear();mode.Items.AddRange(available.Select(m=>m.ToString()).Cast<object>().ToArray());
                    mode.SelectedIndex=Math.Max(0,Array.IndexOf(available,original.Mode));
                    if(!add){
                        coords[2].Minimum=1;coords[3].Minimum=1;coords[2].Maximum=DashboardColumns;coords[3].Maximum=DashboardRows;
                        coords[0].Value=original.Grid.X+1;coords[1].Value=original.Grid.Y+1;coords[2].Value=original.Grid.Width;coords[3].Value=original.Grid.Height;
                    }
                }finally{updating=false;}
                validate();
            };
            chooseSensor.Click+=(s,e)=>{
                var picked=PickAdvancedSensor(dialog,kinds[kind.SelectedIndex],chosenSensor==null?"":chosenSensor.Id);
                if(picked!=null){chosenSensor=picked;chooseSensor.Text=picked.Caption;validate();}
            };
            kind.SelectedIndexChanged+=(s,e)=>changeKind();mode.SelectedIndexChanged+=(s,e)=>validate();placement.SelectedIndexChanged+=(s,e)=>validate();
            foreach(var coord in coords)coord.ValueChanged+=(s,e)=>validate();
            remove.Click+=(s,e)=>{SetDashboardDraft(DashboardBoard.Where((w,i)=>i!=index).ToArray());dialog.DialogResult=DialogResult.Cancel;dialog.Close();};
            dialog.Controls.AddRange(new Control[]{kind,description,chooseSensor,mode,status,save,cancel,remove});
            StyleAppearanceDialog(dialog,save);changeKind();OrbitChrome.Apply(dialog,this,BackColor,ink,gold);
            if(dialog.ShowDialog(Form.ActiveForm??this)==DialogResult.OK&&proposed!=null)SetDashboardDraft(proposed);
        }
    }
    void DashboardWidgetManager(){
        using(var dialog=DashDialog("Dashboard · Widgets",new Size(550,310))){
            var list=new ListBox{Left=20,Top=20,Width=510,Height=228,AccessibleName="Dashboard widgets"};
            Action refresh=()=>{list.Items.Clear();list.Items.AddRange(DashboardBoard.Select(w=>(IsAdvancedWidget(w.Kind)?w.SensorCaption:DashName(w.Kind))+" · "+w.Grid.Width+" × "+w.Grid.Height).Cast<object>().ToArray());if(list.Items.Count>0)list.SelectedIndex=0;};
            var edit=DashDialogButton("Edit selected",20,260,160);var add=DashDialogButton("Add widget",194,260,160);
            var done=DashDialogButton("Done",368,260,162,DialogResult.Cancel);dialog.CancelButton=done;
            edit.Click+=(s,e)=>{if(list.SelectedIndex>=0){DashboardWidgetDialog(list.SelectedIndex);refresh();}};
            add.Click+=(s,e)=>{DashboardWidgetDialog(-1);refresh();};list.DoubleClick+=(s,e)=>edit.PerformClick();
            dialog.Controls.AddRange(new Control[]{list,edit,add,done});refresh();StyleAppearanceDialog(dialog,done);
            OrbitChrome.Apply(dialog,this,BackColor,ink,gold);dialog.ShowDialog(this);
        }
    }
    void DashboardLayoutManager(){
        using(var dialog=DashDialog("Dashboard · Saved layouts",new Size(550,355))){
            var list=new ListBox{Name="DashboardSavedLayouts",Left=20,Top=18,Width=510,Height=165,AccessibleName="Saved Dashboard layouts"};
            DashLabel(dialog,"Save current layout as",20,190,300);
            Action refresh=()=>{list.Items.Clear();list.Items.Add("Original ORBIT");list.Items.AddRange(DashboardPresets.Select(p=>p.Name).Cast<object>().ToArray());list.SelectedIndex=0;};
            var name=new TextBox{Name="DashboardLayoutName",Left=20,Top=215,Width=335,Height=28,MaxLength=32,AccessibleName="New layout name"};
            var save=DashDialogButton("Save layout",366,209,164);
            var load=DashDialogButton("Load selected",20,258,162);
            var remove=DashDialogButton("Remove preset",194,258,162);
            var done=DashDialogButton("Done",368,258,162,DialogResult.Cancel);dialog.CancelButton=done;
            var status=new Label{Left=20,Top=307,Width=510,Height=37,Text="Changes to layouts are saved when you choose Done on the Dashboard.",ForeColor=dim};
            Action selection=()=>{load.Enabled=list.SelectedIndex>=0;remove.Enabled=list.SelectedIndex>0;};list.SelectedIndexChanged+=(s,e)=>selection();
            save.Click+=(s,e)=>{
                string title=name.Text.Trim();
                if(title.Length==0||title.Any(char.IsControl)||title.Equals("Original ORBIT",StringComparison.OrdinalIgnoreCase)){status.Text="Enter a unique layout name.";return;}
                int i=Array.FindIndex(DashboardPresets,p=>p.Name.Equals(title,StringComparison.OrdinalIgnoreCase));
                if(i>=0){status.Text="That name already exists. Choose a different name.";return;}
                if(DashboardPresets.Length>=DashboardMaxPresets){status.Text="Saved layout limit reached.";return;}
                dashboardPresetDraft=DashboardPresets.Concat(new[]{new DashPreset(title,(DashWidget[])DashboardBoard.Clone())}).ToArray();refresh();list.SelectedIndex=list.Items.Count-1;name.Clear();status.Text="Layout staged. Use Dashboard Done to save.";
            };
            load.Click+=(s,e)=>{
                int i=list.SelectedIndex;if(i<0)return;
                SetDashboardDraft(i==0?DefaultDashboardWidgets():(DashWidget[])DashboardPresets[i-1].Widgets.Clone());status.Text="Layout previewed. Use Dashboard Done to save.";
            };
            remove.Click+=(s,e)=>{int i=list.SelectedIndex-1;if(i<0)return;dashboardPresetDraft=DashboardPresets.Where((p,j)=>j!=i).ToArray();refresh();status.Text="Preset removed from the draft.";};
            dialog.Controls.AddRange(new Control[]{list,name,save,load,remove,done,status});refresh();selection();StyleAppearanceDialog(dialog,done);
            OrbitChrome.Apply(dialog,this,BackColor,ink,gold);dialog.ShowDialog(this);
        }
    }
}
