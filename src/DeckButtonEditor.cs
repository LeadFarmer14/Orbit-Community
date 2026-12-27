using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

partial class Orbit {
    sealed class DeckButtonEditor : Form {
        readonly Orbit owner;
        readonly Func<Tile,string> commit;
        readonly Font regular,bold,heading;
        readonly float scale;
        readonly Dictionary<string,string> remembered=new Dictionary<string,string>();
        readonly Label current,detail,sourceLabel,setupHint,feedback,imageHint;
        readonly TextBox search,label,source,second;
        readonly ComboBox category,position,pageTarget;
        readonly ListBox list;
        readonly FlowLayoutPanel setup,looks;
        readonly Button browse,apps,detect,download,record,image,resetImage,chooseGlyph,color,resetColor,remove,cancel,save,importIcon;
        readonly Panel imageRow;
        readonly System.Windows.Forms.Timer importDeadline;
        CancellationTokenSource iconRequest;
        Action queuedIconAction;
        bool iconBusy,saveWhenImported,manualIcon,sourceInteraction;
        string generatedIcon="",lastImport="";
        readonly CheckBox animate,autoSize,showLabels;
        readonly NumericUpDown pixels;
        readonly Panel live,swatch;
        readonly int setupWidth,looksWidth;
        DeckChoice action;
        string icon,recordedShortcut="",builtInGlyph;
        int? tint;
        bool changing,autoLabel,recording,closed;

        // One worker and one letterboxed still thumbnail. Choosing a second file
        // invalidates the previous result; editing text never decodes again.
        readonly object previewGate=new object();
        DeckArt previewArt,pendingPreview;
        string wantedPreview="";
        bool previewReading,previewReady;
        int previewRevision;
        internal Tile Result {get;private set;}

        int S(int pixels){return Math.Max(1,(int)Math.Round(pixels*scale));}

        internal DeckButtonEditor(Orbit owner,Tile old,string page,int slot,Size working,float dpi,Func<Tile,string> commit=null){
            this.owner=owner;this.commit=commit;icon=old.icon;tint=old.textColor;builtInGlyph=old.builtInGlyph;
            // A second monitor or a hosted test screen can have less space
            // than the requested layout. Fit the actual owner screen first;
            // otherwise Windows can shrink the HWND after controls are placed.
            var monitor=Screen.FromControl(owner).WorkingArea.Size;
            working=new Size(Math.Min(working.Width,monitor.Width),Math.Min(working.Height,monitor.Height));
            scale=Math.Max(.9f,Math.Min(Math.Min(2,dpi/96f),Math.Max(.9f,(working.Height-58)/318f)));
            regular=new Font("Segoe UI",10);
            bold=new Font("Segoe UI",10,FontStyle.Bold);
            heading=new Font("Segoe UI",14,FontStyle.Bold);
            Font=regular;
            Text="ORBIT / Deck button";Name="DeckButtonEditor";Icon=owner.Icon;
            BackColor=owner.BackColor;ForeColor=owner.ink;
            StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;
            AutoScaleMode=AutoScaleMode.None;
            var chrome=new Size(0,OrbitChrome.TitleHeight(scale*96f));
            ClientSize=new Size(Math.Min(S(1110),Math.Max(280,working.Width-chrome.Width-24)),
                Math.Min(S(618),Math.Max(220,working.Height-chrome.Height-24)));
            int edge=S(13),gap=S(10),head=S(57),foot=S(56);
            int available=ClientSize.Width-2*edge;
            int body=Math.Max(S(60),ClientSize.Height-head-foot-gap);
            int catalog=Math.Min(S(302),Math.Max(S(110),available*28/100));
            int main=available-catalog-gap;
            bool stacked=main<S(405);
            int leftMain=stacked?main:main*55/100-gap/2;
            int rightMain=stacked?main:main-leftMain-gap;
            setupWidth=Math.Max(70,leftMain-S(29));looksWidth=Math.Max(70,rightMain-S(29));

            var title=TextLabel("Deck button",heading,owner.ink);
            title.SetBounds(edge,S(6),available,S(29));Controls.Add(title);
            var pageLabel=TextLabel(page+"  /  SLOT "+slot+"   •   Pick an action, then make it yours",regular,owner.dim);
            pageLabel.SetBounds(edge,S(34),available,S(20));Controls.Add(pageLabel);
            var picker=Block(edge,head,catalog,body);
            int leftPad=S(10),leftContent=catalog-2*leftPad;
            var find=TextLabel("1  CHOOSE AN ACTION",bold,owner.gold);
            find.SetBounds(leftPad,S(10),leftContent,S(22));picker.Controls.Add(find);
            search=Input("Search actions",84);
            search.SetBounds(leftPad,S(53),leftContent,S(30));picker.Controls.Add(search);
            var searchText=TextLabel("Search actions",regular,owner.dim);searchText.Name="DeckEditorSearchHint";
            searchText.SetBounds(leftPad,S(34),leftContent,S(19));picker.Controls.Add(searchText);
            category=Choice("Action category",editorGroups);
            category.SetBounds(leftPad,S(90),leftContent,S(30));picker.Controls.Add(category);
            list=new ListBox{BackColor=owner.BackColor,ForeColor=owner.ink,DrawMode=DrawMode.OwnerDrawFixed,
                ItemHeight=S(30),IntegralHeight=false,BorderStyle=BorderStyle.None,Name="DeckActionList",
                AccessibleName="Available actions"};
            list.SetBounds(leftPad,S(126),leftContent,Math.Max(S(30),body-S(136)));picker.Controls.Add(list);
            list.DrawItem+=DrawCatalogItem;

            int middleX=edge+catalog+gap,looksX=middleX+leftMain+gap;
            setup=Column(middleX,head,leftMain,body);
            looks=stacked?setup:Column(looksX,head,rightMain,body);

            Add(setup,TextLabel("2  SET IT UP",bold,owner.gold),setupWidth,S(24));
            current=Add(setup,TextLabel("",heading,owner.ink),setupWidth,S(54));
            detail=Add(setup,TextLabel("",regular,owner.dim),setupWidth,S(54));
            Add(setup,TextLabel("Button label",bold,owner.ink),setupWidth,S(22));
            label=Add(setup,Input("Button label",26),setupWidth,S(31));

            sourceLabel=Add(setup,TextLabel("",bold,owner.ink),setupWidth,S(25));
            source=Add(setup,Input("Source",1024),setupWidth,S(32));
            pageTarget=Add(setup,Choice("Destination Deck page",new string[0]),setupWidth,S(32));
            pageTarget.Name="DeckPageTarget";pageTarget.Visible=false;
            browse=Add(setup,Command("Browse…","DeckBrowse"),setupWidth,S(35));
            apps=Add(setup,Command("Find installed apps…","DeckFindApps"),setupWidth,S(35));
            detect=Add(setup,Command("Find Spooner Systems…","DeckFindSpooner"),setupWidth,S(35));
            download=Add(setup,Command("Official download…","DeckDownloadSpooner"),setupWidth,S(35));
            record=Add(setup,Command("Record shortcut…","DeckRecordShortcut"),setupWidth,S(35));
            setupHint=Add(setup,TextLabel("",regular,owner.dim),setupWidth,S(63));

            Add(looks,TextLabel("3  MAKE IT YOURS",bold,owner.gold),looksWidth,S(24));
            live=Add(looks,new Panel{BackColor=owner.BackColor,Name="DeckLivePreview",AccessibleName="Live Deck button preview"},
                looksWidth,S(127));
            live.Paint+=(s,e)=>PaintTile(e.Graphics,live.ClientRectangle);
            live.AllowDrop=true;
            showLabels=Add(looks,new CheckBox{Text="Show labels on tile",Checked=!old.hideLabels,Name="DeckShowLabels",
                AccessibleName="Show button labels on the tile"},looksWidth,S(30));
            Add(looks,TextLabel("Label placement",bold,owner.ink),looksWidth,S(21));
            position=Add(looks,Choice("Label placement",new[]{"Bottom","Top","Center over icon"}),looksWidth,S(30));
            Add(looks,TextLabel("Second label (optional)",bold,owner.ink),looksWidth,S(22));
            second=Add(looks,Input("Second label (optional)",26),looksWidth,S(30));
            autoSize=new CheckBox{Text="Auto size",Checked=old.fontSize==0,AccessibleName="Automatic text size"};
            pixels=new NumericUpDown{Minimum=9,Maximum=40,Value=old.fontSize==0?16:old.fontSize,
                Enabled=old.fontSize!=0,AccessibleName="Text size in pixels",Name="DeckFontSize",
                BackColor=owner.BackColor,ForeColor=owner.ink};
            Add(looks,Row(looksWidth,S(35),autoSize,pixels,false),looksWidth,S(35));
            swatch=new Panel{BackColor=tint.HasValue?Color.FromArgb(tint.Value):owner.ink,AccessibleName="Current text color"};
            color=Command("Text color…","DeckTextColor");
            resetColor=Command("Reset color","DeckResetColor");
            var colorRow=new Panel();
            int chip=S(18),colorWidth=(looksWidth-chip-S(10))/2;
            swatch.SetBounds(0,S(7),chip,chip);
            color.SetBounds(chip+S(4),0,colorWidth,S(34));
            resetColor.SetBounds(color.Right+S(5),0,Math.Max(1,looksWidth-color.Right-S(5)),S(34));
            colorRow.Controls.AddRange(new Control[]{swatch,color,resetColor});
            Add(looks,colorRow,looksWidth,S(34));
            image=Command("Choose image…","DeckChooseImage");
            resetImage=Command("Use default icon","DeckDefaultIcon");
            imageRow=Add(looks,Row(looksWidth,S(36),image,resetImage,true),looksWidth,S(36));
            importIcon=Add(looks,Command("Import app or site icon…","DeckImportIcon"),looksWidth,S(36));
            chooseGlyph=Add(looks,Command("Built-in ORBIT icons…","DeckBuiltInIcons"),looksWidth,S(34));
            imageHint=Add(looks,TextLabel("Drop an image on the preview. Images fit without cropping.",regular,owner.dim),looksWidth,S(56));
            animate=Add(looks,new CheckBox{Text="Animate GIF on Deck",Checked=old.animateGif,Name="DeckAnimateGif"},looksWidth,S(35));
            imageRow.Tag="media";

            var footer=Block(edge,head+body+gap,available,foot);
            int buttonWidth=Math.Min(S(144),Math.Max(S(79),available/6));
            remove=Command("Remove button…","DeckRemove");remove.Enabled=old.kind!="";
            remove.SetBounds(S(7),S(7),buttonWidth+S(13),S(38));footer.Controls.Add(remove);
            save=Command("Save button","DeckSave");save.BackColor=owner.gold;save.ForeColor=owner.AccentInk;
            cancel=Command("Cancel","DeckCancel");cancel.DialogResult=DialogResult.Cancel;
            save.SetBounds(available-buttonWidth-S(7),S(7),buttonWidth,S(38));
            cancel.SetBounds(save.Left-buttonWidth-S(8),S(7),buttonWidth,S(38));
            feedback=TextLabel("",bold,owner.gold);
            feedback.Name="DeckFeedback";feedback.AccessibleName="Button setup status";
            feedback.SetBounds(remove.Right+S(9),S(4),Math.Max(1,cancel.Left-remove.Right-S(18)),S(46));
            footer.Controls.AddRange(new Control[]{feedback,cancel,save});
            CancelButton=cancel;AcceptButton=save;

            action=EditorChoiceForTile(old);
            autoLabel=old.label==""||action!=null&&(old.label==action.Kind||old.label==action.Title);
            if(action!=null)remembered[action.Id]=old.target;
            changing=true;
            label.Text=old.label;second.Text=old.subtitle;position.SelectedIndex=(int)old.alignment;
            category.SelectedIndex=0;
            changing=false;
            RefreshCatalog();
            SyncFields(imageRow);
            search.TextChanged+=(s,e)=>RefreshCatalog();category.SelectedIndexChanged+=(s,e)=>RefreshCatalog();
            list.SelectedIndexChanged+=(s,e)=>{
                var choice=list.SelectedItem as DeckChoice;
                if(changing||choice==null||choice==action)return;
                if(action!=null)remembered[action.Id]=action.Input==DeckInput.Shortcut?recordedShortcut:source.Text;
                CancelIconRequest();lastImport="";sourceInteraction=false;if(generatedIcon!=""&&icon==generatedIcon){icon=generatedIcon="";}action=choice;recording=false;
                if(autoLabel)SetLabel(choice.Title);
                SyncFields(imageRow);
            };
            label.TextChanged+=(s,e)=>{if(!changing)autoLabel=false;live.Invalidate();};
            source.TextChanged+=(s,e)=>{if(!changing){sourceInteraction=true;CancelIconRequest();lastImport="";if(generatedIcon!=""&&icon==generatedIcon){icon=generatedIcon="";SyncImage(imageRow);}feedback.Text="";live.Invalidate();}};
            source.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter&&action!=null&&action.Input==DeckInput.Web){e.SuppressKeyPress=true;TryImportIcon(false);}};
            pageTarget.SelectedIndexChanged+=(s,e)=>{
                if(changing||action==null||action.Input!=DeckInput.Page)return;
                int index=pageTarget.SelectedIndex;
                source.Text=index>=0&&index<owner.pageIds.Length?owner.pageIds[index].ToString("N"):"";
                save.Enabled=index>=0;
                if(autoLabel&&index>=0)SetLabel("Go to "+owner.profiles[index]);
                live.Invalidate();
            };
            second.TextChanged+=(s,e)=>live.Invalidate();position.SelectedIndexChanged+=(s,e)=>live.Invalidate();
            autoSize.CheckedChanged+=(s,e)=>SyncLabelControls();
            showLabels.CheckedChanged+=(s,e)=>SyncLabelControls();
            SyncLabelControls();
            pixels.ValueChanged+=(s,e)=>live.Invalidate();
            color.Click+=(s,e)=>{
                using(var pickerColor=new ColorDialog{FullOpen=true,Color=swatch.BackColor})
                    if(pickerColor.ShowDialog(this)==DialogResult.OK){tint=pickerColor.Color.ToArgb();UpdateColor();}
            };
            resetColor.Click+=(s,e)=>{tint=null;UpdateColor();};
            image.Click+=(s,e)=>{
                using(var pickerImage=new OpenFileDialog{Title="Choose a Deck image",Filter="Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif",RestoreDirectory=true})
                    if(pickerImage.ShowDialog(this)==DialogResult.OK)SelectImage(pickerImage.FileName,imageRow);
            };
            resetImage.Click+=(s,e)=>{MarkManualIcon();icon="";builtInGlyph="";SyncImage(imageRow);};
            importIcon.Click+=(s,e)=>TryImportIcon(true);
            chooseGlyph.Click+=(s,e)=>{
                string choice=owner.PickDeckGlyph(this,builtInGlyph);
                if(choice!=null){MarkManualIcon();builtInGlyph=choice;icon="";SyncImage(imageRow);}
            };
            live.DragEnter+=(s,e)=>e.Effect=ImageAllowed()&&DroppedImage(e.Data)!=null?DragDropEffects.Copy:DragDropEffects.None;
            live.DragDrop+=(s,e)=>{
                string selected=DroppedImage(e.Data);
                if(ImageAllowed()&&selected!=null)SelectImage(selected,imageRow);
                else Report("Drop one local PNG, JPG, BMP or GIF image.");
            };
            browse.Click+=(s,e)=>BrowseSource();
            apps.Click+=(s,e)=>FindApp();
            detect.Click+=(s,e)=>FindSpoonerCopy();
            download.Click+=(s,e)=>{try{OpenSpoonerDownload();}catch{Report("Could not open the official download page.");}};
            record.Click+=(s,e)=>{recording=true;source.Focus();Report("Press the shortcut now. Esc stops recording.");};
            save.Click+=(s,e)=>SaveButton();
            remove.Click+=(s,e)=>{
                if(OrbitDialog.Show(this,"Remove this button from the Deck?","Remove Deck button",MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                Commit(new Tile());
            };
            importDeadline=new System.Windows.Forms.Timer{Interval=9000};
            importDeadline.Tick+=(s,e)=>FinishIconRequest(iconRequest,null);
            Shown+=(s,e)=>{
                SyncImage(imageRow);
                string issue=owner.DeckLinkStatus(old);
                if(!string.IsNullOrEmpty(issue)){setupHint.Text=issue+". Choose a replacement if needed.";setupHint.Visible=true;}
                if(action==null)search.Focus();else label.Focus();
            };
            OrbitChrome.Apply(this,owner,owner.BackColor,owner.ink,owner.gold,scale*96f);
        }

        Panel Block(int x,int y,int w,int h){
            var panel=new Panel{BackColor=owner.panel};
            panel.SetBounds(x,y,w,h);Controls.Add(panel);return panel;
        }
        FlowLayoutPanel Column(int x,int y,int w,int h){
            var column=new FlowLayoutPanel{BackColor=owner.panel,FlowDirection=FlowDirection.TopDown,WrapContents=false,
                AutoScroll=true,Padding=new Padding(S(10)),TabStop=false};
            column.SetBounds(x,y,w,h);Controls.Add(column);return column;
        }
        Label TextLabel(string text,Font font,Color colorValue){
            return new Label{Text=text,Font=font,ForeColor=colorValue,AutoSize=false,AutoEllipsis=true};
        }
        TextBox Input(string access,int limit){
            return new TextBox{AccessibleName=access,Name=access=="Source"?"DeckSource":access=="Button label"?"DeckLabel":
                access=="Search actions"?"DeckSearch":"DeckSecondLabel",MaxLength=limit,ForeColor=owner.ink,BackColor=owner.BackColor};
        }
        ComboBox Choice(string access,string[] choices){
            var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,BackColor=owner.BackColor,ForeColor=owner.ink,
                AccessibleName=access,Name=access=="Action category"?"DeckActionCategory":"DeckLabelPosition"};
            c.Items.AddRange(choices);return c;
        }
        Button Command(string text,string name){
            var b=new Button{Text=text,Name=name,FlatStyle=FlatStyle.Flat,BackColor=owner.line,ForeColor=owner.ink};
            b.FlatAppearance.BorderSize=0;return b;
        }
        T Add<T>(FlowLayoutPanel column,T control,int w,int h) where T:Control{
            control.Size=new Size(w,h);control.Margin=new Padding(0,0,0,S(4));column.Controls.Add(control);return control;
        }
        Panel Row(int w,int h,Control first,Control second,bool equal){
            int c=equal?w/2-S(3):w*64/100;
            var row=new Panel();
            first.SetBounds(0,0,c,h);second.SetBounds(c+S(6),0,Math.Max(1,w-c-S(6)),h);
            row.Controls.AddRange(new[]{first,second});return row;
        }
        void DrawCatalogItem(object sender,DrawItemEventArgs e){
            if(e.Index<0||e.Index>=list.Items.Count)return;
            bool selected=(e.State&DrawItemState.Selected)!=0;
            using(var fill=new SolidBrush(selected?owner.gold:owner.BackColor))e.Graphics.FillRectangle(fill,e.Bounds);
            var bounds=Rectangle.Inflate(e.Bounds,-S(7),0);
            TextRenderer.DrawText(e.Graphics,list.Items[e.Index].ToString(),selected?bold:regular,bounds,
                selected?owner.AccentInk:owner.ink,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|
                TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();
        }
        void RefreshCatalog(){
            bool was=changing;changing=true;
            list.BeginUpdate();
            try{
                list.Items.Clear();
                list.Items.AddRange(FilterDeckChoices(category.SelectedItem as string??editorGroups[0],search.Text));
                list.SelectedItem=action;
                list.AccessibleDescription=list.Items.Count==0?"No actions match. Change the search or category.":"Choose an action to see its setup.";
            }finally{list.EndUpdate();changing=was;}
            if(list.Items.Count==0&&action==null)Report("No actions match. Try a different search.");
            else if(feedback!=null&&feedback.Text.StartsWith("No actions match",StringComparison.Ordinal))feedback.Text="";
        }
        void SetLabel(string value){bool was=changing;changing=true;label.Text=value;changing=was;}
        void Report(string text){feedback.Text=text;}

        void SyncFields(Panel imageRow){
            // View scroll position should not strand the user at a previous action's fields.
            setup.AutoScrollPosition=Point.Empty;
            bool was=changing;changing=true;
            var input=action==null?DeckInput.None:action.Input;
            string saved="";
            if(action!=null)remembered.TryGetValue(action.Id,out saved);
            recordedShortcut=input==DeckInput.Shortcut?saved??"":"";
            source.Text=input==DeckInput.Shortcut?EditorShortcutDisplay(recordedShortcut):saved??"";
            if(input==DeckInput.Page){
                owner.EnsureDeckPageIds();pageTarget.Items.Clear();pageTarget.Items.AddRange(owner.profiles);
                pageTarget.SelectedIndex=owner.DeckNavigationTarget(source.Text);
            }
            changing=was;
            bool needsSource=input!=DeckInput.None&&input!=DeckInput.Preset;
            sourceLabel.Visible=needsSource;source.Visible=needsSource&&input!=DeckInput.Page;
            pageTarget.Visible=input==DeckInput.Page;pageTarget.TabStop=input==DeckInput.Page;
            source.ReadOnly=input==DeckInput.Shortcut;
            source.TabStop=needsSource&&input!=DeckInput.Page;
            browse.Visible=input==DeckInput.App||input==DeckInput.File||input==DeckInput.Folder||input==DeckInput.Script||input==DeckInput.Spooner;
            apps.Visible=input==DeckInput.App;
            detect.Visible=download.Visible=input==DeckInput.Spooner;
            record.Visible=input==DeckInput.Shortcut;
            string field="",help="",pickerText="Browse…";
            switch(input){
                case DeckInput.App: field="Application or shortcut";pickerText="Browse apps…";help="Pick a Start menu app or browse for an .exe or .lnk. Orbit finds its icon when available.";break;
                case DeckInput.File: field="File to open";pickerText="Choose file…";break;
                case DeckInput.Folder: field="Folder to open";pickerText="Choose folder…";break;
                case DeckInput.Web: field="Website address";help="Example: example.com. Orbit adds HTTPS. Enter or Save finds the site icon; local sites require Import website icon.";break;
                case DeckInput.Script: field="Trusted local script";pickerText="Choose script…";help="Choose an existing .ps1, .cmd, or .bat. It will not run from this editor.";break;
                case DeckInput.Shortcut: field="Keys to send";help="Select Record shortcut, then press your keys. Testing a shortcut is separate from recording it.";break;
                case DeckInput.Spooner: field="Spooner Systems app";pickerText="Browse for Spooner…";help="Select an existing SpoonerSystems.exe from the extracted official package.";break;
                case DeckInput.Page: field="Destination Deck page";help=pageTarget.SelectedIndex<0?"Choose a page to link to this button. Missing pages can be relinked here.":"The link follows this page when renamed or moved.";break;
                case DeckInput.Preset: help="Windows supplies this destination. Nothing to browse for.";break;
            }
            current.Text=action==null?"Choose an action":action.Title;
            detail.Text=action==null?"Search or browse the action list to get started.":action.Detail;
            sourceLabel.Text=field;source.AccessibleName=field;source.AccessibleDescription=help;browse.Text=pickerText;
            setupHint.Text=help;setupHint.Visible=help!="";
            save.Enabled=action!=null&&(input!=DeckInput.Page||pageTarget.SelectedIndex>=0);
            if(action==null)Report("Choose an action to start.");else Report("");
            SyncImage(imageRow);
        }
        bool ImageAllowed(){return action!=null&&action.Group!=WidgetsGroup;}
        void SyncImage(Panel imageRow){
            bool allow=ImageAllowed();
            imageRow.Visible=imageHint.Visible=chooseGlyph.Visible=allow;
            importIcon.Visible=allow&&ImportableIconAction();
            importIcon.Enabled=!iconBusy;
            importIcon.Text=action!=null&&action.Input==DeckInput.Web?"Import website icon…":"Import application icon…";
            resetImage.Enabled=icon!=""||builtInGlyph!="";
            image.Text=icon==""?"Choose image…":"Change image…";
            animate.Visible=allow&&EditorExtension(icon)==".gif";
            imageHint.Text=builtInGlyph!=""?"ORBIT icon: "+DeckGlyphName(builtInGlyph)+". Drop an image to replace it.":
                icon==""?(ImportableIconAction()?"An app/site icon is imported on selection when available. Your own image always wins.":"Orbit supplies an icon. Drop a local image on the preview to use your own."):
                    "Images fit without cropping. GIF previews show a still.";
            RequestPreview(allow?icon:"");
            live.Invalidate();
        }
        void SyncLabelControls(){
            bool show=showLabels.Checked;
            position.Enabled=second.Enabled=autoSize.Enabled=color.Enabled=resetColor.Enabled=show;
            pixels.Enabled=show&&!autoSize.Checked;
            label.AccessibleDescription=show?"Shown on the tile.":"Kept for accessibility and for when labels are shown again.";
            live.Invalidate();
        }
        static string DroppedImage(IDataObject data){
            try{
                if(data==null||!data.GetDataPresent(DataFormats.FileDrop,false))return null;
                var files=data.GetData(DataFormats.FileDrop,false) as string[];
                return files!=null&&files.Length==1&&BackupIconPath(files[0])?files[0]:null;
            }catch(System.Runtime.InteropServices.ExternalException){return null;}
        }
        bool SelectImage(string candidate,Panel imageRow){
            if(!ValidDeckEditorImage(candidate)){
                Report("Choose one accessible local PNG, JPG, BMP or GIF (8 MB or less).");
                return false;
            }
            MarkManualIcon();icon=candidate;builtInGlyph="";Report("");SyncImage(imageRow);return true;
        }

        void UpdateColor(){swatch.BackColor=tint.HasValue?Color.FromArgb(tint.Value):owner.ink;live.Invalidate();}

        Tile DraftTile(string target){
            return new Tile(action==null?"":action.Kind,label.Text.Trim()==""?(action==null?"":action.Title):label.Text.Trim(),target,icon){
                alignment=(TileAlignment)Math.Max(0,position.SelectedIndex),
                fontSize=autoSize.Checked?0:(int)pixels.Value,textColor=tint,subtitle=second.Text.Trim(),animateGif=animate.Checked,
                hideLabels=!showLabels.Checked,builtInGlyph=builtInGlyph};
        }
        void SaveButton(){
            recording=false;
            string target,error;
            if(action!=null&&action.Input==DeckInput.Page&&owner.DeckNavigationTarget(source.Text)<0){
                Report("Choose an existing Deck page.");pageTarget.Focus();return;
            }
            if(!ValidateEditorInput(action,action!=null&&action.Input==DeckInput.Shortcut?recordedShortcut:source.Text,out target,out error)){
                Report(error);
                if(source.Visible)source.Focus();
                return;
            }
            if(iconBusy){saveWhenImported=true;Report("Finding the icon… The button will save when finished.");return;}
            if(TryImportIcon(false)){saveWhenImported=true;Report("Finding the icon… The button will save when finished.");return;}
            Commit(DraftTile(target));
        }
        void Commit(Tile value){
            string error=commit==null?null:commit(value);
            if(error!=null){Report(error);return;}
            Result=value;DialogResult=DialogResult.OK;Close();
        }
        void SelectedPath(string path){
            sourceInteraction=true;lastImport="";source.Text=path;
            if(autoLabel&&action.Input!=DeckInput.Spooner){
                string preferred=Path.GetFileNameWithoutExtension(path);
                if(!string.IsNullOrWhiteSpace(preferred))SetLabel(preferred.Length>26?preferred.Substring(0,26):preferred);
            }
            if(action.Input==DeckInput.App)TryImportIcon(false);
        }
        void BrowseSource(){
            if(action==null)return;
            var input=action.Input;
            if(input==DeckInput.Folder){
                using(var folder=new FolderBrowserDialog{Description="Choose a folder this button will open",ShowNewFolderButton=false})
                    if(folder.ShowDialog(this)==DialogResult.OK)SelectedPath(folder.SelectedPath);
                return;
            }
            string filter=input==DeckInput.Spooner?"Spooner Systems|SpoonerSystems.exe":
                input==DeckInput.Script?"Scripts|*.ps1;*.cmd;*.bat":input==DeckInput.App?"Apps and shortcuts|*.exe;*.lnk":"All files|*.*";
            using(var file=new OpenFileDialog{Title=browse.Text.TrimEnd('…'),Filter=filter,DereferenceLinks=false,RestoreDirectory=true})
                if(file.ShowDialog(this)==DialogResult.OK)SelectedPath(file.FileName);
        }
        void FindApp(){
            var shortcuts=DiscoverDeckAppShortcuts();
            if(shortcuts.Count==0){Report("No Start menu apps found. Use Browse apps instead.");return;}
            using(var pick=new Form{Text="Choose an installed application",StartPosition=FormStartPosition.CenterParent,
                ClientSize=new Size(Math.Min(S(475),ClientSize.Width-12),Math.Min(S(365),ClientSize.Height-14)),
                Font=regular,BackColor=owner.panel,ForeColor=owner.ink,FormBorderStyle=FormBorderStyle.FixedDialog,
                MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false}){
                var searchApps=Input("Search installed apps",80);
                searchApps.SetBounds(S(9),S(9),pick.ClientSize.Width-2*S(9),S(30));
                var choices=new ListBox{AccessibleName="Start menu apps",BackColor=owner.BackColor,ForeColor=owner.ink,IntegralHeight=false};
                choices.SetBounds(S(9),S(46),searchApps.Width,pick.ClientSize.Height-S(96));
                var ok=Command("Choose app","DeckChooseApp");var stop=Command("Cancel","DeckCancelApp");
                ok.DialogResult=DialogResult.OK;stop.DialogResult=DialogResult.Cancel;
                ok.SetBounds(pick.ClientSize.Width-S(122),pick.ClientSize.Height-S(43),S(112),S(35));
                stop.SetBounds(ok.Left-S(108),ok.Top,S(100),ok.Height);
                string[] shown=new string[0];
                Action refresh=()=>{
                    shown=shortcuts.Where(path=>Path.GetFileNameWithoutExtension(path).IndexOf(searchApps.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0).ToArray();
                    choices.Items.Clear();choices.Items.AddRange(shown.Select(Path.GetFileNameWithoutExtension).ToArray());
                    ok.Enabled=shown.Length!=0;if(ok.Enabled)choices.SelectedIndex=0;
                };
                searchApps.TextChanged+=(s,e)=>refresh();refresh();
                choices.DoubleClick+=(s,e)=>{if(choices.SelectedIndex>=0)ok.PerformClick();};
                pick.Controls.AddRange(new Control[]{searchApps,choices,ok,stop});pick.AcceptButton=ok;pick.CancelButton=stop;
                OrbitChrome.Apply(pick,this,owner.BackColor,owner.ink,owner.gold,scale*96f);
                if(pick.ShowDialog(this)==DialogResult.OK&&choices.SelectedIndex>=0)SelectedPath(shown[choices.SelectedIndex]);
            }
        }
        void FindSpoonerCopy(){
            var copies=FindSpooner().ToArray();
            var best=PreferredSpoonerCopy(copies);
            if(best==null){Report(copies.Length==0?"Not found. Browse to your copy or use Official download.":
                "Multiple copies found. Browse to the one you want.");return;}
            source.Text=best;Report("Found a copy. Review it before saving.");
        }

        protected override bool ProcessCmdKey(ref Message message,Keys keyData){
            var key=keyData&Keys.KeyCode;
            if(recording){
                if(key==Keys.Escape){recording=false;Report("Recording canceled.");return true;}
                if(key==Keys.ControlKey||key==Keys.ShiftKey||key==Keys.Menu)return true;
                string keys=((keyData&Keys.Control)!=0?"ControlKey+":"")+((keyData&Keys.Alt)!=0?"Menu+":"")+
                    ((keyData&Keys.Shift)!=0?"ShiftKey+":"")+key;
                if(!ValidRecordedShortcut(keys)){Report("That key combination cannot be saved.");return true;}
                recordedShortcut=keys;source.Text=EditorShortcutDisplay(keys);
                recording=false;Report("Recorded. Select Save button to apply it.");return true;
            }
            if(keyData==Keys.Enter&&search.Focused&&list.Items.Count>0){
                list.SelectedIndex=0;list.Focus();return true;
            }
            return base.ProcessCmdKey(ref message,keyData);
        }

        bool ImportableIconAction(){return action!=null&&(action.Input==DeckInput.App||action.Input==DeckInput.Web);}
        void MarkManualIcon(){CancelIconRequest();manualIcon=true;generatedIcon="";}
        void CancelIconRequest(){
            var request=iconRequest;iconRequest=null;
            bool queued=queuedIconAction!=null;queuedIconAction=null;
            if(request!=null)try{request.Cancel();if(queued)request.Dispose();}catch(ObjectDisposedException){}
            iconBusy=false;saveWhenImported=false;
            if(importDeadline!=null)importDeadline.Stop();
            if(importIcon!=null)importIcon.Enabled=true;
        }
        // Exactly one extraction worker per editor. A new selection invalidates
        // the previous result, but never queues any per-keystroke network requests.
        int iconWorker;
        bool TryImportIcon(bool explicitly){
            if(closed||!IsHandleCreated||!ImportableIconAction()||iconBusy)return false;
            string target,error;
            if(!ValidateEditorInput(action,source.Text,out target,out error)){if(explicitly)Report(error);return false;}
            bool website=action.Input==DeckInput.Web;
            string key=(website?"web:":"app:")+target;
            if(!explicitly&&(!sourceInteraction||manualIcon||builtInGlyph!=""||icon!=""&&icon!=generatedIcon||key==lastImport))return false;
            if(explicitly&&(builtInGlyph!=""||icon!=""&&icon!=generatedIcon)&&
                OrbitDialog.Show(this,"Replace the current artwork with the detected icon?","Import icon",MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return false;
            // Existing website tiles are not fetched when merely opened. An
            // automatic attempt is triggered by selecting/confirming/saving a source.
            lastImport=key;
            if(website&&!explicitly){Uri url;if(Uri.TryCreate(target,UriKind.Absolute,out url)&&LocalIconOrigin(url))return false;}
            var request=new CancellationTokenSource();iconRequest=request;iconBusy=true;importIcon.Enabled=false;
            string configPath=owner.config;
            importDeadline.Start();Report(website?"Finding website icon…":"Finding application icon…");
            queuedIconAction=()=>{var worker=new Thread(()=>{
                string result=null;
                try{
                    using(var bitmap=website?ImportDeckWebsiteBitmap(target,explicitly,request.Token):ImportDeckApplicationBitmap(target,request.Token))
                        if(bitmap!=null&&!request.IsCancellationRequested)result=StoreImportedIcon(configPath,bitmap,request.Token);
                }catch{}
                finally{
                    Interlocked.Exchange(ref iconWorker,0);
                    try{BeginInvoke((Action)(()=>{FinishIconRequest(request,result);request.Dispose();StartQueuedIconWorker();}));}catch(InvalidOperationException){request.Dispose();}
                }
            });
            worker.IsBackground=true;worker.SetApartmentState(ApartmentState.STA);worker.Start();};
            StartQueuedIconWorker();return true;
        }
        void StartQueuedIconWorker(){
            if(queuedIconAction==null||closed||Interlocked.CompareExchange(ref iconWorker,1,0)!=0)return;
            var start=queuedIconAction;queuedIconAction=null;
            try{start();}catch{Interlocked.Exchange(ref iconWorker,0);FinishIconRequest(iconRequest,null);}
        }
        void FinishIconRequest(CancellationTokenSource request,string result){
            if(request==null||request!=iconRequest||closed)return;
            bool shouldSave=saveWhenImported;
            CancelIconRequest();
            if(!string.IsNullOrEmpty(result)){
                icon=result;generatedIcon=result;builtInGlyph="";manualIcon=false;
                SyncImage(imageRow);Report("Icon imported. You can still choose your own image.");
            }else Report("No icon found. The default or current image is unchanged.");
            if(shouldSave)SaveButton();
        }

        void RequestPreview(string path){
            if(!IsHandleCreated)return;
            lock(previewGate){
                if(closed||wantedPreview==path)return;
                wantedPreview=path;previewRevision++;
                if(previewArt!=null){previewArt.Dispose();previewArt=null;}
                if(pendingPreview!=null){pendingPreview.Dispose();pendingPreview=null;}
                previewReady=false;
                if(previewReading||path=="")return;
                previewReading=true;
            }
            ThreadPool.QueueUserWorkItem(_=>{
                for(;;){
                    int revision;string choice;
                    lock(previewGate){
                        if(closed){previewReading=false;return;}
                        revision=previewRevision;choice=wantedPreview;
                    }
                    DeckArt read=choice==""?null:ReadDeckArt(choice,320*320*4,false);
                    lock(previewGate){
                        if(closed||revision!=previewRevision){if(read!=null)read.Dispose();if(closed){previewReading=false;return;}continue;}
                        if(pendingPreview!=null)pendingPreview.Dispose();
                        pendingPreview=read;previewReady=true;previewReading=false;
                    }
                    try{BeginInvoke((Action)(()=>{
                        lock(previewGate){
                            if(closed||!previewReady)return;
                            if(previewRevision==revision){
                                if(previewArt!=null)previewArt.Dispose();
                                previewArt=pendingPreview;pendingPreview=null;previewReady=false;
                                if(choice!=""&&previewArt==null)imageHint.Text="Can't open this image. Choose another or use the default.";
                            }
                        }
                        live.Invalidate();
                    }));}catch(InvalidOperationException){}
                    return;
                }
            });
        }

        void PaintTile(Graphics graphics,Rectangle area){
            if(area.Width<30||area.Height<30)return;
            var preview=DraftTile(source.Text);
            int w=Math.Min(area.Width-S(14),(int)((area.Height-S(12))*1.75));
            int h=Math.Min(area.Height-S(12),(int)(w/1.75));
            if(w<=0||h<=0)return;
            var tile=new Rectangle(area.Left+(area.Width-w)/2,area.Top+(area.Height-h)/2,w,h);
            var oldGraphics=owner.g;
            owner.g=graphics;
            try{
                owner.Box(tile.X,tile.Y,tile.Width,tile.Height,owner.line);
                owner.Box(tile.X+1,tile.Y+1,tile.Width-2,tile.Height-2,owner.panel);
                int type=Array.IndexOf(owner.actions,preview.kind);
                if(type<0){owner.Center("Choose an action",tile,S(13),owner.dim);return;}
                string sample=preview.kind=="Live FPS"?"51 FPS":preview.kind=="Clock"?"12:45":
                    preview.kind=="GPU temperature"?"62 °C":preview.kind.EndsWith("speed",StringComparison.Ordinal)?"12 Mbps":
                    preview.kind.Contains("drive")?"184 GB":preview.kind=="Memory used"?"9.8 GB":"27%";
                owner.DrawDeckTileContent(preview,tile,type,previewArt==null?null:previewArt.Image,sample);
            }finally{owner.g=oldGraphics;}
        }

        protected override void Dispose(bool disposing){
            if(disposing){
                CancelIconRequest();if(importDeadline!=null)importDeadline.Dispose();
                lock(previewGate){
                    closed=true;
                    if(previewArt!=null){previewArt.Dispose();previewArt=null;}
                    if(pendingPreview!=null){pendingPreview.Dispose();pendingPreview=null;}
                }
                regular.Dispose();bold.Dispose();heading.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
