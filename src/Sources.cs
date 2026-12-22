using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Net.NetworkInformation;
using System.Management;
using System.Threading;
using System.Collections.Generic;

partial class Orbit {
    volatile string networkId="";
    volatile int gpuMode;
    string sourceFile { get { return Path.Combine(Path.GetDirectoryName(config),"sources.txt"); } }
    static string[] FixedDrives(){
        return DriveInfo.GetDrives().Where(x=>x.DriveType==DriveType.Fixed && x.IsReady)
            .Select(x=>x.Name).ToArray();
    }
    void LoadSources(){
        try{
            if(!File.Exists(sourceFile))return;
            var saved=File.ReadAllLines(sourceFile);
            if(saved.Length<2)return;
            int mode;
            if(int.TryParse(saved[0],out mode)&&mode>=0&&mode<=3)gpuMode=mode;
            networkId=saved[1];
            var choices=saved.Skip(2).Where(x=>FixedDrives().Contains(x)).Distinct().Take(2).ToArray();
            drives=choices;
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }

    // The busiest individual 3D engine, summed across processes. Never add adapters together.
    static int ReadEngine(){
        try{
            var totals=new Dictionary<string,int>();
            using(var q=new ManagementObjectSearcher("SELECT Name, UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine WHERE Name LIKE '%engtype_3D'"))
            using(var rows=q.Get()){
                foreach(ManagementObject row in rows)using(row){
                    string name=Convert.ToString(row["Name"]);
                    int pos=name.IndexOf("luid_",StringComparison.Ordinal);
                    if(pos<0)continue;
                    string key=name.Substring(pos);
                    int value;
                    totals.TryGetValue(key,out value);
                    totals[key]=value+Convert.ToInt32(row["UtilizationPercentage"]);
                }
            }
            return totals.Count==0?-1:Math.Min(100,totals.Values.Max());
        }catch{return -1;}
    }

    void Sources(IWin32Window parent){
        using(var f=new Form{Text="Data sources",ClientSize=new Size(574,428),BackColor=panel,ForeColor=ink,
            Font=new Font("Segoe UI",11),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false}){
            Func<string,int,string[],int,ComboBox> choice=(title,y,list,index)=>{
                f.Controls.Add(new Label{Left=20,Top=y+3,Text=title,Width=135});
                var box=new ComboBox{Left=163,Top=y,Width=390,DropDownStyle=ComboBoxStyle.DropDownList};
                box.Items.AddRange(list);box.SelectedIndex=Math.Max(0,index);f.Controls.Add(box);return box;
            };
            var gpu=choice("Graphics",20,new[]{"Auto • NVIDIA or Windows 3D","Windows • busiest 3D engine","NVIDIA • first device","Off"},gpuMode);
            var all=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.NetworkInterfaceType!=NetworkInterfaceType.Loopback).ToArray();
            var net=choice("Network",70,new[]{"Auto • active IPv4 gateway"}.Concat(all.Select(n=>n.Name)).ToArray(),Array.FindIndex(all,n=>n.Id==networkId)+1);
            var disks=new[]{"None"}.Concat(FixedDrives()).ToArray();
            var one=choice("First drive",120,disks,Array.IndexOf(disks,drives.ElementAtOrDefault(0)));
            var two=choice("Second drive",170,disks,Array.IndexOf(disks,drives.ElementAtOrDefault(1)));
            f.Controls.Add(new Label{Left=20,Top=226,Width=534,Height=115,ForeColor=dim,Text="CPU and memory come directly from Windows. Temperature, power and video memory require a compatible NVIDIA driver. Windows 3D measures engine activity across all graphics adapters. Missing readings appear as a dash."});
            var ok=new Button{Text="Save sources",Left=364,Top=360,Width=188,Height=44,BackColor=gold,ForeColor=AccentInk,DialogResult=DialogResult.OK};
            var advanced=new Button{Name="OrbitAdvancedSensors",Text="Advanced sensors…",Left=20,Top=360,Width=326,Height=44,BackColor=line};
            advanced.Click+=(s,e)=>ConfigureAdvancedSensors(f);
            f.Controls.AddRange(new Control[]{ok,advanced});
            StyleAppearanceDialog(f,ok);
            OrbitChrome.Apply(f,parent as Form??this,BackColor,ink,gold);
            if(f.ShowDialog(parent)!=DialogResult.OK)return;
            gpuMode=gpu.SelectedIndex;
            networkId=net.SelectedIndex==0?"":all[net.SelectedIndex-1].Id;
            var selected=new[]{one.Text,two.Text}.Where(t=>t!="None").Distinct().ToArray();
            drives=selected;
            history.Clear();
            RefreshWork();
            Invalidate();
            try{Directory.CreateDirectory(Path.GetDirectoryName(sourceFile));File.WriteAllLines(sourceFile,new[]{gpuMode.ToString(),networkId}.Concat(drives));}
            catch(Exception ex){OrbitDialog.Show(ex.Message,"Sources could not be saved");}
        }
    }
}
