using System;
using System.Drawing;
using System.Windows.Forms;

partial class Orbit {
    void EditAppearance(IWin32Window parent,Tile tile){
        using(var font=new Font("Segoe UI",11))
        using(var dialog=new Form{Text="Button appearance",ClientSize=new Size(438,337),Font=font,
            BackColor=panel,ForeColor=ink,StartPosition=FormStartPosition.CenterParent,
            AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96),AutoScroll=true,
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false}){
            var position=new ComboBox{Left=183,Top=15,Width=236,DropDownStyle=ComboBoxStyle.DropDownList,
                AccessibleName="Label position"};
            position.Items.AddRange(new[]{"Bottom","Top","Center"});position.SelectedIndex=(int)tile.alignment;
            var second=new TextBox{Left=183,Top=55,Width=236,MaxLength=26,Text=tile.subtitle,
                AccessibleName="Optional second label"};
            var note=new Label{Left=183,Top=88,Width=236,Height=23,ForeColor=dim};
            Action describe=()=>note.Text=position.SelectedIndex==0?"Second label appears at the top.":"Second label appears at the bottom.";
            position.SelectedIndexChanged+=(s,e)=>describe();describe();
            var automatic=new CheckBox{Left=183,Top=122,Width=106,Height=27,Text="Auto",Checked=tile.fontSize==0,
                AccessibleName="Automatic font size"};
            var pixels=new NumericUpDown{Left=293,Top=120,Width=126,Minimum=9,Maximum=40,Value=tile.fontSize==0?16:tile.fontSize,
                Enabled=tile.fontSize!=0,AccessibleName="Font size in pixels"};
            automatic.CheckedChanged+=(s,e)=>pixels.Enabled=!automatic.Checked;
            var color=new Button{Left=183,Top=165,Width=116,Height=40,Text="Choose…",BackColor=line,AccessibleName="Choose text color"};
            var reset=new Button{Left=306,Top=165,Width=113,Height=40,Text="Default",BackColor=line};
            int? selected=tile.textColor;
            var swatch=new Panel{Left=143,Top=176,Width=22,Height=22,BorderStyle=BorderStyle.FixedSingle};
            Action show=()=>swatch.BackColor=selected.HasValue?Color.FromArgb(selected.Value):ink;
            color.Click+=(s,e)=>{
                using(var picker=new ColorDialog{FullOpen=true,Color=swatch.BackColor}){
                    if(picker.ShowDialog(dialog)==DialogResult.OK){selected=picker.Color.ToArgb();show();}
                }
            };
            reset.Click+=(s,e)=>{selected=null;show();};show();
            var animate=new CheckBox{Left=183,Top=212,Width=236,Height=26,Text="Animate GIF icon",Checked=tile.animateGif};
            var flex=new Label{Left=19,Top=245,Width=400,Height=27,ForeColor=dim,
                Text="Large labels scale down to fit smaller tiles."};
            var cancel=new Button{Left=172,Top=280,Width=120,Height=39,BackColor=line,Text="Cancel",DialogResult=DialogResult.Cancel};
            var ok=new Button{Left=299,Top=280,Width=120,Height=39,BackColor=gold,ForeColor=panel,Text="Apply",DialogResult=DialogResult.OK};
            dialog.Controls.AddRange(new Control[]{
                AppearanceLabel("Label position",19),position,AppearanceLabel("Second label",59),second,note,
                AppearanceLabel("Font size",125),automatic,pixels,AppearanceLabel("Text color",172),swatch,color,reset,animate,flex,cancel,ok});
            dialog.AcceptButton=ok;dialog.CancelButton=cancel;
            var working=Screen.FromHandle(parent.Handle).WorkingArea;
            dialog.MaximumSize=new Size(Math.Max(240,working.Width-24),Math.Max(180,working.Height-24));
            if(dialog.ShowDialog(parent)!=DialogResult.OK)return;
            tile.alignment=(TileAlignment)position.SelectedIndex;
            tile.fontSize=automatic.Checked?0:(int)pixels.Value;
            tile.textColor=selected;
            tile.subtitle=second.Text.Trim();
            tile.animateGif=animate.Checked;
        }
    }
    static Label AppearanceLabel(string value,int y){
        return new Label{Text=value,Left=19,Top=y,Width=122,Height=25};
    }
}
