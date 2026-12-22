using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Orbit {
    static void CheckBrandedDialogs(string output){
        using(var owner=new Form{Text="Synthetic ORBIT owner",StartPosition=FormStartPosition.CenterScreen,Size=new Size(760,480)}){
            owner.Show();
            try{
                foreach(var choice in new[]{MessageBoxButtons.YesNo,MessageBoxButtons.YesNoCancel,MessageBoxButtons.OKCancel,MessageBoxButtons.OK}){
                    DialogResult safe=choice==MessageBoxButtons.YesNo?DialogResult.No:choice==MessageBoxButtons.OK?DialogResult.OK:DialogResult.Cancel;
                    foreach(string input in new[]{"Enter","Escape","Click","Close","Branded close"}.Concat(choice==MessageBoxButtons.YesNoCancel?new[]{"No","Cancel"}:new string[0])){
                        DialogResult expected=input=="No"?DialogResult.No:input=="Cancel"?DialogResult.Cancel:
                            input=="Click"&&(choice==MessageBoxButtons.YesNo||choice==MessageBoxButtons.YesNoCancel)?DialogResult.Yes:
                            input=="Click"&&choice==MessageBoxButtons.OKCancel?DialogResult.OK:safe;
                        bool saw=false;Exception failure=null;
                        using(var timer=new System.Windows.Forms.Timer{Interval=40}){
                            timer.Tick+=(sender,args)=>{
                                var d=Application.OpenForms.OfType<OrbitDialog>().FirstOrDefault();
                                if(d==null)return;
                                timer.Stop();
                                try{
                                    saw=true;
                                    Require(d.Owner==owner&&d.AccessibleName=="Review the example"&&d.AccessibilityObject.Role==AccessibleRole.Dialog,
                                        "Branded dialog does not expose its actual owner/title/role.");
                                    var defaultButton=(Button)d.AcceptButton;
                                    Require(defaultButton.DialogResult==safe&&d.CancelButton==defaultButton&&defaultButton.Focused,
                                        "Branded dialog did not focus the safe default.");
                                    Require(d.MessageText.Contains("Example only")&&d.Controls.Find(OrbitDialog.BodyName,true).Length==1,
                                        "Branded dialog lost its original message.");
                                    Require(Screen.FromControl(owner).WorkingArea.Contains(d.Bounds),"Dialog is not contained on the owner's display.");
                                    if(choice==MessageBoxButtons.YesNoCancel){
                                        Require(new[]{DialogResult.Yes,DialogResult.No,DialogResult.Cancel}.All(r=>d.Controls.Find("OrbitDialog"+r,true).Length==1),
                                            "Three-choice prompt lost a distinct action.");
                                    }
                                    var b=(Button)d.Controls.Find("OrbitDialog"+expected,true).Single();
                                    Require(b.AccessibilityObject.Role==AccessibleRole.PushButton&&b.AccessibilityObject.Name==b.Text,
                                        "Branded action is not a real accessible button.");
                                    var close=(Button)d.Controls.Find(OrbitChrome.CloseName,true).Single();
                                    Require(d.FormBorderStyle==FormBorderStyle.None&&close.Text=="×"&&close.AccessibilityObject.Name=="Close dialog"&&close.AccessibilityObject.Role==AccessibleRole.PushButton,
                                        "Custom close did not expose a genuine accessible action.");
                                    if(input=="Branded close")close.PerformClick();
                                    else if(input=="Click"||input=="No"||input=="Cancel")b.PerformClick();
                                    else if(input=="Close")d.Close();
                                    else{
                                        var key=Message.Create(defaultButton.Handle,0x0100,new IntPtr((int)(input=="Enter"?Keys.Enter:Keys.Escape)),IntPtr.Zero);
                                        Require(defaultButton.PreProcessMessage(ref key),"Keyboard dialog action was not handled.");
                                    }
                                }catch(Exception ex){failure=ex;d.Close();}
                            };
                            timer.Start();
                            var result=OrbitDialog.Show(owner,"Example only. Your original layout stays unchanged unless you choose Yes.",
                                "Review the example",choice,MessageBoxIcon.Warning);
                            timer.Stop();
                            if(failure!=null)throw failure;
                            Require(saw&&result==expected,"Branded dialog "+choice+" / "+input+" returned "+result+" instead of "+expected);
                        }
                    }
                }
                // Synthetic compact working area with non-zero/negative display origins.
                foreach(float dpi in new[]{96f,144f})foreach(var compactChoice in new[]{MessageBoxButtons.OK,MessageBoxButtons.YesNoCancel})using(var d=new OrbitDialog(new string('A',90)+"\n\n"+String.Join("\n",Enumerable.Repeat("An example warning with a deliberately long explanation.",30)),
                    "Could not save Deck changes",compactChoice,MessageBoxIcon.Warning,Color.Goldenrod)){
                    var work=new Rectangle(-740,50,740,480);
                    d.FitDialog(work,work,dpi);
                    Require(work.Contains(d.Bounds),"Compact branded dialog extended past its display.");
                    var b=(Button)d.AcceptButton;
                    var allButtons=new[]{DialogResult.Yes,DialogResult.No,DialogResult.Cancel,DialogResult.OK}
                        .SelectMany(result=>d.Controls.Find("OrbitDialog"+result,true).OfType<Button>()).ToArray();
                    var actionBounds=allButtons.Select(button=>new Rectangle(button.Parent.Left+button.Left,button.Parent.Top+button.Top,button.Width,button.Height)).ToArray();
                    Require(actionBounds.All(r=>d.ClientRectangle.Contains(r))&&!actionBounds.SelectMany((r,i)=>actionBounds.Skip(i+1).Select(other=>r.IntersectsWith(other))).Any(x=>x),
                        "Compact branded dialog actions overlap or clip.");
                    var close=(Button)d.Controls.Find(OrbitChrome.CloseName,true).Single();
                    Require(d.ClientRectangle.Contains(new Rectangle(close.Parent.Left+close.Left,close.Parent.Top+close.Top,close.Width,close.Height)),
                        "Compact branded close clipped.");
                    Require(d.ClientRectangle.Contains(new Rectangle(b.Parent.Left+b.Left,b.Parent.Top+b.Top,b.Width,b.Height)),
                        "Compact branded dialog clipped its action.");
                }
                if(output!=null){
                    foreach(var warning in new[]{false,true}){
                        string caption=warning?"Could not save Deck changes":"Remove Deck button";
                        string message=warning?"Your original buttons are unchanged. Try freeing disk space or checking folder access, then try again.":
                            "Remove this button? You can undo the change during this session.";
                        using(var timer=new System.Windows.Forms.Timer{Interval=60}){
                            timer.Tick+=(sender,args)=>{
                                var d=Application.OpenForms.OfType<OrbitDialog>().FirstOrDefault();
                                if(d==null)return;
                                timer.Stop();
                                try{SyntheticUpdatePrompt.TryPreview(d.Handle,Path.Combine(output,warning?"branded-dialog-warning.png":"branded-dialog-confirmation.png"));}
                                finally{((Button)d.CancelButton).PerformClick();}
                            };
                            timer.Start();
                            OrbitDialog.Show(owner,message,caption,warning?MessageBoxButtons.OK:MessageBoxButtons.YesNo,
                                warning?MessageBoxIcon.Warning:MessageBoxIcon.Question);
                            timer.Stop();
                        }
                        string path=Path.Combine(output,warning?"branded-dialog-warning.png":"branded-dialog-confirmation.png");
                        Require(File.Exists(path),"Actual branded dialog preview was not captured.");
                        using(var image=Image.FromFile(path))Require(image.Width>200&&image.Height>100,"Branded dialog screenshot is unexpectedly small.");
                    }
                }
            }finally{owner.Close();}
        }
        Console.WriteLine("Branded dialog ownership, accessible controls, safe default, Yes/No/Cancel, Enter/Escape, close and compact layout checks passed.");
    }
}
