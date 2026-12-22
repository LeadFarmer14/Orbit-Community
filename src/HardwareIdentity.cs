using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

partial class Orbit {
    sealed class CpuIdentity {
        internal readonly string Model;
        internal readonly int Cores,Threads;
        internal CpuIdentity(string model="",int cores=0,int threads=0){
            Model=model;Cores=cores;Threads=threads;
        }
        internal string Topology(){
            if(Cores>0&&Threads>=Cores)return Cores+" cores  /  "+Threads+" threads";
            if(Threads>0)return Threads+" logical processors";
            return Environment.ProcessorCount+" logical processors";
        }
    }

    sealed class PartitionIdentity {
        internal string Letter,GptType;
        internal int Number,MbrType;
        internal bool Online;
    }

    sealed class DiskIdentity {
        internal string Model;
        internal int Number,Bus,Style;
        internal bool Online;
    }

    sealed class HardwareIdentity {
        internal readonly string[] Selection;
        internal readonly CpuIdentity Cpu;
        readonly Dictionary<string,string> models;
        internal HardwareIdentity(string[] selection,CpuIdentity cpu,Dictionary<string,string> disks){
            Selection=selection;Cpu=cpu;models=disks;
        }
        internal string DriveModel(string root){
            string model;
            return models.TryGetValue(DriveLetter(root),out model)?model:"";
        }
    }

    static readonly CpuIdentity genericCpu=new CpuIdentity();
    static readonly Regex modelSpaces=new Regex(@"[\s\p{Cc}\p{Cf}]+",RegexOptions.CultureInvariant);
    static readonly Regex cpuSuffix=new Regex(@"(?:\s+\d+\s*-\s*Core)?\s+Processor$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex cpuFrequency=new Regex(@"\s+@\s*[\d.,]+\s*[GM]Hz$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex diskSuffix=new Regex(@"\s+(?:(?:SCSI|ATA|NVMe|USB)\s+)?Disk Device$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Guid basicDataGpt=new Guid("EBD0A0A2-B9E5-4433-87C0-68B6B72699C7");

    static string NormalizeModel(string model){
        if(string.IsNullOrWhiteSpace(model))return "";
        string clean=modelSpaces.Replace(model.Replace("(R)","").Replace("(TM)","").Replace("®","").Replace("™","")," ").Trim();
        if(clean.Equals("Unknown",StringComparison.OrdinalIgnoreCase)||
           clean.Equals("Default string",StringComparison.OrdinalIgnoreCase)||
           clean.Equals("To Be Filled By O.E.M.",StringComparison.OrdinalIgnoreCase))return "";
        return clean.Length>120?clean.Substring(0,120).TrimEnd():clean;
    }

    static string NormalizeCpu(string model){
        return cpuSuffix.Replace(cpuFrequency.Replace(NormalizeModel(model),""),"").TrimEnd();
    }

    static string NormalizeDisk(string model){
        string clean=diskSuffix.Replace(NormalizeModel(model),"");
        return clean.Equals("Disk Device",StringComparison.OrdinalIgnoreCase)||
            clean.Equals("Disk Drive",StringComparison.OrdinalIgnoreCase)||
            clean.Equals("Physical Disk",StringComparison.OrdinalIgnoreCase)?"":clean;
    }

    static CpuIdentity ResolveCpu(IEnumerable<CpuIdentity> sockets){
        var rows=sockets.ToArray();
        if(rows.Length==0)return genericCpu;
        var names=rows.Select(s=>NormalizeCpu(s.Model)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        long cores=rows.All(s=>s.Cores>0)?rows.Sum(s=>(long)s.Cores):0;
        long threads=rows.All(s=>s.Threads>0)?rows.Sum(s=>(long)s.Threads):0;
        return new CpuIdentity(names.Length==1?names[0]:"",cores<=int.MaxValue?(int)cores:0,
            threads<=int.MaxValue?(int)threads:0);
    }

    static string DriveLetter(string root){
        if(string.IsNullOrEmpty(root))return "";
        char c=char.ToUpperInvariant(root[0]);
        if(c<'A'||c>'Z')return "";
        if(root.Length==1||(root.Length==2&&root[1]==':')||
           (root.Length==3&&root[1]==':'&&(root[2]=='\\'||root[2]=='/')))return c.ToString();
        return "";
    }

    static string DriveCaption(string root,string model){
        string letter=DriveLetter(root);
        return letter.Length==0?"Drive":letter+":"+(string.IsNullOrEmpty(model)?"":"   "+model);
    }

    static bool IsDirectBasicDisk(DiskIdentity disk,PartitionIdentity partition){
        // ATA, SAS, SATA and NVMe only. Do not guess for RAID, virtual disks, Storage Spaces,
        // iSCSI, unknown buses, or Windows Logical Disk Manager partitions.
        if(!disk.Online||!partition.Online||
           (disk.Bus!=3&&disk.Bus!=10&&disk.Bus!=11&&disk.Bus!=17))return false;
        if(disk.Style==2){
            Guid type;
            return Guid.TryParse(partition.GptType,out type)&&type==basicDataGpt;
        }
        return disk.Style==1&&(partition.MbrType==0x06||partition.MbrType==0x07||
            partition.MbrType==0x0b||partition.MbrType==0x0c||partition.MbrType==0x0e);
    }

    static Dictionary<string,string> ResolveDisks(IEnumerable<string> selection,
        IEnumerable<PartitionIdentity> partitions,IEnumerable<DiskIdentity> disks){
        var models=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(string root in selection){
            string letter=DriveLetter(root);
            if(letter=="")continue;
            var matches=partitions.Where(p=>DriveLetter(p.Letter)==letter).Take(2).ToArray();
            if(matches.Length!=1||matches[0].Number<0)continue;
            var physical=disks.Where(d=>d.Number==matches[0].Number).Take(2).ToArray();
            if(physical.Length!=1||!IsDirectBasicDisk(physical[0],matches[0]))continue;
            string model=NormalizeDisk(physical[0].Model);
            if(model.Length>0)models[letter]=model;
        }
        return models;
    }

    static int WmiNumber(ManagementObject row,string property){
        object value=row[property];
        if(value==null)return -1;
        try{return Convert.ToInt32(value,CultureInfo.InvariantCulture);}
        catch(FormatException){return -1;}
        catch(InvalidCastException){return -1;}
        catch(OverflowException){return -1;}
    }

    static List<T> ReadIdentityRows<T>(string scope,string query,Func<ManagementObject,T> project,
        Stopwatch elapsed,int limit){
        long remaining=2200-elapsed.ElapsedMilliseconds;
        if(remaining<=0)return null;
        var options=new EnumerationOptions{ReturnImmediately=true,Rewindable=false,BlockSize=1,
            Timeout=TimeSpan.FromMilliseconds(remaining)};
        var result=new List<T>();
        try{
            using(var scan=new ManagementObjectSearcher(new ManagementScope(scope),new ObjectQuery(query),options))
            using(var rows=scan.Get()){
                foreach(ManagementObject row in rows)using(row){
                    // Reject a partial result: it cannot prove that a mapping is unique.
                    if(elapsed.ElapsedMilliseconds>=2200||result.Count>=limit)return null;
                    result.Add(project(row));
                }
            }
            return elapsed.ElapsedMilliseconds<2200?result:null;
        }catch(ManagementException){return null;}
        catch(COMException){return null;}
        catch(UnauthorizedAccessException){return null;}
        catch(System.Security.SecurityException){return null;}
        catch(InvalidOperationException){return null;}
    }

    static HardwareIdentity DiscoverIdentity(string[] selection,CpuIdentity priorCpu){
        var elapsed=Stopwatch.StartNew();
        CpuIdentity cpu=priorCpu;
        if(cpu==null||cpu.Model.Length==0){
            var sockets=ReadIdentityRows(@"root\CIMV2",
                "SELECT Name,NumberOfCores,NumberOfLogicalProcessors FROM Win32_Processor",
                row=>new CpuIdentity(Convert.ToString(row["Name"],CultureInfo.InvariantCulture),
                    WmiNumber(row,"NumberOfCores"),WmiNumber(row,"NumberOfLogicalProcessors")),elapsed,32);
            cpu=sockets==null?(priorCpu??genericCpu):ResolveCpu(sockets);
        }

        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        if(selection.Any(root=>DriveLetter(root)!="")){
            const string storage=@"root\Microsoft\Windows\Storage";
            var partitions=ReadIdentityRows(storage,
                "SELECT DriveLetter,DiskNumber,GptType,MbrType,IsOffline FROM MSFT_Partition",
                row=>new PartitionIdentity{
                    Letter=Convert.ToString(row["DriveLetter"],CultureInfo.InvariantCulture),
                    Number=WmiNumber(row,"DiskNumber"),GptType=Convert.ToString(row["GptType"],CultureInfo.InvariantCulture),
                    MbrType=WmiNumber(row,"MbrType"),Online=row["IsOffline"] is bool&&!(bool)row["IsOffline"]
                },elapsed,256);
            // Windows documents MSFT_Partition.DiskNumber as corresponding to MSFT_Disk.Number.
            if(partitions!=null){
                var disks=ReadIdentityRows(storage,
                    "SELECT Number,Model,BusType,PartitionStyle,IsOffline FROM MSFT_Disk",
                    row=>new DiskIdentity{
                        Number=WmiNumber(row,"Number"),Model=Convert.ToString(row["Model"],CultureInfo.InvariantCulture),
                        Bus=WmiNumber(row,"BusType"),Style=WmiNumber(row,"PartitionStyle"),
                        Online=row["IsOffline"] is bool&&!(bool)row["IsOffline"]
                    },elapsed,128);
                if(disks!=null)result=ResolveDisks(selection,partitions,disks);
            }
        }
        return new HardwareIdentity(selection,cpu,result);
    }

    readonly object hardwareGate=new object();
    volatile HardwareIdentity hardwareIdentity;
    string[] hardwareRequested;
    bool hardwareWorkerRunning;

    void QueueHardwareDiscovery(){
        lock(hardwareGate){
            var selection=drives;
            if(ReferenceEquals(selection,hardwareRequested))return;
            hardwareRequested=selection;
            if(hardwareWorkerRunning)return;
            hardwareWorkerRunning=true;
            ThreadPool.QueueUserWorkItem(_=>ReadHardwareIdentity());
        }
    }

    void ReadHardwareIdentity(){
        for(;;){
            string[] selection;
            lock(hardwareGate){selection=hardwareRequested;}
            var prior=hardwareIdentity;
            var result=DiscoverIdentity(selection,prior==null?null:prior.Cpu);
            lock(hardwareGate){
                if(!closing&&ReferenceEquals(selection,hardwareRequested))hardwareIdentity=result;
                if(closing||ReferenceEquals(selection,hardwareRequested)){hardwareWorkerRunning=false;return;}
            }
        }
    }

    [DllImport("nvml.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]
    static extern int nvmlDeviceGetName(IntPtr device,StringBuilder name,uint length);
    static string ReadNvmlModel(IntPtr device){
        if(device==IntPtr.Zero)return "";
        try{
            var name=new StringBuilder(96);
            return nvmlDeviceGetName(device,name,(uint)name.Capacity)==0?NormalizeModel(name.ToString()):"";
        }catch(EntryPointNotFoundException){return "";}
        catch(DllNotFoundException){return "";}
        catch(BadImageFormatException){return "";}
    }

    static string GpuHeading(Data data){
        if(data.gpuSource=="GPU • NVIDIA"&&!string.IsNullOrEmpty(data.gpuModel))
            return "GPU  /  "+data.gpuModel;
        return data.gpuSource.Replace(" • ","  /  ");
    }
}
