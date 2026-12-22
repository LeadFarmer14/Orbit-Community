using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml;

partial class Orbit {
    // Optional, read-only integration with the upstream LibreHardwareMonitor sensor
    // tree. ORBIT never starts a server, installs a driver, sets a control, or
    // communicates with a remote address.
    const int AdvancedResponseLimit=1024*1024,AdvancedMaxSensors=1024;
    const string AdvancedDownloads="https://github.com/LibreHardwareMonitor/LibreHardwareMonitor#nightly-builds";
    [DataContract]
    sealed class LhmNode {
        [DataMember(Name="Text")]public string Text;
        [DataMember(Name="HardwareId")]public string HardwareId;
        [DataMember(Name="SensorId")]public string SensorId;
        [DataMember(Name="Type")]public string Type;
        [DataMember(Name="RawValue",EmitDefaultValue=false)]public object Raw;
        [DataMember(Name="Value")]public string Formatted;
        [DataMember(Name="Children")]public LhmNode[] Children;
    }
    sealed class LhmSensor {
        internal readonly string Id,Name,Hardware,Type;
        internal readonly double? Value;
        internal LhmSensor(string id,string name,string hardware,string type,double? value){
            Id=id;Name=name;Hardware=hardware;Type=type;Value=value;
        }
        internal string Caption {get{return Hardware.Length==0?Name:Hardware+" · "+Name;}}
        public override string ToString(){return Caption+"  ["+AdvancedUnit(Type)+"]";}
    }
    sealed class LhmSnapshot {
        internal readonly LhmSensor[] Sensors;
        internal readonly string Error;
        internal readonly bool LegacyRawFormat;
        internal LhmSnapshot(LhmSensor[] sensors,string error="",bool legacy=false){Sensors=sensors;Error=error;LegacyRawFormat=legacy;}
        internal LhmSensor Find(string id,string type){return Sensors.FirstOrDefault(s=>s.Id==id&&s.Type==type);}
    }
    static readonly LhmSnapshot EmptyAdvanced=new LhmSnapshot(new LhmSensor[0],"Hardware readings are not active.");
    static string AdvancedUnit(string type){
        switch(type){
            case "Temperature":return "°C";
            case "Clock":return "MHz";
            case "Power":return "W";
            case "Fan":return "RPM";
            case "Voltage":return "V";
            case "Current":return "A";
            case "Load":case "Control":case "Level":return "%";
            case "Data":return "GB";
            case "SmallData":return "MB";
            case "Throughput":return "MB/s";
            case "Frequency":return "Hz";
            case "Energy":return "mWh";
            case "Flow":return "L/h";
            case "TimeSpan":return "s";
            case "Timing":return "ns";
            case "Noise":return "dBA";
            case "Conductivity":return "µS/cm";
            case "Humidity":return "%";
            case "Factor":return "×";
            default:return "";
        }
    }
    static bool AdvancedId(string id){return !String.IsNullOrEmpty(id)&&id.Length<=220&&id[0]=='/'&&!id.Any(char.IsControl);}
    static string AdvancedText(string s,int max=100){
        if(String.IsNullOrEmpty(s))return "";
        var safe=new string(s.Where(c=>!char.IsControl(c)).Take(max).ToArray()).Trim();return safe;
    }
    static double? AdvancedNumber(LhmNode node){
        // Data units changed between upstream versions. Use the displayed explicit
        // GB/MB value instead of assuming the scale of an older raw data field.
        bool numericRaw=node.Raw is double||node.Raw is float||node.Raw is int||node.Raw is long||node.Raw is decimal;
        if(numericRaw&&node.Type!="Data"&&node.Type!="SmallData"){
            var raw=Convert.ToDouble(node.Raw,CultureInfo.InvariantCulture);
            if(double.IsNaN(raw)||double.IsInfinity(raw)||Math.Abs(raw)>1e14)return null;
            return node.Type=="Throughput"?raw/1000000.0:raw;
        }
        // Older providers report only a formatted reading. Accept only explicit,
        // unambiguous units; never manufacture a value for missing readings.
        string value=(node.Formatted??"").Trim(),unit=AdvancedUnit(node.Type);
        if(unit==""||value.Length>48)return null;
        double multiplier=1;
        if(node.Type=="Temperature"&&value.EndsWith("°F",StringComparison.Ordinal))unit="°F";
        else if(node.Type=="Data"){
            if(value.EndsWith("MB",StringComparison.Ordinal)){unit="MB";multiplier=.001;}
            else if(value.EndsWith(" B",StringComparison.Ordinal)){unit="B";multiplier=1e-9;}
        }else if(node.Type=="SmallData"){
            if(value.EndsWith("GB",StringComparison.Ordinal)){unit="GB";multiplier=1000;}
            else if(value.EndsWith(" B",StringComparison.Ordinal)){unit="B";multiplier=1e-6;}
        }else if(node.Type=="Throughput"){
            if(value.EndsWith("GB/s",StringComparison.Ordinal)){unit="GB/s";multiplier=1000;}
            else if(value.EndsWith("KB/s",StringComparison.Ordinal)){unit="KB/s";multiplier=.001;}
            else if(value.EndsWith("B/s",StringComparison.Ordinal)&&!value.EndsWith("MB/s",StringComparison.Ordinal)){unit="B/s";multiplier=.000001;}
        }
        if(!value.EndsWith(unit,StringComparison.Ordinal))return null;
        string number=value.Substring(0,value.Length-unit.Length).Trim();
        if(number.Contains(",")&&number.Contains("."))return null;
        double parsed;
        if(!double.TryParse(number.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out parsed)||double.IsNaN(parsed)||double.IsInfinity(parsed))return null;
        return unit=="°F"?(parsed-32)*5/9:parsed*multiplier;
    }
    static double? AdvancedPlausible(string type,double? value){
        if(!value.HasValue||double.IsNaN(value.Value)||double.IsInfinity(value.Value)||Math.Abs(value.Value)>1e12)return null;
        double v=value.Value;
        if(type=="Temperature")return v>=-100&&v<=300?value:null;
        if(type=="Load"||type=="Control"||type=="Level"||type=="Humidity")return v>=0&&v<=100?value:null;
        if(type=="Fan")return v>=0&&v<=100000?value:null;
        if(type=="Clock")return v>=0&&v<=100000?value:null;
        if(type=="Power")return v>=0&&v<=100000?value:null;
        if(type=="Voltage"||type=="Current")return Math.Abs(v)<=10000?value:null;
        return v>=0?value:null;
    }
    static LhmSnapshot ParseAdvancedSnapshot(byte[] bytes){
        if(bytes==null||bytes.Length==0||bytes.Length>AdvancedResponseLimit)return new LhmSnapshot(new LhmSensor[0],"Sensor response was empty or too large.");
        try{
            var quotas=new XmlDictionaryReaderQuotas{MaxDepth=32,MaxStringContentLength=4096,MaxArrayLength=4096,MaxBytesPerRead=4096,MaxNameTableCharCount=16384};
            var serializer=new DataContractJsonSerializer(typeof(LhmNode),null,8192,false,null,false);
            LhmNode root;
            using(var reader=JsonReaderWriterFactory.CreateJsonReader(bytes,quotas))root=(LhmNode)serializer.ReadObject(reader);
            var list=new Dictionary<string,LhmSensor>(StringComparer.Ordinal);var duplicates=new HashSet<string>(StringComparer.Ordinal);
            Action<LhmNode,string,int> walk=null;
            int visited=0;bool legacyRaw=false;
            walk=(node,hardware,depth)=>{
                if(node==null)return;
                if(++visited>8192||depth>24)throw new SerializationException("Sensor tree exceeded limits.");
                if(!String.IsNullOrEmpty(node.HardwareId))hardware=AdvancedText(node.Text,90);
                if(AdvancedId(node.SensorId)&&AdvancedUnit(node.Type)!=""){
                    if(node.Raw is string)legacyRaw=true;
                    if(list.ContainsKey(node.SensorId)){list.Remove(node.SensorId);duplicates.Add(node.SensorId);}
                    else if(!duplicates.Contains(node.SensorId)){
                        if(list.Count>=AdvancedMaxSensors)throw new SerializationException("Too many sensors.");
                        string name=AdvancedText(node.Text,90);
                        if(name!="")list.Add(node.SensorId,new LhmSensor(node.SensorId,name,hardware,node.Type,AdvancedPlausible(node.Type,AdvancedNumber(node))));
                    }
                }
                if(node.Children!=null)foreach(var child in node.Children)walk(child,hardware,depth+1);
            };
            walk(root,"",0);
            var sensors=list.Values.OrderBy(s=>s.Hardware,StringComparer.OrdinalIgnoreCase).ThenBy(s=>s.Name,StringComparer.OrdinalIgnoreCase).ThenBy(s=>s.Id,StringComparer.Ordinal).ToArray();
            return new LhmSnapshot(sensors,sensors.Length==0?"No supported sensors were reported.":"",legacyRaw);
        }catch(SerializationException){return new LhmSnapshot(new LhmSensor[0],"Invalid or unsupported sensor response.");}
         catch(XmlException){return new LhmSnapshot(new LhmSensor[0],"Invalid sensor response.");}
         catch(ArgumentException){return new LhmSnapshot(new LhmSensor[0],"Invalid sensor response.");}
         catch(FormatException){return new LhmSnapshot(new LhmSensor[0],"Invalid sensor response.");}
         catch(OverflowException){return new LhmSnapshot(new LhmSensor[0],"Invalid sensor response.");}
    }
    static Uri AdvancedAddress(int port){return new Uri("http://127.0.0.1:"+port.ToString(CultureInfo.InvariantCulture)+"/data.json");}
    static LhmSnapshot ReadAdvancedSnapshot(int port){
        if(port<1024||port>65535)return new LhmSnapshot(new LhmSensor[0],"Choose a local port from 1024 to 65535.");
        try{
            var request=(HttpWebRequest)WebRequest.Create(AdvancedAddress(port));
            request.Proxy=null;request.UseDefaultCredentials=false;request.AllowAutoRedirect=false;
            request.Method="GET";request.Accept="application/json";request.KeepAlive=false;
            request.Timeout=1000;request.ReadWriteTimeout=1000;
            // Bound the whole response, even a peer that slowly streams bytes.
            using(var deadline=new System.Threading.Timer(_=>{try{request.Abort();}catch{}},null,1500,System.Threading.Timeout.Infinite))
            using(var response=(HttpWebResponse)request.GetResponse()){
                if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>AdvancedResponseLimit)
                    return new LhmSnapshot(new LhmSensor[0],"Unexpected local sensor response.");
                using(var input=response.GetResponseStream())
                using(var payload=new MemoryStream()){
                    if(input==null)return new LhmSnapshot(new LhmSensor[0],"Empty local sensor response.");
                    var chunk=new byte[8192];
                    int count;
                    while((count=input.Read(chunk,0,chunk.Length))>0){
                        if(payload.Length+count>AdvancedResponseLimit)return new LhmSnapshot(new LhmSensor[0],"Local sensor response exceeded the size limit.");
                        payload.Write(chunk,0,count);
                    }
                    var snapshot=ParseAdvancedSnapshot(payload.ToArray());
                    // v0.9.6 sends formatted strings in RawValue and its listener
                    // can silently fall back to all interfaces. Require a fixed build.
                    return snapshot.LegacyRawFormat?new LhmSnapshot(new LhmSensor[0],
                        "Legacy LibreHardwareMonitor web server detected. Use a newer loopback-fixed build."):snapshot;
                }
            }
        }catch(WebException ex){
            var response=ex.Response as HttpWebResponse;
            if(response!=null)using(response){
                if(response.StatusCode==HttpStatusCode.Unauthorized||response.StatusCode==HttpStatusCode.Forbidden)
                    return new LhmSnapshot(new LhmSensor[0],"Local provider requires authentication. ORBIT does not send credentials.");
            }
            return new LhmSnapshot(new LhmSensor[0],"Local LibreHardwareMonitor endpoint not reachable.");
        }catch(IOException){return new LhmSnapshot(new LhmSensor[0],"Local LibreHardwareMonitor read failed.");}
         catch(InvalidOperationException){return new LhmSnapshot(new LhmSensor[0],"Local sensor connection failed.");}
         catch(System.Security.SecurityException){return new LhmSnapshot(new LhmSensor[0],"Local sensor access was denied.");}
    }

    bool advancedEnabled,advancedDemand;
    int advancedPort=8085,advancedGeneration,advancedInFlight;
    long advancedDue;
    readonly Stopwatch advancedClock=Stopwatch.StartNew();
    LhmSnapshot advancedSnapshot=EmptyAdvanced;
    readonly Dictionary<string,List<double?>> advancedHistory=new Dictionary<string,List<double?>>(StringComparer.Ordinal);
    string AdvancedSettingsFile {get{return Path.Combine(Path.GetDirectoryName(config),"advanced-sensors-v1.txt");}}
    void LoadAdvancedSettings(){
        try{
            if(!File.Exists(AdvancedSettingsFile)||new FileInfo(AdvancedSettingsFile).Length>128)return;
            var lines=File.ReadAllLines(AdvancedSettingsFile);int port;
            if(lines.Length==3&&lines[0]=="ORBIT-ADVANCED-1"&&int.TryParse(lines[2],out port)&&port>=1024&&port<=65535){
                advancedEnabled=lines[1]=="on";advancedPort=port;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    bool SaveAdvancedSettings(bool enabled,int port){
        if(port<1024||port>65535)return false;
        string path=AdvancedSettingsFile,temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllLines(temp,new[]{"ORBIT-ADVANCED-1",enabled?"on":"off",port.ToString(CultureInfo.InvariantCulture)});
            if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);
            advancedEnabled=enabled;advancedPort=port;advancedGeneration++;advancedDemand=false;advancedDue=0;
            advancedSnapshot=EmptyAdvanced;advancedHistory.Clear();RefreshWork();Invalidate();return true;
        }catch(Exception ex){OrbitDialog.Show(this,ex.Message,"Advanced sensors could not be saved");return false;}
        finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    bool AdvancedShouldPoll(){return runtimeStarted&&!closing&&RenderingVisible&&!deck&&advancedEnabled&&DashboardBoard.Any(w=>IsAdvancedWidget(w.Kind));}
    void RefreshAdvancedDemand(){
        bool active=AdvancedShouldPoll();
        if(active!=advancedDemand){
            advancedDemand=active;advancedGeneration++;advancedDue=0;
            if(!active){advancedSnapshot=EmptyAdvanced;advancedHistory.Clear();ReleaseBundledSensors();}
        }
        if(active){
            var ids=DashboardBoard.Where(w=>IsAdvancedWidget(w.Kind)).Select(w=>w.SensorId).ToArray();
            foreach(var key in advancedHistory.Keys.Where(k=>!ids.Contains(k)).ToArray())advancedHistory.Remove(key);
        }
    }
    void QueueAdvancedRead(int port,Action<LhmSnapshot> complete){
        ThreadPool.QueueUserWorkItem(_=>{
            var result=HasResource(EmbeddedSensorsResource)?ReadBundledSensors():ReadAdvancedSnapshot(port);
            try{if(!IsDisposed&&IsHandleCreated)BeginInvoke((MethodInvoker)(()=>{if(!IsDisposed&&!closing)complete(result);}));}
            catch(InvalidOperationException){}catch(System.ComponentModel.InvalidAsynchronousStateException){}
        });
    }
    void PollAdvancedSensors(){
        if(!advancedDemand||advancedClock.ElapsedMilliseconds<advancedDue||Interlocked.CompareExchange(ref advancedInFlight,1,0)!=0)return;
        int generation=advancedGeneration,port=advancedPort;
        QueueAdvancedRead(port,result=>{
            Interlocked.Exchange(ref advancedInFlight,0);
            if(!advancedDemand||generation!=advancedGeneration)return;
            advancedSnapshot=result;advancedDue=advancedClock.ElapsedMilliseconds+(result.Error==""?2000:10000);
            var current=DashboardBoard.Where(w=>IsAdvancedWidget(w.Kind)).ToArray();
            foreach(var widget in current.GroupBy(w=>w.SensorId,StringComparer.Ordinal).Select(group=>group.First())){
                List<double?> samples;
                if(!advancedHistory.TryGetValue(widget.SensorId,out samples))advancedHistory[widget.SensorId]=samples=new List<double?>(60);
                // A single sensor may be displayed twice. Record once per poll.
                var sensor=result.Find(widget.SensorId,widget.SensorType);
                if(samples.Count==60)samples.RemoveAt(0);samples.Add(sensor==null?null:sensor.Value);
            }
            foreach(var widget in current)Invalidate(DashboardWidgetBounds(widget.Grid));
        });
    }
    void ConfigureAdvancedSensors(Form parent){
        if(HasResource(EmbeddedSensorsResource)){
            using(var dialog=DashDialog("Data sources · Advanced sensors",new Size(590,300))){
                var title=new Label{Left=20,Top=14,Width=550,Height=34,Text="Included hardware sensor provider",ForeColor=gold};
                var enable=new CheckBox{Left=20,Top=58,Width=550,Height=30,Text="Enable advanced Dashboard sensors",Checked=advancedEnabled};
                var instructions=new Label{Left=20,Top=100,Width=550,Height=70,ForeColor=dim,
                    Text="No separate app or network setup required. Supported readings vary by device and Windows driver. ORBIT never installs a driver or changes hardware controls."};
                var status=new Label{Left=20,Top=174,Width=550,Height=48,ForeColor=dim,Text="Choose Test sensors to check availability."};
                var test=DashDialogButton("Test sensors",20,247,175);
                var cancel=DashDialogButton("Cancel",205,247,172,DialogResult.Cancel);
                var save=DashDialogButton("Save",389,247,181,DialogResult.OK);dialog.CancelButton=cancel;
                test.Click+=(s,e)=>{
                    test.Enabled=false;status.Text="Checking hardware…";
                    QueueAdvancedRead(advancedPort,result=>{
                        if(dialog.IsDisposed)return;
                        test.Enabled=true;status.Text=result.Error==""?result.Sensors.Count(v=>v.Value.HasValue)+" readings available. Unsupported readings stay N/A.":result.Error;
                    });
                };
                dialog.Controls.AddRange(new Control[]{title,enable,instructions,status,test,cancel,save});
                StyleAppearanceDialog(dialog,save);OrbitChrome.Apply(dialog,parent??this,BackColor,ink,gold);
                if(dialog.ShowDialog(parent??this)==DialogResult.OK)SaveAdvancedSettings(enable.Checked,advancedPort);
            }
            return;
        }
        ConfigureLegacyAdvancedSensors(parent);
    }
    void ConfigureLegacyAdvancedSensors(Form parent){
        using(var dialog=DashDialog("Data sources · Advanced sensors",new Size(590,390))){
            var title=new Label{Left=20,Top=14,Width=550,Height=34,Text="LibreHardwareMonitor • optional hardware readings",ForeColor=gold};
            var enable=new CheckBox{Left=20,Top=58,Width=550,Height=30,Text="Enable advanced Dashboard sensors",Checked=advancedEnabled};
            DashLabel(dialog,"Local port",20,100);
            var port=new NumericUpDown{Left=138,Top=98,Width=120,Minimum=1024,Maximum=65535,Value=advancedPort,AccessibleName="LibreHardwareMonitor local port"};
            var test=DashDialogButton("Test connection",280,92,150);
            var instructions=new Label{Left=20,Top=142,Width=550,Height=135,ForeColor=dim,
                Text="Use a LibreHardwareMonitor build with the loopback binding fix (v0.9.6 has a known issue). In Remote Web Server, bind only to 127.0.0.1 on this port; never allow LAN or public network access. ORBIT sends local read requests only. It never installs a driver or changes hardware controls."};
            var status=new Label{Name="AdvancedSensorConnectionStatus",Left=20,Top=281,Width=550,Height=45,ForeColor=dim,Text=advancedEnabled?"Advanced source enabled.":"Advanced source is off."};
            var download=DashDialogButton("Official project",20,340,174);
            var cancel=DashDialogButton("Cancel",205,340,172,DialogResult.Cancel);
            var save=DashDialogButton("Save",389,340,181,DialogResult.OK);dialog.CancelButton=cancel;
            download.Click+=(s,e)=>{try{Process.Start(AdvancedDownloads);}catch(Exception ex){OrbitDialog.Show(dialog,ex.Message,"Could not open official download");}};
            test.Click+=(s,e)=>{
                test.Enabled=false;status.Text="Checking 127.0.0.1…";int selected=(int)port.Value;
                QueueAdvancedRead(selected,result=>{
                    if(dialog.IsDisposed)return;
                    test.Enabled=true;status.Text=result.Error==""?result.Sensors.Length+" sensors available on this PC.":result.Error;
                });
            };
            dialog.Controls.AddRange(new Control[]{title,enable,port,test,instructions,status,download,cancel,save});
            StyleAppearanceDialog(dialog,save);OrbitChrome.Apply(dialog,parent??this,BackColor,ink,gold);
            if(dialog.ShowDialog(parent??this)==DialogResult.OK)SaveAdvancedSettings(enable.Checked,(int)port.Value);
        }
    }
    static bool IsAdvancedWidget(DashKind kind){return (int)kind>=(int)DashKind.CpuTemperature&&(int)kind<=(int)DashKind.AdvancedSensor;}
    static bool AdvancedMatches(DashKind kind,LhmSensor sensor){
        string id=sensor.Id.ToLowerInvariant(),name=sensor.Name.ToLowerInvariant();
        bool cpu=id.StartsWith("/amdcpu/")||id.StartsWith("/intelcpu/")||id.StartsWith("/cpu-amd/")||id.StartsWith("/cpu-intel/")||id.StartsWith("/cpu/");
        bool gpu=id.StartsWith("/nvidiagpu/")||id.StartsWith("/amdgpu/")||id.StartsWith("/intelgpu/")||id.StartsWith("/gpu-")||id.StartsWith("/gpu/");
        bool storage=id.StartsWith("/nvme/")||id.StartsWith("/ssd/")||id.StartsWith("/hdd/")||id.StartsWith("/storage/")||id.StartsWith("/ata/")||id.StartsWith("/scsi/");
        switch(kind){
            case DashKind.CpuTemperature:return cpu&&sensor.Type=="Temperature"&&!name.Contains("distance")&&!name.Contains("limit");
            case DashKind.CpuPower:return cpu&&sensor.Type=="Power";
            case DashKind.CpuClock:return cpu&&sensor.Type=="Clock";
            case DashKind.GpuClock:return gpu&&sensor.Type=="Clock";
            case DashKind.GpuSensorTemperature:return gpu&&sensor.Type=="Temperature"&&!name.Contains("hot")&&!name.Contains("junction")&&!name.Contains("limit")&&!name.Contains("memory");
            case DashKind.GpuSensorPower:return gpu&&sensor.Type=="Power";
            case DashKind.GpuHotspot:return gpu&&sensor.Type=="Temperature"&&(name.Contains("hot spot")||name.Contains("hotspot")||name.Contains("junction")&&!name.Contains("memory"));
            case DashKind.FanSpeed:return sensor.Type=="Fan";
            case DashKind.SsdTemperature:return storage&&sensor.Type=="Temperature"&&!name.Contains("limit");
            default:return AdvancedUnit(sensor.Type)!="";
        }
    }
    LhmSensor PickAdvancedSensor(Form parent,DashKind kind,string priorId){
        using(var dialog=DashDialog("Dashboard · Choose hardware sensor",new Size(610,420))){
            var hint=new Label{Left=20,Top=12,Width=570,Height=45,ForeColor=dim,
                Text="Select the exact device and sensor. Readings come from the local hardware sensor provider."};
            var search=new TextBox{Name="AdvancedSensorSearch",Left=20,Top=61,Width=570,AccessibleName="Search hardware sensors"};
            var list=new ListBox{Name="AdvancedSensorList",Left=20,Top=94,Width=570,Height=205,AccessibleName="Available hardware sensors"};
            var status=new Label{Name="AdvancedSensorPickerStatus",Left=20,Top=305,Width=570,Height=42,ForeColor=dim};
            var setup=DashDialogButton("Source setup",20,368,135);
            var discover=DashDialogButton("Refresh",166,368,130);
            var cancel=DashDialogButton("Cancel",307,368,136,DialogResult.Cancel);
            var use=DashDialogButton("Use sensor",454,368,136,DialogResult.OK);dialog.CancelButton=cancel;use.Enabled=false;
            LhmSnapshot snapshot=EmptyAdvanced;
            Action filter=()=>{
                var selected=list.SelectedItem as LhmSensor;string current=selected==null?priorId:selected.Id;
                var sensors=snapshot.Sensors.Where(s=>AdvancedMatches(kind,s)&&s.ToString().IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
                list.Items.Clear();list.Items.AddRange(sensors.Cast<object>().ToArray());
                list.SelectedIndex=Array.FindIndex(sensors,s=>s.Id==current);
                if(list.SelectedIndex<0&&sensors.Length==1)list.SelectedIndex=0;
                use.Enabled=list.SelectedIndex>=0;
                status.Text=snapshot.Error!=""?snapshot.Error:sensors.Length+" matching sensors. Missing readings stay N/A.";
            };
            Action refresh=()=>{
                if(!advancedEnabled){snapshot=EmptyAdvanced;filter();status.Text="Enable hardware sensors in Source setup first.";return;}
                discover.Enabled=false;status.Text="Discovering local hardware sensors…";
                QueueAdvancedRead(advancedPort,result=>{if(dialog.IsDisposed)return;discover.Enabled=true;snapshot=result;filter();});
            };
            setup.Click+=(s,e)=>{ConfigureAdvancedSensors(dialog);refresh();};
            discover.Click+=(s,e)=>refresh();search.TextChanged+=(s,e)=>filter();
            list.SelectedIndexChanged+=(s,e)=>use.Enabled=list.SelectedIndex>=0;
            list.DoubleClick+=(s,e)=>{if(use.Enabled)use.PerformClick();};
            dialog.Controls.AddRange(new Control[]{hint,search,list,status,setup,discover,cancel,use});
            StyleAppearanceDialog(dialog,use);OrbitChrome.Apply(dialog,parent,BackColor,ink,gold);
            dialog.Shown+=(s,e)=>refresh();
            return dialog.ShowDialog(parent)==DialogResult.OK?list.SelectedItem as LhmSensor:null;
        }
    }
    static string FormatAdvancedValue(LhmSensor sensor){
        if(sensor==null||!sensor.Value.HasValue)return "N/A";
        int decimals=sensor.Type=="Voltage"||sensor.Type=="Current"||sensor.Type=="Data"||sensor.Type=="SmallData"||sensor.Type=="Throughput"?1:0;
        return sensor.Value.Value.ToString("F"+decimals,CultureInfo.CurrentCulture)+" "+AdvancedUnit(sensor.Type);
    }
    void DrawAdvancedWidget(DashWidget widget,Rectangle r){
        PanelFrame(r);
        var sensor=advancedSnapshot.Find(widget.SensorId,widget.SensorType);
        int p=Math.Max(6,Math.Min(18,r.Width/12)),top=Math.Min(24,r.Height/3);
        string title=widget.Kind==DashKind.AdvancedSensor?widget.SensorCaption:DashName(widget.Kind);
        UiText(title.ToUpperInvariant(),new Rectangle(r.X+p,r.Y+3,Math.Max(0,r.Width-2*p-(DashboardEditing?34:0)),top),Math.Max(10,Math.Min(15,r.Width/12)),gold,true);
        string reading=FormatAdvancedValue(sensor);
        int available=Math.Max(10,r.Height-top-28),valueHeight=widget.Mode==DashMode.Graph?Math.Max(18,available*46/100):available;
        UiText(reading,new Rectangle(r.X+p,r.Y+top+4,r.Width-2*p,valueHeight),FitWidgetText(reading,r.Width-2*p,valueHeight,54),ink,true);
        List<double?> samples;
        if(widget.Mode==DashMode.Graph&&advancedHistory.TryGetValue(widget.SensorId,out samples)){
            int ct=r.Y+top+valueHeight+6,cb=r.Bottom-27;
            var valid=samples.Where(v=>v.HasValue).Select(v=>v.Value).ToArray();
            if(valid.Length>1&&cb>ct+8){
                double min=valid.Min(),max=valid.Max(),span=Math.Max(Math.Max(0.01,Math.Abs(max)*.01),max-min);
                if(r.Height>120)UiText(min.ToString("F1",CultureInfo.CurrentCulture)+" – "+max.ToString("F1",CultureInfo.CurrentCulture)+" "+AdvancedUnit(widget.SensorType),
                    new Rectangle(r.X+p,ct-16,r.Width-2*p,16),10,dim,false,true);
                using(var pen=new Pen(gold,2)){
                    PointF? last=null;
                    for(int i=0;i<samples.Count;i++){
                        if(!samples[i].HasValue){last=null;continue;}
                        float x=r.X+p+(r.Width-2*p)*(60-samples.Count+i)/59f,y=cb-(float)((cb-ct)*Math.Min(1,Math.Max(0,(samples[i].Value-min)/span)));
                        var point=new PointF(x,y);if(last.HasValue)g.DrawLine(pen,last.Value,point);last=point;
                    }
                }
            }
        }
        string footer=!advancedEnabled?"Advanced source off · Settings / Data sources":
            advancedSnapshot.Error!=""?advancedSnapshot.Error:sensor==null?"Selected sensor unavailable":widget.SensorCaption;
        UiText(footer,new Rectangle(r.X+p,r.Bottom-23,r.Width-2*p,21),11,dim);
    }
}
