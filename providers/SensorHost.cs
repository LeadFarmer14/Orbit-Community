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
    // Explicit UTF-8 framing; Windows CI can use a different console code page
    // and Process.StandardInput may write a UTF-8 preamble.
    static readonly StreamReader Requests=new StreamReader(Console.OpenStandardInput(),new UTF8Encoding(false,true),true,1024);
    static readonly StreamWriter Replies=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false),1024){AutoFlush=true};
    static bool ReadRequest(){
        Task<string> request=Task.Factory.StartNew(()=>Requests.ReadLine());
        return request.Wait(10000)&&request.Result!=null&&request.Result.TrimStart('﻿')=="read";
    }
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
    static bool AssemblyFailure(Exception error){
        for(var ex=error;ex!=null;ex=ex.InnerException)
            if(ex is FileNotFoundException||ex is FileLoadException||ex is BadImageFormatException||
                ex is TypeLoadException||ex is MissingMethodException||ex is MissingFieldException)return true;
        return false;
    }
    static int Main(string[] args) {
        // Deterministic packaging/IPC check, explicitly selected only by the
        // smoke harness. Production ORBIT never supplies this argument.
        if(args.Length==1&&args[0]=="--protocol-check")return ProtocolCheck();
        if(args.Length!=0)return 2;
        return ReadHardwareLoop();
    }
    static int ProtocolCheck(){
        var json=new DataContractJsonSerializer(typeof(Node));
        while(true){
            if(!ReadRequest())return 0;
            var root=new Node{Text="Protocol check",Children=new List<Node>{
                new Node{Text="Fixture",HardwareId="/test/0",Children=new List<Node>{
                    new Node{Text="Protocol temperature",SensorId="/test/0/temperature/0",Type="Temperature",RawValue=42}
                }}
            }};
            using(var payload=new MemoryStream()){
                json.WriteObject(payload,root);
                Replies.WriteLine(Convert.ToBase64String(payload.ToArray()));
            }
        }
    }
    static int ReadHardwareLoop() {
        // No motherboard/controller probing or SMBus fan control by default.
        // Some protected readings need a separately authorized driver; never install one.
        // Upstream diagnostics must never share the framed stdout response.
        TextWriter protocol=Replies;
        Console.SetOut(Console.Error);
        var computer=new Computer{IsCpuEnabled=true,IsGpuEnabled=true,IsStorageEnabled=true,IsMemoryEnabled=true};
        var json=new DataContractJsonSerializer(typeof(Node));
        try{
            bool opened=false;
            try{computer.Open();opened=true;}
            catch(Exception ex){
                if(AssemblyFailure(ex))throw;
                // Virtual machines and restricted Windows sessions can lack
                // usable hardware. Keep the IPC alive and return an empty tree.
                Console.Error.WriteLine("Hardware probe unavailable: "+ex.GetType().FullName);
            }
            while(true){
                // Exit on idle or parent disconnect, even if ORBIT crashes.
                if(!ReadRequest())break;
                var root=new Node{Text="Local hardware",Children=new List<Node>()};int count=0;
                if(opened)try{
                    foreach(var hardware in computer.Hardware){
                        try{root.Children.Add(ReadHardware(hardware,0,ref count));}
                        catch(Exception ex){if(AssemblyFailure(ex)||ex is InvalidDataException)throw;Console.Error.WriteLine("Hardware unavailable: "+ex.GetType().FullName);}
                    }
                }catch(Exception ex){if(AssemblyFailure(ex)||ex is InvalidDataException)throw;Console.Error.WriteLine("Hardware collection unavailable: "+ex.GetType().FullName);}
                using(var payload=new MemoryStream()){
                    json.WriteObject(payload,root);
                    if(payload.Length>1024*1024)throw new InvalidDataException("Response too large.");
                    protocol.WriteLine(Convert.ToBase64String(payload.ToArray()));
                    protocol.Flush();
                }
            }
            return 0;
        }catch(Exception ex){Console.Error.WriteLine("Provider failed: "+ex.GetType().FullName);return 1;}
        finally{try{computer.Close();}catch(Exception){}}
    }
}
