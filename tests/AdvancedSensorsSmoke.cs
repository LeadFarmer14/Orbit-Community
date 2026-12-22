using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

partial class Orbit {
    // The mock is a disposable loopback-only listener, not an installed service or driver.
    sealed class MockAdvancedEndpoint : IDisposable {
        readonly TcpListener listener;
        readonly Thread worker;
        readonly string body;
        readonly int status;
        internal int Requests,Unexpected;
        volatile bool closing;
        internal int Port {get{return ((IPEndPoint)listener.LocalEndpoint).Port;}}
        internal MockAdvancedEndpoint(string json,int code=200){
            body=json;status=code;listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
            worker=new Thread(Serve){IsBackground=true,Name="Orbit sensor fixture"};worker.Start();
        }
        void Serve(){
            while(!closing)try{
                using(var client=listener.AcceptTcpClient()){
                    client.ReceiveTimeout=1500;client.SendTimeout=1500;
                    using(var stream=client.GetStream()){
                        var headers=new StringBuilder();int b;
                        while((b=stream.ReadByte())>=0&&headers.Length<8192){
                            headers.Append((char)b);
                            if(headers.ToString().EndsWith("\r\n\r\n",StringComparison.Ordinal))break;
                        }
                        string request=headers.ToString().Split(new[]{"\r\n"},StringSplitOptions.None)[0];
                        if(!request.StartsWith("GET /data.json HTTP/",StringComparison.Ordinal))Interlocked.Increment(ref Unexpected);
                        Interlocked.Increment(ref Requests);
                        byte[] content=Encoding.UTF8.GetBytes(body);
                        string response="HTTP/1.1 "+status+" "+(status==200?"OK":"Found")+"\r\nContent-Type: application/json\r\nConnection: close\r\nContent-Length: "+content.Length+"\r\n"+
                            (status==302?"Location: http://127.0.0.1:"+Port+"/not-allowed\r\n":"")+"\r\n";
                        byte[] prefix=Encoding.ASCII.GetBytes(response);stream.Write(prefix,0,prefix.Length);stream.Write(content,0,content.Length);
                    }
                }
            }catch(SocketException){if(closing)return;}catch(IOException){}catch(ObjectDisposedException){return;}
        }
        public void Dispose(){closing=true;listener.Stop();worker.Join(1500);}
    }
    const string AdvancedFixture="{\"Text\":\"Synthetic PC\",\"Children\":[{\"Text\":\"CPU fixture\",\"HardwareId\":\"/amdcpu/0\",\"Children\":[{\"Text\":\"Temperatures\",\"Children\":[{\"SensorId\":\"/amdcpu/0/temperature/0\",\"Type\":\"Temperature\",\"Text\":\"CPU Package\",\"RawValue\":56.5,\"Value\":\"56.5 °C\"},{\"SensorId\":\"/amdcpu/0/temperature/1\",\"Type\":\"Temperature\",\"Text\":\"Distance to TjMax\",\"RawValue\":50},{\"SensorId\":\"/amdcpu/0/temperature/2\",\"Type\":\"Temperature\",\"Text\":\"Missing\",\"Value\":\"-\"}]}]},{\"Text\":\"GPU fixture\",\"HardwareId\":\"/gpu-nvidia/0\",\"Children\":[{\"SensorId\":\"/gpu-nvidia/0/temperature/0\",\"Type\":\"Temperature\",\"Text\":\"GPU Hot Spot\",\"RawValue\":70},{\"SensorId\":\"/gpu-nvidia/0/fan/0\",\"Type\":\"Fan\",\"Text\":\"GPU Fan\",\"RawValue\":1234},{\"SensorId\":\"/gpu-nvidia/0/clock/0\",\"Type\":\"Clock\",\"Text\":\"GPU Clock\",\"Value\":\"2345 MHz\"}]}]}";
    static void CheckAdvancedSensors(string output){
        var fixture=ParseAdvancedSnapshot(Encoding.UTF8.GetBytes(AdvancedFixture));
        Require(fixture.Error==""&&fixture.Sensors.Length==6,"LibreHardwareMonitor sensor tree could not be parsed.");
        var cpu=fixture.Find("/amdcpu/0/temperature/0","Temperature");
        Require(cpu!=null&&cpu.Value==56.5&&cpu.Hardware=="CPU fixture"&&AdvancedMatches(DashKind.CpuTemperature,cpu),"Exact CPU sensor mapping failed.");
        Require(fixture.Find("/amdcpu/0/temperature/2","Temperature").Value==null,"Missing sensor returned a manufactured reading.");
        Require(!AdvancedMatches(DashKind.CpuTemperature,fixture.Find("/amdcpu/0/temperature/1","Temperature")),"Distance-to-limit was treated as CPU heat.");
        Require(AdvancedMatches(DashKind.GpuHotspot,fixture.Find("/gpu-nvidia/0/temperature/0","Temperature")),"Hotspot selection failed.");
        Require(fixture.Find("/gpu-nvidia/0/clock/0","Clock").Value==2345,"Legacy formatted sensor value failed.");
        // Actual v0.9.6 schema serializes RawValue as a formatted string.
        string legacyJson=AdvancedFixture.Replace("\"RawValue\":56.5","\"RawValue\":\"56.5 °C\"");
        var legacy=ParseAdvancedSnapshot(Encoding.UTF8.GetBytes(legacyJson));
        Require(legacy.LegacyRawFormat&&legacy.Find(cpu.Id,cpu.Type).Value==56.5,"Stable provider string raw value crashed the parser.");
        using(var legacyEndpoint=new MockAdvancedEndpoint(legacyJson)){
            Require(ReadAdvancedSnapshot(legacyEndpoint.Port).Error.Contains("loopback-fixed")&&legacyEndpoint.Unexpected==0,
                "Unsafe older provider was accepted without a warning.");
        }
        Require(ParseAdvancedSnapshot(Encoding.UTF8.GetBytes("{broken")).Error!=""&&ParseAdvancedSnapshot(new byte[AdvancedResponseLimit+1]).Error!="","Malformed or oversized response accepted.");
        var widget=new DashWidget(DashKind.CpuTemperature,DashMode.Graph,new Rectangle(0,0,4,6)).WithSensor(cpu);
        DashWidget[] decoded;
        Require(DashDecode(DashEncode(new[]{widget}),out decoded)&&DashEqual(decoded,new[]{widget}),"Selected sensor identity did not round-trip.");
        Require(!DashValid(new DashWidget(DashKind.CpuTemperature,DashMode.Number,new Rectangle(0,0,4,4))),"Unselected sensor could be committed.");
        using(var redirect=new MockAdvancedEndpoint("",302)){
            var result=ReadAdvancedSnapshot(redirect.Port);
            Require(result.Error!=""&&redirect.Requests==1&&redirect.Unexpected==0,"Local provider redirected ORBIT.");
        }
        string temp=Path.Combine(Path.GetTempPath(),"OrbitAdvancedSmoke-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
        try{
            using(var endpoint=new MockAdvancedEndpoint(AdvancedFixture))
            using(var form=new Orbit()){
                Require(ReadAdvancedSnapshot(endpoint.Port).Sensors.Length==6&&endpoint.Unexpected==0,"Read-only local HTTP integration failed.");
                form.config=Path.Combine(temp,"deck.txt");form.checkOrbitUpdates=false;form.gpuMode=3;form.fpsConfig.Enabled=false;
                form.dashboardWidgets=DefaultDashboardWidgets();form.advancedEnabled=false;form.Show();Application.DoEvents();
                Require(!form.advancedDemand,"Default Dashboard started advanced polling.");
                Require(form.SaveAdvancedSettings(true,endpoint.Port)&&File.Exists(form.AdvancedSettingsFile)&&!form.advancedDemand,"Opt-in source polled without an advanced widget.");
                using(var timer=new System.Windows.Forms.Timer{Interval=70}){
                    string error="Sensor picker never displayed its local fixture.";
                    var deadline=System.Diagnostics.Stopwatch.StartNew();
                    timer.Tick+=(sender,args)=>{
                        var picker=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Dashboard · Choose hardware sensor");
                        if(picker==null)return;
                        var list=picker.Controls.OfType<ListBox>().Single(l=>l.Name=="AdvancedSensorList");
                        if(list.Items.Count==0&&deadline.ElapsedMilliseconds<4500)return;
                        timer.Stop();
                        try{
                            Require(list.Items.Count>=2,"Local sensors did not appear in the selection list.");
                            var target=list.Items.Cast<LhmSensor>().First(v=>v.Id==cpu.Id);list.SelectedItem=target;
                            using(var bitmap=new Bitmap(picker.ClientSize.Width,picker.ClientSize.Height)){
                                picker.DrawToBitmap(bitmap,picker.ClientRectangle);bitmap.Save(Path.Combine(output,"advanced-sensor-picker.png"));
                            }
                            picker.Controls.OfType<Button>().Single(b=>b.Text=="Use sensor").PerformClick();
                            error=null;
                        }catch(Exception ex){error=ex.Message;picker.Close();}
                    };
                    timer.Start();var picked=form.PickAdvancedSensor(form,DashKind.CpuTemperature,"");
                    Require(error==null&&picked!=null&&picked.Id==cpu.Id,error??"Wrong sensor selected.");
                }
                form.BeginDashboardEditing();form.SetDashboardDraft(new[]{widget});
                Require(form.advancedDemand,"Visible advanced widget failed to request its source.");
                form.PollAdvancedSensors();
                var wait=System.Diagnostics.Stopwatch.StartNew();
                while(form.advancedSnapshot.Find(cpu.Id,cpu.Type)==null&&wait.ElapsedMilliseconds<4000){Application.DoEvents();Thread.Sleep(20);}
                var live=form.advancedSnapshot.Find(cpu.Id,cpu.Type);
                Require(live!=null&&live.Value==56.5&&endpoint.Unexpected==0,"Actual asynchronous provider read failed.");
                Require(form.SaveDashboardEditing(),"Advanced widget layout could not be saved.");
                form.WindowState=FormWindowState.Minimized;form.RefreshWork();
                Require(!form.advancedDemand&&form.advancedSnapshot.Sensors.Length==0,"Minimizing retained live sensor demand or stale readings.");
                form.WindowState=FormWindowState.Normal;form.RefreshWork();
                Require(form.advancedDemand,"Restoring a visible advanced widget did not reenable polling.");
                form.BeginDashboardEditing();form.SetDashboardDraft(new[]{widget,new DashWidget(DashKind.FanSpeed,DashMode.Number,new Rectangle(4,0,4,5)).WithSensor(fixture.Find("/gpu-nvidia/0/fan/0","Fan")),
                    new DashWidget(DashKind.GpuHotspot,DashMode.Number,new Rectangle(8,0,4,5)).WithSensor(fixture.Find("/gpu-nvidia/0/temperature/0","Temperature"))});
                form.advancedSnapshot=fixture;form.advancedHistory[cpu.Id]=Enumerable.Range(0,60).Select(i=>(double?)(55+2*Math.Sin(i*.22))).ToList();
                form.ClientSize=new Size(1920,720);
                SaveVisual(form,output,"dashboard-advanced-sensors.png");
                form.CancelDashboardEditing();form.SaveAdvancedSettings(false,endpoint.Port);
                Require(!form.advancedDemand&&form.advancedSnapshot.Sensors.Length==0,"Disabling sensors retained demand.");
            }
        }finally{Directory.Delete(temp,true);}
        Console.WriteLine("Advanced sensors: bounded loopback GET, sensor identity/units, missing data, no redirect, real async polling and demand gates passed.");
    }
}
