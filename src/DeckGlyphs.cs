using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Orbit {
    const string MediaStopAction="Stop media";
    static byte DeckMediaVirtualKey(string kind){
        switch(kind){
            case "Play / pause":return 0xB3;
            case "Previous track":return 0xB1;
            case "Next track":return 0xB0;
            case "Mute":return 0xAD;
            case "Volume down":return 0xAE;
            case "Volume up":return 0xAF;
            case MediaStopAction:return 0xB2; // VK_MEDIA_STOP; the player decides support.
            default:return 0;
        }
    }
    static bool DeckIsWidget(string kind){
        switch(kind){
            case "CPU load":case "GPU load":case "GPU temperature":case "Memory used":case "Live FPS":
            case "Clock":case "First drive free":case "Second drive free":case "Download speed":case "Upload speed":
                return true;
            default:return false;
        }
    }

    // Original small geometric line drawings; no bundled third-party artwork.
    static readonly string[] deckGlyphIds={"orbit","play","pause","stop","audio","folder","link","monitor","clock","pulse","star","grid"};
    static readonly string[] deckGlyphNames={"Orbit","Play","Pause","Stop","Audio","Folder","Link","Monitor","Clock","Activity","Favorite","Grid"};
    static bool KnownDeckGlyph(string id){return Array.IndexOf(deckGlyphIds,id)>=0;}
    static string DeckGlyphName(string id){
        int index=Array.IndexOf(deckGlyphIds,id);return index<0?"Default":deckGlyphNames[index];
    }
    static void DrawDeckGlyph(Graphics graphics,Rectangle area,string id,Color color){
        if(area.Width<8||area.Height<8||!KnownDeckGlyph(id))return;
        var state=graphics.Save();
        try{
            graphics.SetClip(area,CombineMode.Intersect);
            float size=Math.Min(110,Math.Min(area.Width,area.Height)*.81f),scale=size/32f;
            graphics.TranslateTransform(area.Left+(area.Width-size)/2,area.Top+(area.Height-size)/2);
            graphics.ScaleTransform(scale,scale);
            graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var pen=new Pen(color,1.9f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
                switch(id){
                    case "orbit":
                        graphics.DrawEllipse(pen,7,7,18,18);graphics.DrawArc(pen,2,10,28,13,-37,289);
                        using(var mark=new SolidBrush(color))graphics.FillEllipse(mark,24,8,4,4);
                        break;
                    case "play":graphics.DrawPolygon(pen,new[]{new Point(10,6),new Point(10,26),new Point(25,16)});break;
                    case "pause":graphics.DrawRectangle(pen,8,7,5,18);graphics.DrawRectangle(pen,20,7,5,18);break;
                    case "stop":graphics.DrawRectangle(pen,8,8,16,16);break;
                    case "audio":
                        graphics.DrawPolygon(pen,new[]{new Point(5,12),new Point(11,12),new Point(17,7),new Point(17,25),new Point(11,20),new Point(5,20)});
                        graphics.DrawArc(pen,14,8,12,16,-65,130);graphics.DrawArc(pen,17,5,13,22,-64,128);break;
                    case "folder":
                        graphics.DrawPolygon(pen,new[]{new Point(4,9),new Point(13,9),new Point(16,12),new Point(28,12),new Point(28,25),new Point(4,25)});break;
                    case "link":
                        graphics.DrawArc(pen,5,13,15,12,61,278);graphics.DrawArc(pen,13,7,15,12,241,278);
                        graphics.DrawLine(pen,12,21,20,11);break;
                    case "monitor":
                        graphics.DrawRectangle(pen,4,7,24,15);graphics.DrawLine(pen,16,22,16,26);graphics.DrawLine(pen,10,26,22,26);break;
                    case "clock":
                        graphics.DrawEllipse(pen,5,5,22,22);graphics.DrawLines(pen,new[]{new Point(16,10),new Point(16,16),new Point(21,19)});break;
                    case "pulse":
                        graphics.DrawLines(pen,new[]{new Point(3,17),new Point(8,17),new Point(12,10),new Point(16,23),new Point(21,13),new Point(25,17),new Point(29,17)});break;
                    case "star":
                        graphics.DrawPolygon(pen,new[]{new Point(16,4),new Point(20,12),new Point(29,14),new Point(22,20),new Point(24,29),
                            new Point(16,24),new Point(8,29),new Point(10,20),new Point(3,14),new Point(12,12)});break;
                    case "grid":
                        for(int y=0;y<2;y++)for(int x=0;x<2;x++)graphics.DrawRectangle(pen,6+11*x,6+11*y,8,8);break;
                }
            }
        }finally{graphics.Restore(state);}
    }

    string PickDeckGlyph(IWin32Window parent,string current){
        var working=Screen.FromHandle(parent.Handle).WorkingArea;
        using(var font=new Font("Segoe UI",10))
        using(var dialog=new Form{Text="ORBIT / Built-in icons",StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
            ClientSize=new Size(Math.Min(560,working.Width-42),Math.Min(368,working.Height-56)),BackColor=panel,ForeColor=ink,Font=font}){
            var title=new Label{Left=13,Top=10,Width=dialog.ClientSize.Width-26,Height=26,Text="Choose an ORBIT icon",ForeColor=gold};
            var grid=new FlowLayoutPanel{Left=13,Top=42,Width=dialog.ClientSize.Width-26,Height=dialog.ClientSize.Height-101,AutoScroll=true};
            var cancel=new Button{Left=dialog.ClientSize.Width-119,Top=dialog.ClientSize.Height-49,Width=106,Height=36,
                Text="Cancel",DialogResult=DialogResult.Cancel,BackColor=line};
            string result=null;
            for(int i=0;i<deckGlyphIds.Length;i++){
                string id=deckGlyphIds[i],name=deckGlyphNames[i];
                var preview=new Bitmap(36,36);
                using(var graphics=Graphics.FromImage(preview))DrawDeckGlyph(graphics,new Rectangle(0,0,36,36),id,gold);
                var pick=new Button{Width=115,Height=70,Image=preview,ImageAlign=ContentAlignment.TopCenter,
                    TextAlign=ContentAlignment.BottomCenter,Text=name,AccessibleName=name+" icon",
                    BackColor=id==current?line:BackColor,ForeColor=ink,FlatStyle=FlatStyle.Flat};
                pick.FlatAppearance.BorderSize=0;
                pick.Disposed+=(s,e)=>preview.Dispose();
                pick.Click+=(s,e)=>{result=id;dialog.DialogResult=DialogResult.OK;};
                grid.Controls.Add(pick);
            }
            dialog.Controls.AddRange(new Control[]{title,grid,cancel});dialog.CancelButton=cancel;
            OrbitChrome.Apply(dialog,parent as Form??this,BackColor,ink,gold);
            return dialog.ShowDialog(parent)==DialogResult.OK?result:null;
        }
    }
}
