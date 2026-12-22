using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

// Value snapshots keep preview edits separate from saved preferences.
sealed class OrbitPalette {
    internal readonly Color Background,Surface,Accent,Text,Muted,Border;
    internal OrbitPalette(Color background,Color surface,Color accent,Color text,Color muted,Color border){
        Background=background;Surface=surface;Accent=accent;Text=text;Muted=muted;Border=border;
    }
    internal Color[] Colors(){return new[]{Background,Surface,Accent,Text,Muted,Border};}
    internal OrbitPalette Change(int index,Color value){
        var colors=Colors();colors[index]=Color.FromArgb(value.R,value.G,value.B);
        return new OrbitPalette(colors[0],colors[1],colors[2],colors[3],colors[4],colors[5]);
    }
    internal static Color Hex(string value){return ColorTranslator.FromHtml("#"+value);}
    internal static string HexText(Color color){return color.ToArgb().ToString("X8",CultureInfo.InvariantCulture).Substring(2);}
    internal static Color Blend(Color a,Color b,int percent){
        return Color.FromArgb((a.R*(100-percent)+b.R*percent)/100,(a.G*(100-percent)+b.G*percent)/100,(a.B*(100-percent)+b.B*percent)/100);
    }
    static double Linear(int channel){double v=channel/255.0;return v<=0.04045?v/12.92:Math.Pow((v+0.055)/1.055,2.4);}
    internal static double Luminance(Color color){return .2126*Linear(color.R)+.7152*Linear(color.G)+.0722*Linear(color.B);}
    internal static double Contrast(Color a,Color b){
        double x=Luminance(a),y=Luminance(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);
    }
    internal static Color OnColor(Color foreground,Color preferred){
        if(Contrast(foreground,preferred)>=4.5)return preferred;
        return Contrast(foreground,Color.White)>Contrast(foreground,Color.Black)?Color.White:Color.Black;
    }
    // Keep preview readable even for an unfinished custom color combination.
    internal static Color Readable(Color wanted,Color background,Color surface){
        if(Math.Min(Contrast(wanted,background),Contrast(wanted,surface))>=4.5)return wanted;
        return Math.Min(Contrast(Color.White,background),Contrast(Color.White,surface))>
            Math.Min(Contrast(Color.Black,background),Contrast(Color.Black,surface))?Color.White:Color.Black;
    }
    internal string Validation(){
        if(Contrast(Text,Background)<4.5||Contrast(Text,Surface)<4.5)return "Text needs more contrast with the background and panels.";
        if(Contrast(Muted,Background)<4.5||Contrast(Muted,Surface)<4.5)return "Secondary text needs more contrast with the background and panels.";
        if(Contrast(Accent,Background)<4.5||Contrast(Accent,Surface)<4.5)return "Accent needs more contrast with the background and panels.";
        return "";
    }
    internal string Encode(){return string.Join(",",Colors().Select(HexText));}
    internal static bool TryDecode(string raw,out OrbitPalette value){
        value=null;
        if(raw==null)return false;
        string[] parts=raw.Split(',');
        if(parts.Length!=6)return false;
        var colors=new Color[6];
        for(int i=0;i<parts.Length;i++){
            int rgb;
            if(parts[i].Length!=6||!int.TryParse(parts[i],NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out rgb))return false;
            colors[i]=Color.FromArgb((rgb>>16)&255,(rgb>>8)&255,rgb&255);
        }
        var parsed=new OrbitPalette(colors[0],colors[1],colors[2],colors[3],colors[4],colors[5]);
        if(parsed.Validation()!="")return false;
        value=parsed;return true;
    }
}

partial class Orbit {
    const int CustomAccent=6;
    OrbitPalette customPalette;
    static readonly string[] appearanceNames={"Mint","Sky","Amber","Lilac","Gold","FESTIVE","Custom","Graphite","Ocean","Crimson"};
    static readonly string[] paletteRoles={"Background","Panels and tiles","Accent","Primary text","Secondary text","Borders"};
    OrbitPalette PaletteFor(int choice){
        if(choice==CustomAccent&&customPalette!=null)return customPalette;
        if(choice==FestiveAccent)return new OrbitPalette(C("091C14"),C("103421"),accents[5],C("FFF9ED"),C("CEE9D5"),C("3D8656"));
        if(choice==7)return new OrbitPalette(C("121315"),C("222429"),C("D4DBE5"),C("F4F5F7"),C("BDC5D0"),C("414751"));
        if(choice==8)return new OrbitPalette(C("071B25"),C("102C3B"),C("6EE2F1"),C("F0FAFF"),C("B4D2E3"),C("345C6E"));
        if(choice==9)return new OrbitPalette(C("190F17"),C("2E1825"),C("FF95AA"),C("FFF2F6"),C("E0BBCB"),C("573448"));
        return new OrbitPalette(C("0C101C"),C("141827"),accents[choice>=0&&choice<accents.Length?choice:4],C("F2F6FF"),C("B8C5D6"),C("293346"));
    }
    OrbitPalette CurrentPalette(){return PaletteFor(theme);}
    Color AccentInk=C("0C101C"),PanelStart=C("1A2231"),PressedPanel=C("222839"),CurrentSignal=Color.FromArgb(137,214,169);
    void RefreshDerivedPalette(){
        AccentInk=OrbitPalette.OnColor(gold,BackColor);
        PanelStart=theme<=4?C("1A2231"):OrbitPalette.Blend(panel,ink,5);
        PressedPanel=theme<=4?C("222839"):OrbitPalette.Blend(panel,ink,10);
        CurrentSignal=OrbitPalette.Contrast(versionGreen,BackColor)>=4.5?versionGreen:OrbitPalette.OnColor(BackColor,Color.DarkGreen);
    }
    internal OrbitPalette DialogPalette {get{return new OrbitPalette(BackColor,panel,gold,ink,dim,line);}}
    Color BrandMarkColor {get{return theme==4?leagueLogoGold:FestiveTheme?C("93E7AA"):gold;}}
    Color BrandTitleColor {get{return theme==4?leagueTitleGold:gold;}}
    void LoadAppearance(string[] lines){
        if(lines.Length<10||!lines[9].StartsWith("appearance-v1|",StringComparison.Ordinal))return;
        string[] pieces=lines[9].Split('|');
        int selected;
        if(pieces.Length!=3||!int.TryParse(pieces[1],out selected)||selected<0||selected>=appearanceNames.Length)return;
        OrbitPalette parsed;
        if(pieces[2]!=""&&OrbitPalette.TryDecode(pieces[2],out parsed))customPalette=parsed;
        if(selected!=CustomAccent||customPalette!=null)theme=selected;
    }
    string AppearancePreference(){return "appearance-v1|"+theme+"|"+(customPalette==null?"":customPalette.Encode());}
    void PreviewAppearance(int choice,OrbitPalette custom){
        theme=choice;customPalette=custom;
        ApplyOrbitPalette();
        RefreshDashboardToolbar();
        if(versionBadge!=null)versionBadge.Invalidate();
        Invalidate(true);
        if(IsHandleCreated)Update();
    }
    // Recolor only app-owned controls; explicit custom Deck artwork/label colors stay intact.
    void StyleAppearanceDialog(Control root,Button primary,Control[] swatches=null){
        if(SystemInformation.HighContrast)return;
        foreach(Control control in root.Controls){
            if(swatches!=null&&swatches.Contains(control))continue;
            if(control.Name==OrbitChrome.HeaderName){
                OrbitChrome.RecolorHeader(control,BackColor,ink,gold);continue;
            }
            if(control is Button){
                var button=(Button)control;
                button.UseVisualStyleBackColor=false;button.FlatStyle=FlatStyle.Flat;
                button.FlatAppearance.BorderColor=line;
                button.BackColor=button==primary?gold:OrbitPalette.Blend(panel,ink,7);
                button.ForeColor=button==primary?AccentInk:ink;
            }else if(control is TextBox||control is ComboBox||control is ListBox){
                control.BackColor=BackColor;control.ForeColor=ink;
                var combo=control as ComboBox;
                if(combo!=null&&combo.DropDownStyle==ComboBoxStyle.DropDownList&&combo.DrawMode==DrawMode.Normal){
                    combo.FlatStyle=FlatStyle.Flat;combo.DrawMode=DrawMode.OwnerDrawFixed;combo.ItemHeight=Math.Max(19,combo.Font.Height+3);
                    combo.DrawItem+=(s,e)=>{
                        if(e.Index<0||e.Index>=combo.Items.Count)return;
                        bool selected=(e.State&DrawItemState.Selected)!=0&&(e.State&DrawItemState.ComboBoxEdit)==0;
                        Color bg=selected?gold:combo.BackColor,fg=selected?AccentInk:combo.ForeColor;
                        using(var brush=new SolidBrush(bg))e.Graphics.FillRectangle(brush,e.Bounds);
                        var rect=Rectangle.Inflate(e.Bounds,-4,0);
                        TextRenderer.DrawText(e.Graphics,combo.GetItemText(combo.Items[e.Index]),combo.Font,rect,fg,
                            TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
                        if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();
                    };
                }
            }
            else{control.BackColor=panel;control.ForeColor=ink;}
            if(control.HasChildren)StyleAppearanceDialog(control,primary,swatches);
        }
    }
    // Compact, actual theme colors and real UI primitives remain visible even when the settings dialog covers ORBIT.
    void DrawAppearancePreview(Graphics canvas,Rectangle box){
        if(box.Width<100||box.Height<60)return;
        using(var background=new SolidBrush(BackColor))canvas.FillRectangle(background,box);
        using(var edge=new Pen(line))canvas.DrawRectangle(edge,box.X,box.Y,box.Width-1,box.Height-1);
        var nav=new Rectangle(box.X+8,box.Y+7,105,22);
        using(var fill=new SolidBrush(gold))canvas.FillRectangle(fill,nav);
        TextRenderer.DrawText(canvas,"DASHBOARD",Font,nav,AccentInk,alignment);
        TextRenderer.DrawText(canvas,"DECK",Font,new Rectangle(nav.Right+5,nav.Top,62,nav.Height),ink,alignment);
        if(FestiveTheme&&box.Width>=300)
            DrawFestiveStripOn(canvas,new Rectangle(nav.Right+70,box.Y+3,box.Right-nav.Right-78,29),true);
        int width=(box.Width-24)/2,top=nav.Bottom+5,height=box.Bottom-top-7;
        var card=new Rectangle(box.X+8,top,width,height);
        var tile=new Rectangle(card.Right+8,top,width,height);
        using(var fill=new SolidBrush(panel)){canvas.FillRectangle(fill,card);canvas.FillRectangle(fill,tile);}
        using(var pen=new Pen(line)){canvas.DrawRectangle(pen,card);canvas.DrawRectangle(pen,tile);}
        TextRenderer.DrawText(canvas,"CPU   42%",Font,new Rectangle(card.X+8,card.Y+2,card.Width-16,23),ink,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
        using(var pen=new Pen(gold,2))canvas.DrawLines(pen,new[]{new Point(card.X+8,card.Bottom-8),new Point(card.X+card.Width/3,card.Bottom-16),new Point(card.X+card.Width*2/3,card.Bottom-10),new Point(card.Right-8,card.Bottom-23)});
        TextRenderer.DrawText(canvas,"MEDIA",Font,new Rectangle(tile.X+4,tile.Y+3,tile.Width-8,23),gold,alignment);
        TextRenderer.DrawText(canvas,"Volume down",Font,new Rectangle(tile.X+4,tile.Y+26,tile.Width-8,22),dim,alignment);
    }
    static bool IsHexColor(string value){
        if(string.IsNullOrEmpty(value))return false;
        if(value.StartsWith("#",StringComparison.Ordinal))value=value.Substring(1);
        int rgb;return value.Length==6&&int.TryParse(value,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out rgb);
    }
    bool CustomizeAppearance(Form settings){
        int initialTheme=theme;var initialCustom=customPalette;var working=CurrentPalette();
        bool accepted=false;
        using(var dialog=new Form{Text="ORBIT · Appearance",Name="OrbitAppearanceEditor",ClientSize=new Size(550,420),StartPosition=FormStartPosition.CenterParent,
            BackColor=panel,ForeColor=ink,Font=settings.Font,MaximizeBox=false,MinimizeBox=false,AutoScroll=true}){
            var swatches=new Button[6];var hexFields=new TextBox[6];bool syncing=false;
            var heading=new Label{Text="Customize your theme",Left=20,Top=13,Width=510,Height=28,Font=settings.Font};
            var hint=new Label{Text="Pick a swatch or enter a hex color. Changes preview live.",Left=20,Top=44,Width=510,Height=25};
            var sample=new Panel{Name="OrbitCustomPreview",Left=20,Top=72,Width=510,Height=104,AccessibleName="Live theme preview"};
            sample.Paint+=(s,e)=>DrawAppearancePreview(e.Graphics,sample.ClientRectangle);
            var warning=new Label{Name="OrbitColorValidation",Left=20,Top=320,Width=510,Height=42};
            var save=new Button{Name="OrbitUseColors",Text="Use colors",Left=367,Top=370,Width=163,Height=38,DialogResult=DialogResult.OK};
            var cancel=new Button{Text="Cancel",Left=191,Top=370,Width=163,Height=38,DialogResult=DialogResult.Cancel};
            var reset=new Button{Text="Reset colors",Left=20,Top=370,Width=160,Height=38};
            dialog.Controls.AddRange(new Control[]{heading,hint,sample,warning,save,cancel,reset});dialog.CancelButton=cancel;
            Action refresh=()=>{
                PreviewAppearance(CustomAccent,working);
                dialog.BackColor=panel;dialog.ForeColor=ink;
                StyleAppearanceDialog(dialog,save,swatches);
                var colors=working.Colors();
                syncing=true;
                try{
                    for(int i=0;i<swatches.Length;i++){
                        swatches[i].BackColor=colors[i];swatches[i].ForeColor=OrbitPalette.OnColor(colors[i],ink);
                        swatches[i].FlatAppearance.BorderColor=line;
                    }
                }finally{syncing=false;}
                bool validHex=hexFields.All(f=>IsHexColor(f.Text));
                warning.Text=validHex?working.Validation():"Enter a six-digit hex color (such as #EBC452).";
                save.Enabled=warning.Text.Length==0;
                if(save.Enabled)warning.Text="Use colors to keep this preview in Settings. Apply saves it.";
                sample.BackColor=BackColor;sample.Invalidate();
            };
            for(int i=0;i<swatches.Length;i++){
                int index=i,col=i%2,row=i/2,x=20+col*260,y=185+row*44;
                var label=new Label{Text=paletteRoles[i],Left=x,Top=y,Width=143,Height=36,TextAlign=ContentAlignment.MiddleLeft};
                var field=new TextBox{Name="OrbitColorHex"+i,Left=x+143,Top=y+5,Width=73,MaxLength=7,CharacterCasing=CharacterCasing.Upper,
                    Text="#"+OrbitPalette.HexText(working.Colors()[i]),AccessibleName=paletteRoles[i]+" hex color"};
                var button=new Button{Name="OrbitColor"+i,Left=x+220,Top=y+2,Width=29,Height=30,FlatStyle=FlatStyle.Flat,Text="…",
                    UseVisualStyleBackColor=false,AccessibleName="Choose "+paletteRoles[i]};
                swatches[i]=button;hexFields[i]=field;
                field.TextChanged+=(s,e)=>{
                    if(syncing)return;
                    if(IsHexColor(field.Text))working=working.Change(index,OrbitPalette.Hex(field.Text.TrimStart('#')));
                    refresh();
                };
                button.Click+=(s,e)=>{
                    using(var picker=new ColorDialog{FullOpen=true,Color=working.Colors()[index]})
                        if(picker.ShowDialog(dialog)==DialogResult.OK){
                            working=working.Change(index,picker.Color);
                            field.Text="#"+OrbitPalette.HexText(picker.Color);refresh();
                        }
                };
                dialog.Controls.AddRange(new Control[]{label,field,button});
            }
            reset.Click+=(s,e)=>{
                working=PaletteFor(4);syncing=true;
                try{for(int i=0;i<hexFields.Length;i++)hexFields[i].Text="#"+OrbitPalette.HexText(working.Colors()[i]);}
                finally{syncing=false;}
                refresh();
            };
            try{
                refresh();
                OrbitChrome.Apply(dialog,settings,BackColor,ink,gold);
                accepted=dialog.ShowDialog(settings)==DialogResult.OK&&working.Validation()==""&&hexFields.All(f=>IsHexColor(f.Text));
                return accepted;
            }finally{
                if(!accepted)PreviewAppearance(initialTheme,initialCustom);
            }
        }
    }
}
