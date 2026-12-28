using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Orbit {
    int UiMargin { get { return W>=1440?28:14; } }
    const int DeckBarGap=14;
    int BaseHeaderBottom { get { return deck?HeaderTop+HeaderHeight+DeckBarGap:(W>=1440?79:67); } }
    int HeaderBottom { get { return BaseHeaderBottom+(FestiveTheme?(W>=1440?29:25):0); } }
    int FooterHeight { get { return deck?BaseHeaderBottom:(W>=1440?61:51); } }

    // Measure the actual value in pixels rather than stretching a widget's content.
    // Cached fonts keep resize/refresh cheap and the displayed units stay intact.
    int FitWidgetText(string text,int width,int height,int maximum,bool bold=true){
        if(width<=0||height<=0)return 10;
        int low=10,high=Math.Max(10,Math.Min(64,Math.Min(maximum,height-2))),best=10;
        while(low<=high){
            int size=(low+high)/2;string key=size+"_"+bold;Font font;
            if(!fonts.TryGetValue(key,out font))fonts[key]=font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            var measured=TextRenderer.MeasureText(g,text,font,new Size(int.MaxValue,int.MaxValue),TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
            if(measured.Width<=width-2&&measured.Height<=height){best=size;low=size+1;}else high=size-1;
        }
        return best;
    }

    void UiText(string text,Rectangle rect,int pixels,Color color,bool bold=false,bool right=false){
        if(rect.Width<=0||rect.Height<=0)return;
        string key=pixels+"_"+bold;
        if(!fonts.ContainsKey(key))
            fonts[key]=new Font("Segoe UI",pixels,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        TextRenderer.DrawText(g,text,fonts[key],rect,color,TextFormatFlags.VerticalCenter|
            TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|
            (right?TextFormatFlags.Right:TextFormatFlags.Left));
    }

    void Center(string text,Rectangle area,int size,Color color){
        if(area.Width<=0||area.Height<=0)return;
        string key=size+"_True";
        if(!fonts.ContainsKey(key))fonts[key]=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel);
        TextRenderer.DrawText(g,text,fonts[key],area,color,alignment);
    }

    void DrawButton(Rectangle r,string caption,bool active){
        Box(r.X,r.Y,r.Width,r.Height,active?gold:panel);
        Center(caption,r,r.Width<101?12:15,active?AccentInk:dim);
    }

    int HeaderTop{get{return W>=1440?12:11;}}
    int HeaderHeight{get{return W>=1440?48:43;}}
    const int HeaderCount=4;
    int HeaderIconWidth{get{return W>=1440?48:44;}}
    const int HeaderGap=6;

    Rectangle HeaderSlot(int i){
        int left=UiMargin+BrandReserve;
        int right=HeaderClockBounds().Left-10;
        // Use the full Deck group to anchor the first two tabs in both views.
        int width=Math.Min(W>=1440?206:140,(right-left-HeaderIconWidth-HeaderGap*HeaderCount)/HeaderCount);
        int group=width*HeaderCount+HeaderGap*HeaderCount+HeaderIconWidth;
        int start=Math.Max(left,Math.Min((W-group)/2,right-group));
        return new Rectangle(start+i*(width+HeaderGap),HeaderTop,width,HeaderHeight);
    }

    Rectangle HeaderButton(int i){
        if(i==3)return deck?HeaderSlot(2):Rectangle.Empty; // Edit
        if(i==2)return HeaderSlot(deck?3:2); // Spooner
        return HeaderSlot(i);
    }

    Rectangle SettingsButton(){
        var slot=HeaderSlot(deck?4:3);
        return new Rectangle(slot.Left,slot.Top,HeaderIconWidth,slot.Height);
    }

    Rectangle FullControl(bool close){
        int width=W>=1440?42:36;
        return new Rectangle(W-UiMargin-(close?width:2*width+HeaderGap),
            HeaderTop,width,HeaderHeight);
    }

    Rectangle UpdateButton(){
        int right=full?FullControl(false).Left-HeaderGap:W-UiMargin;
        int width=W>=1920?256:W>=1440?135:108;
        return new Rectangle(right-width,HeaderTop,width,HeaderHeight);
    }

    Rectangle HeaderClockBounds(){
        int width=W>=1440?292:W>=1120?226:92;
        int right=UpdateButton().Left-11;
        return new Rectangle(right-width,HeaderTop,width,HeaderHeight);
    }

    void HeaderText(string value,Rectangle r,int size,Color color,bool bold,TextFormatFlags horizontal){
        string key=size+"_"+bold;
        Font font;
        if(!fonts.TryGetValue(key,out font)){
            font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            fonts.Add(key,font);
        }
        TextRenderer.DrawText(g,value,font,r,color,horizontal|TextFormatFlags.VerticalCenter|
            TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|
            TextFormatFlags.PreserveGraphicsClipping);
    }

    // Heritage: the original ORBIT planet and ring, restored as its own identity.
    // Coordinates mirror assets/orbit-icon.svg; the orbit cuts across the sphere.
    static readonly Color heritageGold=C("EAC14A");
    static readonly Color leagueTitleGold=Color.FromArgb(244,202,76);
    int BrandReserve{get{return W>=1440?485:W>=1000?321:114;}}

    void DrawOrbitMark(Rectangle bounds){
        var state=g.Save();
        try{
            float scale=bounds.Width/256f;
            g.TranslateTransform(bounds.Left,bounds.Top-42*scale);
            g.ScaleTransform(scale,scale);
            using(var planet=new Pen(BrandMarkColor,15))
            using(var gap=new Pen(BackColor,25))
            using(var ring=new Pen(BrandMarkColor,13))
            using(var orbit=new GraphicsPath()){
                gap.StartCap=gap.EndCap=ring.StartCap=ring.EndCap=LineCap.Round;
                orbit.AddBezier(29,126,5,165,88,180,171,148);
                orbit.AddBezier(171,148,237,123,249,103,221,95);
                g.DrawEllipse(planet,62,60,132,132);
                g.DrawPath(gap,orbit);
                g.DrawPath(ring,orbit);
            }
        }finally{g.Restore(state);}
    }

    Rectangle BrandMarkBounds(){
        int width=W>=1440?64:W>=1000?45:32;
        int height=(int)Math.Ceiling(width*174/256f);
        int x=UiMargin+(W>=1440?8:W>=1000?5:3);
        int y=HeaderTop+(HeaderHeight-height)/2;
        if(FestiveTheme)y+=3; // Make a little room for the hat without moving the wordmarks.
        return new Rectangle(x,Math.Max(10,y),width,height);
    }

    void DrawBrand(){
        int x=UiMargin;
        var bounds=new Rectangle(x,0,BrandReserve-7,HeaderBottom);
        if(!paintClip.IntersectsWith(bounds))return;
        DrawOrbitMark(BrandMarkBounds());
        if(W>=1440){
            HeaderText("THE LEAGUE",new Rectangle(x+79,13,222,49),
                35,BrandTitleColor,true,TextFormatFlags.Left);
            Box(x+304,17,1,40,Color.FromArgb(90,BrandTitleColor));
            HeaderText("O R B I T",new Rectangle(x+337,17,137,34),
                25,ink,true,TextFormatFlags.Left);
            HeaderText("PC COMMAND CENTER",new Rectangle(x+337,46,137,19),
                12,ink,true,TextFormatFlags.Left);
        }else if(W>=1000){
            HeaderText("THE LEAGUE",new Rectangle(x+57,13,144,37),
                23,BrandTitleColor,true,TextFormatFlags.Left);
            Box(x+204,16,1,32,Color.FromArgb(90,BrandTitleColor));
            HeaderText("O R B I T",new Rectangle(x+217,15,98,24),
                17,ink,true,TextFormatFlags.Left);
            HeaderText("PC COMMAND CENTER",new Rectangle(x+217,35,98,15),
                8,ink,true,TextFormatFlags.Left);
        }else{
            HeaderText("THE LEAGUE",new Rectangle(x+39,12,72,20),
                11,BrandTitleColor,true,TextFormatFlags.Left);
            HeaderText("O R B I T",new Rectangle(x+39,31,72,20),
                13,ink,true,TextFormatFlags.Left);
        }
    }

    void DrawHeaderTab(int i,string caption,bool active){
        var r=HeaderButton(i);
        if(!paintClip.IntersectsWith(r))return;
        Box(r.X,r.Y,r.Width,r.Height,active?gold:panel);
        HeaderText(caption,r,r.Width<88?11:r.Width<112?12:15,active?AccentInk:dim,
            true,TextFormatFlags.HorizontalCenter);
    }

    void DrawSettingsGear(){
        var r=SettingsButton();
        if(!paintClip.IntersectsWith(r))return;
        Box(r.X,r.Y,r.Width,r.Height,panel);
        int cx=r.X+r.Width/2,cy=r.Y+r.Height/2;
        using(var pen=new Pen(dim,1.7f)){
            var edge=new PointF[32];
            for(int i=0;i<edge.Length;i++){
                double a=(i-1.5)*Math.PI/16;
                float radius=i%4<2?10.2f:7.4f;
                edge[i]=new PointF(cx+radius*(float)Math.Cos(a),cy+radius*(float)Math.Sin(a));
            }
            pen.LineJoin=LineJoin.Round;
            g.DrawPolygon(pen,edge);
            g.DrawEllipse(pen,cx-3,cy-3,6,6);
        }
    }

    int HeaderDateSize {get{return W>=1440?23:W>=1120?18:12;}}
    int HeaderTimeSize {get{return W>=1440?23:18;}}
    Rectangle HeaderTimePart(){
        var r=HeaderClockBounds();
        if(W>=1120){
            int width=W>=1440?116:89;
            return new Rectangle(r.Right-width,r.Top,width,r.Height);
        }
        return new Rectangle(r.X,r.Top+18,r.Width,23);
    }
    Rectangle HeaderDatePart(){
        var r=HeaderClockBounds();
        if(W>=1120)return new Rectangle(r.Left,r.Top,HeaderTimePart().Left-r.Left-21,r.Height);
        return new Rectangle(r.X,r.Y+2,r.Width,16);
    }
    void DrawHeaderClock(){
        var r=HeaderClockBounds();
        if(!paintClip.IntersectsWith(r))return;
        var now=DateTime.Now;
        var culture=System.Globalization.CultureInfo.InvariantCulture;
        string date=now.ToString("ddd MMM dd",culture).ToUpperInvariant();
        string time=now.ToString("HH:mm:ss",culture);
        var timeRect=HeaderTimePart();
        HeaderText(date,HeaderDatePart(),HeaderDateSize,W>=1120?ink:dim,true,TextFormatFlags.Right);
        if(W>=1120)Box(timeRect.Left-11,r.Top+13,1,r.Height-26,line);
        HeaderText(time,timeRect,HeaderTimeSize,ink,true,TextFormatFlags.Right);
    }

    void DrawOrbitHeader(){
        DrawBrand();
        DrawHeaderTab(0,HeaderButton(0).Width<67?"STATS":"DASHBOARD",!deck);
        DrawHeaderTab(1,"DECK",deck);
        if(deck)DrawHeaderTab(3,editing?"DONE":"EDIT",editing);
        DrawHeaderTab(2,HeaderButton(2).Width>=112?"SPOONER SYSTEMS":"SPOONER",false);
        DrawSettingsGear();
        DrawHeaderClock();
        var status=UpdateButton();
        if(paintClip.IntersectsWith(status))DrawVersionBadge(g,status,false,false);
        if(full){
            var minimize=FullControl(false);var close=FullControl(true);
            if(paintClip.IntersectsWith(minimize))Center("−",minimize,18,dim);
            if(paintClip.IntersectsWith(close))Center("×",close,19,dim);
        }
    }

    void HandleHeaderClick(Point point){
        if(DashboardEditing&&!(full&&FullControl(false).Contains(point))){
            if(HeaderButton(0).Contains(point))return;
            Notify("Finish or cancel Dashboard editing first.");return;
        }
        if(UpdateButton().Contains(point)){InvokeVersionBadge(OfferOrbitUpdate);return;}
        if(full&&FullControl(true).Contains(point)){Close();return;}
        if(full&&FullControl(false).Contains(point)){WindowState=FormWindowState.Minimized;return;}
        if(HeaderButton(0).Contains(point)||HeaderButton(1).Contains(point)){
            deck=HeaderButton(1).Contains(point);editing=false;note="";
        }else if(HeaderButton(2).Contains(point)){
            // The running-companion path is navigation, not a modal dialog.
            // Do not stop/restart Deck touch/media or refresh before handoff.
            OpenSpoonerCompanion();return;
        }
        else if(deck&&HeaderButton(3).Contains(point)){editing=!editing;note="";}
        else if(SettingsButton().Contains(point))RunOrbitDialog(Settings);
        RefreshWork();
        Invalidate();
    }

    void PanelFrame(Rectangle r){
        if(r.Width<=0||r.Height<=0)return;
        using(var brush=new LinearGradientBrush(r,PanelStart,panel,LinearGradientMode.ForwardDiagonal))
            g.FillRectangle(brush,r);
        // One subtle rectangular border, with the same short gold bracket at
        // each corner. FillRectangles align to whole pixels at either scale.
        using(var edge=new SolidBrush(line)){
            g.FillRectangle(edge,r.Left,r.Top,r.Width,1);
            g.FillRectangle(edge,r.Left,r.Bottom-1,r.Width,1);
            g.FillRectangle(edge,r.Left,r.Top,1,r.Height);
            g.FillRectangle(edge,r.Right-1,r.Top,1,r.Height);
        }
        int arm=Math.Min(W>=1440?24:16,Math.Min(r.Width,r.Height)/4);
        if(arm<2)return;
        // The live charts repaint the center only; don't allocate or paint
        // accent brushes when those dirty rectangles miss all four corners.
        if(paintClip.Top>=r.Top+arm&&paintClip.Bottom<=r.Bottom-arm)return;
        int stroke=Math.Min(arm,W>=1440?2:1);
        var smooth=g.SmoothingMode;
        try{
            g.SmoothingMode=SmoothingMode.None;
            using(var accent=new SolidBrush(gold)){
                PanelCorner(accent,r.Left,r.Top,arm,stroke,false,false);
                PanelCorner(accent,r.Right,r.Top,arm,stroke,true,false);
                PanelCorner(accent,r.Left,r.Bottom,arm,stroke,false,true);
                PanelCorner(accent,r.Right,r.Bottom,arm,stroke,true,true);
            }
        }finally{g.SmoothingMode=smooth;}
    }

    void PanelCorner(Brush accent,int x,int y,int arm,int stroke,bool right,bool bottom){
        int left=right?x-arm:x,top=bottom?y-arm:y;
        if(!paintClip.IntersectsWith(new Rectangle(left,top,arm,arm)))return;
        g.FillRectangle(accent,left,bottom?y-stroke:y,arm,stroke);
        g.FillRectangle(accent,right?x-stroke:x,top,stroke,arm);
    }

    void DrawReading(Rectangle r,string title,string value,string aside,string footerLabel,string footerValue,Func<Data,double> read){
        if(!paintClip.IntersectsWith(r))return;
        PanelFrame(r);
        int p=W>=1440?22:13;
        int font=Math.Min(W>=1440?64:52,Math.Min(r.Width/5,r.Height/3));
        int asideWidth=r.Width>=395?r.Width/3:0;
        int compactAside=asideWidth==0&&aside.Length>0?r.Width*43/100:0;
        // Redrawing text into a bitmap on every animation frame is expensive.
        bool chartOnly=paintClip==graphStrip;
        if(!chartOnly){
            UiText(title,new Rectangle(r.X+p,r.Y+8,r.Width-2*p-compactAside,28),compactAside>0?13:15,gold,true);
            if(compactAside>0)UiText(aside,new Rectangle(r.Right-p-compactAside,r.Y+8,compactAside,28),11,dim,true,true);
            UiText(value,new Rectangle(r.X+p,r.Y+34,r.Width-2*p-asideWidth,font+8),font,ink,true);
            if(asideWidth>0)UiText(aside,new Rectangle(r.Right-p-asideWidth,r.Y+37,asideWidth,font+2),W>=1440?18:14,dim,true,true);
        }
        int chartTop=r.Y+font+43,chartBottom=r.Bottom-35;
        if(chartBottom>chartTop+6){
            for(int i=0;i<3;i++)Box(r.X+p,chartTop+i*(chartBottom-chartTop)/2,r.Width-2*p,1,line);

            using(var pen=new Pen(gold,2)){
                PointF? lastPoint=null;
                float step=(r.Width-2*p)/59f;
                for(int i=outgoing==null?0:-1;i<history.Count;i++){
                    double v=read(i<0?outgoing:history[i]);
                    if(v<0){lastPoint=null;continue;}
                    float x=r.Right-p-(history.Count-2-i+graphPhase)*step;
                    float y=chartBottom-(float)((chartBottom-chartTop)*Math.Min(1,v/100));
                    // Reveal the newest segment at the right edge while older samples scroll left.
                    if(i==history.Count-1&&lastPoint.HasValue){
                        x=r.Right-p;
                        y=lastPoint.Value.Y+(y-lastPoint.Value.Y)*graphPhase;
                    }
                    var pt=new PointF(x,y);
                    if(lastPoint.HasValue){
                        var start=lastPoint.Value;
                        if(start.X<r.X+p){
                            float blend=(r.X+p-start.X)/(pt.X-start.X);
                            start=new PointF(r.X+p,start.Y+(pt.Y-start.Y)*blend);
                        }
                        if(pt.X>start.X)g.DrawLine(pen,start,pt);
                    }
                    lastPoint=pt;
                }
            }
        }
        if(chartOnly)return;
        int half=(r.Width-2*p)/2;
        UiText(footerLabel,new Rectangle(r.X+p,r.Bottom-30,half,24),14,dim);
        UiText(footerValue,new Rectangle(r.X+p+half,r.Bottom-30,r.Width-2*p-half,24),14,ink,true,true);
    }

    void NetworkCard(Rectangle r){
        if(!paintClip.IntersectsWith(r))return;
        PanelFrame(r);
        int p=W>=1440?22:13,w=(r.Width-2*p)/3;
        UiText("NETWORK",new Rectangle(r.X+p,r.Y+7,r.Width/2,27),15,gold,true);
        UiText(d.net,new Rectangle(r.X+r.Width/2,r.Y+7,Math.Max(0,r.Width/2-p-(DashboardEditing?34:0)),27),14,dim,false,true);
        string[] labels={"DOWNLOAD","UPLOAD","ROUTER PING"};
        string[] values={N(d.down,"",1),N(d.up,"",1),routerPing?N(d.ping):"OFF"};
        string[] units={"Mbps","Mbps",routerPing?"ms":""};
        int valueSize=Math.Min(30,Math.Max(17,(r.Height-45)/2));
        for(int i=0;i<3;i++){
            int x=r.X+p+w*i;
            UiText(labels[i],new Rectangle(x,r.Y+38,w-4,21),12,dim,true);
            UiText(values[i],new Rectangle(x,r.Y+59,w-4,valueSize+4),FitWidgetText(values[i],w-4,valueSize+4,valueSize),ink,true);
            UiText(units[i],new Rectangle(x,r.Y+63+valueSize,w-4,20),13,dim);
        }
    }

    void StorageCard(Rectangle r){
        if(!paintClip.IntersectsWith(r))return;
        PanelFrame(r);
        int p=W>=1440?22:13;
        UiText("STORAGE",new Rectangle(r.X+p,r.Y+7,r.Width/2,27),15,gold,true);
        UiText(d.health,new Rectangle(r.X+r.Width/2,r.Y+7,Math.Max(0,r.Width/2-p-(DashboardEditing?34:0)),27),14,dim,false,true);
        if(d.driveNames.Length==0)UiText("No drive data",new Rectangle(r.X+p,r.Y+35,r.Width-2*p,27),14,dim);
        var hardware=hardwareIdentity;
        int width=r.Width-2*p,step=Math.Min(48,(r.Height-42)/2),labelWidth=width*2/3;
        for(int i=0;i<d.driveNames.Length;i++){
            int y=r.Y+36+i*step;
            string root=d.driveNames[i],model=hardware!=null&&ReferenceEquals(hardware.Selection,d.driveNames)?hardware.DriveModel(root):"";
            UiText(DriveCaption(root,model),new Rectangle(r.X+p,y,labelWidth-5,24),15,ink,true);
            string free=N(d.free[i]," GB free");
            UiText(free,new Rectangle(r.X+p+labelWidth,y,width-labelWidth,24),FitWidgetText(free,width-labelWidth,24,14,false),dim,false,true);
            Box(r.X+p,y+25,width,4,line);
            if(d.size[i]>0&&d.free[i]>=0)
                Box(r.X+p,y+25,(int)(width*Math.Max(0,Math.Min(1,1-d.free[i]/d.size[i]))),4,gold);
        }
    }

    Rectangle FpsFooterReadout(bool hasCaption){
        return new Rectangle(W/2-130,H-FooterHeight,260,FooterHeight-(hasCaption?17:0));
    }

    void DrawDefaultMetric(DashKind kind,Rectangle card){
        if(kind==DashKind.Cpu){
            var identity=hardwareIdentity;
            var processor=identity==null?genericCpu:identity.Cpu;
            DrawReading(card,processor.Model==""?"CPU":"CPU  /  "+processor.Model,N(d.cpu,"%"),processor.Topology(),
                "System load",W>=1080?history.Count+" samples":"",v=>v.cpu);
        }else if(kind==DashKind.Gpu){
            if(d.gpu>=0){
                bool sameDevice=d.gpuSource=="GPU • NVIDIA";
                DrawReading(card,GpuHeading(d),N(d.gpu,"%"),sameDevice&&(d.heat>=0||d.power>=0)?N(d.heat," °C")+"   "+N(d.power," W"):"",
                    "VRAM",sameDevice&&d.vt>0&&d.vr>=0?N(d.vr,"",1)+" / "+N(d.vt," GB",1):"—",v=>v.gpu);
            }else DrawReading(card,"GPU","—","","GPU activity","Unavailable",v=>v.gpu);
        }else if(kind==DashKind.Memory){
            DrawReading(card,"MEMORY",N(d.ram," GB",1),N(d.total>0?d.total:-1," GB usable",1),
                "Available",N(d.ram>=0&&d.total>0?d.total-d.ram:-1," GB",1),
                v=>v.total>0&&v.ram>=0?100*v.ram/v.total:-1);
        }
    }

    void DrawDashboard(){
        if(DashboardStock){
        int margin=UiMargin,gap=W>=1440?20:12;
        int avail=H-HeaderBottom-FooterHeight-gap, h=avail*59/100;
        int width=W-2*margin,card=(width-2*gap)/3;
        var cpu=new Rectangle(margin,HeaderBottom,card,h);
        var gpu=new Rectangle(cpu.Right+gap,HeaderBottom,card,h);
        var mem=new Rectangle(gpu.Right+gap,HeaderBottom,W-margin-gpu.Right-gap,h);
        int stripTop=cpu.Y+42+Math.Min(W>=1440?64:52,Math.Min(card/5,h/3));
        graphStrip=cpu.Bottom-33>stripTop?Rectangle.FromLTRB(cpu.Left,stripTop,mem.Right,cpu.Bottom-32):Rectangle.Empty;
        DrawDefaultMetric(DashKind.Cpu,cpu);DrawDefaultMetric(DashKind.Gpu,gpu);DrawDefaultMetric(DashKind.Memory,mem);
        int y=cpu.Bottom+gap,lower=avail-h,half=(width-gap)/2;
        var net=new Rectangle(margin,y,half,lower);
        NetworkCard(net);
        StorageCard(new Rectangle(net.Right+gap,y,width-half-gap,lower));
        }else DrawCustomDashboard();
        if(paintClip.Bottom<=H-FooterHeight)return;
        DrawDashboardToolbar();
        if(DashboardEditing)return;
        string fpsStatus=FpsCaption();
        Center(fpsText,FpsFooterReadout(fpsStatus.Length!=0),W>=1440?24:19,gold);
        if(fpsStatus.Length!=0)Center(fpsStatus,new Rectangle(W/2-130,H-23,260,19),11,dim);
        if(DateTime.Now<until&&note!="")
            UiText(note,new Rectangle(DashToolbarBounds(0,false).Right+8,H-FooterHeight,Math.Max(0,W/2-140-DashToolbarBounds(0,false).Right-8),FooterHeight),12,dim,true);
        UiText(full?"ESC  /  EXIT FULL SCREEN":"F11  /  FULL SCREEN",
            new Rectangle(W/2+135,H-FooterHeight,Math.Max(0,W/2-135-UiMargin),FooterHeight),13,dim,true,true);
    }
}
