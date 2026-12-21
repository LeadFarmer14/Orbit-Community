using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Orbit {
    int UiMargin { get { return W>=1440?28:14; } }
    int HeaderBottom { get { return W>=1440?74:63; } }
    int FooterHeight { get { return W>=1440?61:51; } }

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
        Center(caption,r,r.Width<101?12:15,active?BackColor:dim);
    }

    Rectangle HeaderButton(int i){
        int left=W>=1440?380:W>=1000?192:121;
        int right=W-UiMargin-(W>=1240?278:full?104:36);
        int count=deck?5:4,gap=5;
        int width=Math.Min(W>=1440?208:136,(right-left-gap*(count-1))/count);
        int x=left+(right-left-width*count-gap*(count-1))/2;
        return new Rectangle(x+i*(width+gap),12,width,W>=1440?46:40);
    }

    Rectangle FullControl(bool close){
        return new Rectangle(W-UiMargin-(close?26:60),12,26,W>=1440?46:40);
    }

    Rectangle UpdateButton(){
        int right=full?FullControl(false).Left-8:W-UiMargin;
        return new Rectangle(right-32,12,32,W>=1440?46:40);
    }

    void DrawUpdateWrench(){
        if(orbitUpdate==null)return;
        var r=UpdateButton();
        Box(r.X,r.Y,r.Width,r.Height,panel);
        int x=r.X+7,y=r.Y+(r.Height-18)/2;
        using(var pen=new Pen(gold,2)){
            pen.StartCap=pen.EndCap=LineCap.Round;
            pen.LineJoin=LineJoin.Round;
            g.DrawLines(pen,new[]{
                new Point(x+1,y+15),new Point(x+8,y+8),new Point(x+8,y+4),
                new Point(x+11,y+1),new Point(x+15,y+1),new Point(x+12,y+4),
                new Point(x+14,y+6),new Point(x+17,y+3),new Point(x+17,y+7),
                new Point(x+14,y+10),new Point(x+10,y+10),new Point(x+3,y+17),new Point(x+1,y+15)
            });
        }
    }

    Rectangle HeaderClockBounds(){return new Rectangle(UpdateButton().Left-212,12,202,43);}

    void DrawOrbitHeader(){
        int margin=UiMargin;
        int brandWidth=W>=1440?330:W>=1000?175:100;
        Rectangle brand=new Rectangle(margin,8,brandWidth,32);
        UiText("O R B I T",brand,W>=1440?31:22,ink,true);
        UiText(W>=1000?"PC COMMAND CENTER":"COMMAND CENTER",new Rectangle(margin+1,36,brandWidth,18),11,dim,true);
        if(W>=1000)Box(margin+brandWidth,15,1,41,line);
        DrawButton(HeaderButton(0),"DASHBOARD",!deck);
        DrawButton(HeaderButton(1),"DECK",deck);
        DrawButton(HeaderButton(2),W>=900?"SPOONER SYSTEMS":"SPOONER",false);
        DrawButton(HeaderButton(3),"SETTINGS",false);
        if(deck)DrawButton(HeaderButton(4),editing?"DONE":"EDIT",editing);
        if(W>=1240){
            UiText(DateTime.Now.ToString("ddd MMM dd    HH:mm:ss").ToUpperInvariant(),
                HeaderClockBounds(),W>=1440?17:15,ink,true,true);
        }
        DrawUpdateWrench();
        if(full){Center("−",FullControl(false),18,dim);Center("×",FullControl(true),19,dim);}
    }

    void HandleHeaderClick(Point point){
        if(orbitUpdate!=null&&UpdateButton().Contains(point)){RunOrbitDialog(OfferOrbitUpdate);return;}
        if(full&&FullControl(true).Contains(point)){Close();return;}
        if(full&&FullControl(false).Contains(point)){WindowState=FormWindowState.Minimized;return;}
        if(HeaderButton(0).Contains(point)||HeaderButton(1).Contains(point)){
            deck=HeaderButton(1).Contains(point);editing=false;note="";
        }else if(HeaderButton(2).Contains(point))RunOrbitDialog(OpenSpoonerFromHeader);
        else if(HeaderButton(3).Contains(point))RunOrbitDialog(Settings);
        else if(deck&&HeaderButton(4).Contains(point))editing=!editing;
        RefreshWork();
        Invalidate();
    }

    void OpenSpoonerFromHeader(){
        try{
            var saved=tiles.Where(t=>t.kind==SpoonerAction&&ValidSpoonerPath(t.target)!=null)
                .GroupBy(t=>t.target,StringComparer.OrdinalIgnoreCase).Take(2).ToArray();
            if(saved.Length==1){LaunchSpooner(saved[0].First());return;}
            if(saved.Length>1){
                MessageBox.Show(this,"More than one Spooner Systems copy is configured. Tap the Deck button for the copy you want.",SpoonerAction);
                return;
            }
            var found=FindSpooner().Take(2).ToArray();
            if(found.Length==1){
                if(MessageBox.Show(this,"Launch this copy of Spooner Systems?\n\n"+found[0]+
                    "\n\nAdd a Spooner Systems Deck button to save your choice.",SpoonerAction,
                    MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)
                    LaunchSpooner(new Tile(SpoonerAction,SpoonerAction,found[0]));
            }else if(found.Length>1){
                MessageBox.Show(this,"More than one copy was found. Add a Spooner Systems Deck button and browse to the copy you want.",SpoonerAction);
            }else if(MessageBox.Show(this,"Spooner Systems was not found. Add a Spooner Systems Deck button to browse for a custom location.\n\nOpen CitizenSpooner's official download page?",
                SpoonerAction,MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)OpenSpoonerDownload();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"Spooner Systems unavailable");}
    }

    void PanelFrame(Rectangle r){
        using(var brush=new LinearGradientBrush(r,C("1A2231"),panel,LinearGradientMode.ForwardDiagonal))
            g.FillRectangle(brush,r);
        Box(r.X,r.Y,r.Width,1,line);
        Box(r.X,r.Y,Math.Min(80,r.Width/3),2,gold);
        Box(r.X,r.Y,2,Math.Min(23,r.Height),gold);
        Box(r.Right-20,r.Bottom-1,20,1,Color.FromArgb(130,gold));
    }

    void DrawReading(Rectangle r,string title,string value,string aside,string footerLabel,string footerValue,Func<Data,double> read){
        if(!paintClip.IntersectsWith(r))return;
        PanelFrame(r);
        int p=W>=1440?22:13;
        int font=Math.Min(W>=1440?64:52,Math.Min(r.Width/5,r.Height/3));
        int asideWidth=r.Width>=395?r.Width/3:0;
        int compactAside=asideWidth==0&&aside.Length>0?r.Width*43/100:0;
        UiText(title,new Rectangle(r.X+p,r.Y+8,r.Width-2*p-compactAside,28),compactAside>0?13:15,gold,true);
        if(compactAside>0)UiText(aside,new Rectangle(r.Right-p-compactAside,r.Y+8,compactAside,28),11,dim,true,true);
        UiText(value,new Rectangle(r.X+p,r.Y+34,r.Width-2*p-asideWidth,font+8),font,ink,true);
        if(asideWidth>0)UiText(aside,new Rectangle(r.Right-p-asideWidth,r.Y+37,asideWidth,font+2),W>=1440?18:14,dim,true,true);
        int chartTop=r.Y+font+43,chartBottom=r.Bottom-35;
        if(chartBottom>chartTop+6){
            for(int i=0;i<3;i++)Box(r.X+p,chartTop+i*(chartBottom-chartTop)/2,r.Width-2*p,1,line);
            using(var pen=new Pen(gold,2)){
                Point? lastPoint=null;
                for(int i=0;i<history.Count;i++){
                    double v=read(history[i]);
                    if(v<0){lastPoint=null;continue;}
                    var pt=new Point(r.Right-p-(history.Count-i-1)*(r.Width-2*p)/59,
                        chartBottom-(int)((chartBottom-chartTop)*Math.Min(1,v/100)));
                    if(lastPoint.HasValue)g.DrawLine(pen,lastPoint.Value,pt);
                    lastPoint=pt;
                }
            }
        }
        int half=(r.Width-2*p)/2;
        UiText(footerLabel,new Rectangle(r.X+p,r.Bottom-30,half,24),14,dim);
        UiText(footerValue,new Rectangle(r.X+p+half,r.Bottom-30,r.Width-2*p-half,24),14,ink,true,true);
    }

    void NetworkCard(Rectangle r){
        if(!paintClip.IntersectsWith(r))return;
        PanelFrame(r);
        int p=W>=1440?22:13,w=(r.Width-2*p)/3;
        UiText("NETWORK",new Rectangle(r.X+p,r.Y+7,r.Width/2,27),15,gold,true);
        UiText(d.net,new Rectangle(r.X+r.Width/2,r.Y+7,r.Width/2-p,27),14,dim,false,true);
        string[] labels={"DOWNLOAD","UPLOAD","ROUTER PING"};
        string[] values={N(d.down,"",1),N(d.up,"",1),routerPing?N(d.ping):"OFF"};
        string[] units={"Mbps","Mbps",routerPing?"ms":""};
        int valueSize=Math.Min(30,Math.Max(17,(r.Height-45)/2));
        for(int i=0;i<3;i++){
            int x=r.X+p+w*i;
            UiText(labels[i],new Rectangle(x,r.Y+38,w-4,21),12,dim,true);
            UiText(values[i],new Rectangle(x,r.Y+59,w-4,valueSize+4),valueSize,ink,true);
            UiText(units[i],new Rectangle(x,r.Y+63+valueSize,w-4,20),13,dim);
        }
    }

    void StorageCard(Rectangle r){
        if(!paintClip.IntersectsWith(r))return;
        PanelFrame(r);
        int p=W>=1440?22:13;
        UiText("STORAGE",new Rectangle(r.X+p,r.Y+7,r.Width/2,27),15,gold,true);
        UiText(d.health,new Rectangle(r.X+r.Width/2,r.Y+7,r.Width/2-p,27),14,dim,false,true);
        if(d.driveNames.Length==0)UiText("No drive data",new Rectangle(r.X+p,r.Y+35,r.Width-2*p,27),14,dim);
        int width=r.Width-2*p,step=Math.Min(48,(r.Height-42)/2);
        for(int i=0;i<d.driveNames.Length;i++){
            int y=r.Y+36+i*step;
            UiText(d.driveNames[i],new Rectangle(r.X+p,y,width/2,24),15,ink,true);
            UiText(N(d.free[i]," GB free"),new Rectangle(r.X+p+width/2,y,width-width/2,24),14,dim,false,true);
            Box(r.X+p,y+25,width,4,line);
            if(d.size[i]>0&&d.free[i]>=0)
                Box(r.X+p,y+25,(int)(width*Math.Max(0,Math.Min(1,1-d.free[i]/d.size[i]))),4,gold);
        }
    }

    void DrawDashboard(){
        int margin=UiMargin,gap=W>=1440?20:12;
        int avail=H-HeaderBottom-FooterHeight-gap, h=avail*59/100;
        int width=W-2*margin,card=(width-2*gap)/3;
        var cpu=new Rectangle(margin,HeaderBottom,card,h);
        var gpu=new Rectangle(cpu.Right+gap,HeaderBottom,card,h);
        var mem=new Rectangle(gpu.Right+gap,HeaderBottom,W-margin-gpu.Right-gap,h);
        DrawReading(cpu,"CPU",N(d.cpu,"%"),Environment.ProcessorCount+" logical processors",
            "System load",W>=1080?history.Count+" samples":"",v=>v.cpu);
        if(d.gpu>=0)
            DrawReading(gpu,d.gpuSource.Replace(" • ","  /  "),N(d.gpu,"%"),d.heat>=0||d.power>=0?N(d.heat," °C")+"   "+N(d.power," W"):"",
                "VRAM",d.vt>0&&d.vr>=0?N(d.vr,"",1)+" / "+N(d.vt," GB",1):"—",v=>v.gpu);
        else DrawReading(gpu,"GPU","—","","GPU activity","Unavailable",v=>v.gpu);
        DrawReading(mem,"MEMORY",N(d.ram," GB",1),N(d.total>0?d.total:-1," GB usable",1),
            "Available",N(d.ram>=0&&d.total>0?d.total-d.ram:-1," GB",1),
            v=>v.total>0&&v.ram>=0?100*v.ram/v.total:-1);
        int y=cpu.Bottom+gap,lower=avail-h,half=(width-gap)/2;
        var net=new Rectangle(margin,y,half,lower);
        NetworkCard(net);
        StorageCard(new Rectangle(net.Right+gap,y,width-half-gap,lower));
        if(paintClip.Bottom<=H-FooterHeight)return;
        Center(fpsText,new Rectangle(W/2-130,H-FooterHeight,260,FooterHeight),W>=1440?24:19,gold);
        UiText(full?"ESC  /  EXIT FULL SCREEN":"F11  /  FULL SCREEN",
            new Rectangle(W/2+135,H-FooterHeight,Math.Max(0,W/2-135-margin),FooterHeight),13,dim,true,true);
    }
}
