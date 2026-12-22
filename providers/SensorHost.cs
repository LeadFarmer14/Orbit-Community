// Read-only subprocess, with no sockets, server, installer, or elevation.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using LibreHardwareMonitor.Hardware;

static class SensorHost {
    [DataContract]
    sealed class Node {
        [DataMember]public string Text;
        [DataMember(EmitDefaultValue=false)]public string HardwareId;
        [DataMember(EmitDefaultValue=false)]public string SensorId;
        [DataMember(EmitDefaultValue=false)]public string Type;
        [DataMember(EmitDefaultValue=false)]public double? RawValue;
        [DataMember(EmitDefaultValue=false)]public string Value;
        [DataMember(EmitDefaultValue=false)]public List<Node> Children;
    }
    static Node ReadHardware(IHardware hardware,int depth,ref int count) {
        if(depth>8||++count>2048)throw new InvalidDataException("Too many hardware entries.");
        var result=new Node{Text=hardware.Name,HardwareId=hardware.Identifier.ToString(),Children=new List<Node>()};
        try{hardware.Update();}catch(Exception){}
        foreach(var sensor in hardware.Sensors){
            if(++count>2048)throw new InvalidDataException("Too many sensors.");
            double? value=sensor.Value;
            if(value.HasValue&&(double.IsNaN(value.Value)||double.IsInfinity(value.Value)))value=null;
            string type=sensor.SensorType.ToString(),formatted=null;
            if(value.HasValue&&(type=="Data"||type=="SmallData"))
                formatted=value.Value.ToString("R",CultureInfo.InvariantCulture)+(type=="Data"?" GB":" MB");
            result.Children.Add(new Node{Text=sensor.Name,SensorId=sensor.Identifier.ToString(),Type=type,RawValue=value,Value=formatted});
        }
        foreach(var child in hardware.SubHardware)result.Children.Add(ReadHardware(child,depth+1,ref count));
        return result;
    }
    static int Main() {
        // No motherboard/controller probing or SMBus fan control by default.
        // Some protected readings need a separately authorized driver; never install one.
        var computer=new Computer{IsCpuEnabled=true,IsGpuEnabled=true,IsStorageEnabled=true,IsMemoryEnabled=true};
        var json=new DataContractJsonSerializer(typeof(Node));
        try{
            computer.Open();
            while(true){
                // Exit on idle or parent disconnect, even if ORBIT crashes.
                Task<string> request=Task.Factory.StartNew(()=>Console.ReadLine());
                if(!request.Wait(10000)||request.Result!="read")break;
                var root=new Node{Text="Local hardware",Children=new List<Node>()};int count=0;
                foreach(var hardware in computer.Hardware)root.Children.Add(ReadHardware(hardware,0,ref count));
                using(var payload=new MemoryStream()){
                    json.WriteObject(payload,root);
                    if(payload.Length>1024*1024)throw new InvalidDataException("Response too large.");
                    Console.WriteLine(Convert.ToBase64String(payload.ToArray()));
                    Console.Out.Flush();
                }
            }
            return 0;
        }catch(Exception){return 1;}
        finally{try{computer.Close();}catch(Exception){}}
    }
}
