using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

partial class Orbit {
    // Icons are static, locally held PNG snapshots. The Deck's existing image
    // loader/cache and v5 tile format remain unchanged. Never launch a source.
    const int ImportedIconBytes=2*1024*1024,ImportedIconPixels=256;
    const int ImportedIconFileLimit=2048;
    static readonly object importedIconGate=new object();

    sealed class AppIconLocation {
        internal string File;
        internal int Index;
        internal AppIconLocation(string file,int index){File=file;Index=index;}
    }

    [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface DeckShellLink {
        [PreserveSig] int GetPath([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int size,IntPtr findData,uint flags);
        [PreserveSig] int GetIDList(out IntPtr list);
        [PreserveSig] int SetIDList(IntPtr list);
        [PreserveSig] int GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder text,int size);
        [PreserveSig] int SetDescription([MarshalAs(UnmanagedType.LPWStr)]string text);
        [PreserveSig] int GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int size);
        [PreserveSig] int SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)]string path);
        [PreserveSig] int GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder text,int size);
        [PreserveSig] int SetArguments([MarshalAs(UnmanagedType.LPWStr)]string text);
        [PreserveSig] int GetHotkey(out ushort key);
        [PreserveSig] int SetHotkey(ushort key);
        [PreserveSig] int GetShowCmd(out int show);
        [PreserveSig] int SetShowCmd(int show);
        [PreserveSig] int GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int size,out int index);
        [PreserveSig] int SetIconLocation([MarshalAs(UnmanagedType.LPWStr)]string path,int index);
        [PreserveSig] int SetRelativePath([MarshalAs(UnmanagedType.LPWStr)]string path,uint reserved);
        [PreserveSig] int Resolve(IntPtr hwnd,uint flags);
        [PreserveSig] int SetPath([MarshalAs(UnmanagedType.LPWStr)]string path);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct DeckPropertyKey {
        internal Guid Format;
        internal uint Id;
    }
    // PROPVARIANT is 24 bytes on x64. The relevant value is VT_LPWSTR.
    [StructLayout(LayoutKind.Explicit,Size=24)]
    struct DeckPropVariant {
        [FieldOffset(0)] internal ushort Type;
        [FieldOffset(8)] internal IntPtr Text;
    }
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface DeckPropertyStore {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index,out DeckPropertyKey key);
        [PreserveSig] int GetValue(ref DeckPropertyKey key,out DeckPropVariant value);
        [PreserveSig] int SetValue(ref DeckPropertyKey key,ref DeckPropVariant value);
        [PreserveSig] int Commit();
    }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref DeckPropVariant value);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SHDefExtractIconW(string path,int index,uint flags,out IntPtr large,out IntPtr small,uint size);
    [DllImport("user32.dll",EntryPoint="DestroyIcon")]
    static extern bool DestroyImportedIcon(IntPtr icon);

    static string LocalIconFile(string path){
        if(string.IsNullOrWhiteSpace(path))return null;
        try{
            path=Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            return IsLocalLinkAvailable(path,false)?path:null;
        }catch{return null;}
    }

    static void AddIconLocation(List<AppIconLocation> sources,string path,int index){
        path=LocalIconFile(path);
        if(path==null)return;
        var ext=Path.GetExtension(path).ToLowerInvariant();
        if(!new[]{".exe",".dll",".ico",".png",".jpg",".jpeg",".bmp",".gif"}.Contains(ext))return;
        if(!sources.Any(s=>s.Index==index&&deckArtComparer.Equals(s.File,path)))
            sources.Add(new AppIconLocation(path,index));
    }
    static void AddIconResource(List<AppIconLocation> sources,string resource){
        if(string.IsNullOrWhiteSpace(resource))return;
        string path=resource.Trim().TrimStart('@');int index=0;
        int comma=path.LastIndexOf(',');
        int n;
        if(comma>=0&&int.TryParse(path.Substring(comma+1).Trim(),out n)){index=n;path=path.Substring(0,comma);}
        AddIconLocation(sources,path,index);
    }
    static string ExactAppPath(string name){
        // Registry lookup is confined to this exact executable name; no scans.
        if(string.IsNullOrEmpty(name)||name.Length>128||Path.GetFileName(name)!=name||
            !Regex.IsMatch(name,@"^[A-Za-z0-9_.-]+\.exe$",RegexOptions.IgnoreCase))return null;
        foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine}){
            foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
                try{
                    using(var root=RegistryKey.OpenBaseKey(hive,view))
                    using(var key=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\"+name,false)){
                        string candidate=key==null?null:LocalIconFile(key.GetValue(null) as string);
                        if(candidate!=null&&Path.GetExtension(candidate).Equals(".exe",StringComparison.OrdinalIgnoreCase))return candidate;
                    }
                }catch{}
            }
        }
        return null;
    }
    static void AddSquirrelIcon(List<AppIconLocation> sources,string target,string args){
        // Squirrel links often start Update.exe --processStart Discord.exe.
        // Accept only a single local executable basename, then immediate app-* dirs.
        if(target==null||args==null||args.Length>2048)return;
        var match=Regex.Match(args,@"(?:^|\s)--processStart(?:\s+|=)(?:""([A-Za-z0-9_.-]+\.exe)""|([A-Za-z0-9_.-]+\.exe))(?=\s|$)",RegexOptions.IgnoreCase);
        if(!match.Success)return;
        string exe=match.Groups[1].Success?match.Groups[1].Value:match.Groups[2].Value;
        if(exe.Equals("Update.exe",StringComparison.OrdinalIgnoreCase))return;
        try{
            string root=Path.GetDirectoryName(target);
            if(!IsLocalLinkAvailable(root,true))return;
            var dirs=Directory.EnumerateDirectories(root,"app-*").Take(33).ToArray();
            if(dirs.Length>32)return;
            var ordered=new List<Tuple<Version,string>>();
            foreach(var dir in dirs){
                Version v;
                if(Version.TryParse(Path.GetFileName(dir).Substring(4),out v)&&IsLocalLinkAvailable(dir,true))
                    ordered.Add(Tuple.Create(v,dir));
            }
            foreach(var dir in ordered.OrderByDescending(d=>d.Item1).Take(3))
                AddIconLocation(sources,Path.Combine(dir.Item2,exe),0);
            AddIconLocation(sources,Path.Combine(root,exe),0);
        }catch{}
    }
    static List<AppIconLocation> DeckAppIconLocations(string selected){
        var result=new List<AppIconLocation>();
        selected=LocalIconFile(selected);
        if(selected==null)return result;
        var ext=Path.GetExtension(selected);
        if(ext.Equals(".exe",StringComparison.OrdinalIgnoreCase)){
            AddIconLocation(result,selected,0);return result;
        }
        if(!ext.Equals(".lnk",StringComparison.OrdinalIgnoreCase))return result;
        // IPersistFile.Load reads metadata. Never call IShellLink.Resolve or
        // ShellExecute, which could probe remote paths or invoke handlers.
        object com=null;
        try{
            if(new FileInfo(selected).Length>1024*1024)return result;
            com=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
            ((IPersistFile)com).Load(selected,0);
            var link=(DeckShellLink)com;
            var path=new StringBuilder(1024);int index;
            if(link.GetIconLocation(path,path.Capacity,out index)>=0)
                AddIconLocation(result,path.ToString(),index);
            try{
                var store=com as DeckPropertyStore;
                if(store!=null){
                    var key=new DeckPropertyKey{Format=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),Id=3};
                    DeckPropVariant value;
                    if(store.GetValue(ref key,out value)>=0){
                        try{if(value.Type==31&&value.Text!=IntPtr.Zero)AddIconResource(result,Marshal.PtrToStringUni(value.Text));}
                        finally{PropVariantClear(ref value);}
                    }
                }
            }catch{}
            path.Length=0;
            string target=null;
            // SLGP_RAWPATH retains environment variables, without resolving.
            if(link.GetPath(path,path.Capacity,IntPtr.Zero,4)>=0){
                string raw=path.ToString();
                target=LocalIconFile(raw)??ExactAppPath(raw);
            }
            var args=new StringBuilder(2048);
            if(link.GetArguments(args,args.Capacity)>=0)AddSquirrelIcon(result,target,args.ToString());
            if(target!=null&&Path.GetExtension(target).Equals(".exe",StringComparison.OrdinalIgnoreCase))
                AddIconLocation(result,target,0);
        }catch{}
        finally{if(com!=null&&Marshal.IsComObject(com))try{Marshal.FinalReleaseComObject(com);}catch{}}
        return result;
    }

    static Bitmap FitImportedIcon(Image image){
        int w=image.Width,h=image.Height;
        if(w<1||h<1||w>1024||h>1024)return null;
        double factor=Math.Min(1,ImportedIconPixels/(double)Math.Max(w,h));
        var result=new Bitmap(Math.Max(1,(int)Math.Round(factor*w)),Math.Max(1,(int)Math.Round(factor*h)),PixelFormat.Format32bppArgb);
        try{
            using(var g=Graphics.FromImage(result)){
                g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(image,new Rectangle(0,0,result.Width,result.Height));
            }
            return result;
        }catch{result.Dispose();throw;}
    }
    static bool PngHeader(byte[] bytes,int at){
        return bytes.Length-at>=24&&bytes[at]==137&&bytes[at+1]==80&&bytes[at+2]==78&&bytes[at+3]==71&&
            bytes[at+4]==13&&bytes[at+5]==10&&bytes[at+6]==26&&bytes[at+7]==10&&bytes[at+12]==73&&bytes[at+13]==72&&bytes[at+14]==68&&bytes[at+15]==82;
    }
    static uint ReadBe32(byte[] b,int i){return ((uint)b[i]<<24)|((uint)b[i+1]<<16)|((uint)b[i+2]<<8)|b[i+3];}
    static bool RasterHeaderBounded(byte[] b){
        if(PngHeader(b,0))return ReadBe32(b,16)>0&&ReadBe32(b,16)<=1024&&ReadBe32(b,20)>0&&ReadBe32(b,20)<=1024;
        // GIF: the logical screen is checked before GDI+ decodes the still.
        if(b.Length>=10&&b[0]==71&&b[1]==73&&b[2]==70){
            int w=BitConverter.ToUInt16(b,6),h=BitConverter.ToUInt16(b,8);
            return w>0&&w<=1024&&h>0&&h<=1024;
        }
        // JPEG: scan bounded header segments for the image size.
        if(b.Length>=4&&b[0]==255&&b[1]==216){
            int i=2,segments=0;
            while(i+3<b.Length&&segments++<256){
                if(b[i++]!=255)return false;
                while(i<b.Length&&b[i]==255)i++;
                if(i>=b.Length)return false;
                int marker=b[i++];
                if(marker==217||marker==218||i+2>b.Length)return false;
                int len=b[i]*256+b[i+1];
                if(len<2||len>b.Length-i)return false;
                if((marker>=192&&marker<=195)||(marker>=197&&marker<=199)||(marker>=201&&marker<=203)||(marker>=205&&marker<=207)){
                    if(len<7)return false;
                    int h=b[i+3]*256+b[i+4],w=b[i+5]*256+b[i+6];
                    return w>0&&w<=1024&&h>0&&h<=1024;
                }
                i+=len;
            }
        }
        if(b.Length>=26&&b[0]==66&&b[1]==77&&BitConverter.ToInt32(b,14)>=40){
            int w=BitConverter.ToInt32(b,18),h=BitConverter.ToInt32(b,22);
            return w>0&&w<=1024&&h!=0&&h>=-1024&&h<=1024;
        }
        return false;
    }
    static Bitmap ReadImportedRaster(byte[] bytes){
        if(bytes==null||bytes.Length<1||bytes.Length>ImportedIconBytes||!RasterHeaderBounded(bytes))return null;
        using(var stream=new MemoryStream(bytes,false))
        using(var art=Image.FromStream(stream,false,true))return FitImportedIcon(art);
    }
    static Bitmap ReadImportedIco(byte[] bytes){
        if(bytes==null||bytes.Length<22||bytes.Length>ImportedIconBytes||BitConverter.ToUInt16(bytes,0)!=0||BitConverter.ToUInt16(bytes,2)!=1)return null;
        int count=BitConverter.ToUInt16(bytes,4);
        if(count<1||count>64||bytes.Length<6+16*count)return null;
        // Preserve the largest genuine frame rather than Icon's default 32/48.
        var entries=Enumerable.Range(0,count).Select(i=>6+16*i).OrderByDescending(i=>(bytes[i]==0?256:bytes[i])*(bytes[i+1]==0?256:bytes[i+1]))
            .ThenByDescending(i=>BitConverter.ToUInt16(bytes,i+6));
        foreach(int i in entries){
            uint length=BitConverter.ToUInt32(bytes,i+8),offset=BitConverter.ToUInt32(bytes,i+12);
            if(length<16||offset<6+16*count||(ulong)offset+length>(ulong)bytes.Length)continue;
            try{
                if(PngHeader(bytes,(int)offset)){
                    if(ReadBe32(bytes,(int)offset+16)>256||ReadBe32(bytes,(int)offset+20)>256)continue;
                    byte[] png=new byte[(int)length];Buffer.BlockCopy(bytes,(int)offset,png,0,png.Length);
                    var raster=ReadImportedRaster(png);
                    if(raster!=null)return raster;
                    continue;
                }
                // Validate DIB dimensions before creating a one-frame ICO.
                int header=BitConverter.ToInt32(bytes,(int)offset);
                if(header<40||header>length||length<40)continue;
                int width=BitConverter.ToInt32(bytes,(int)offset+4),height=BitConverter.ToInt32(bytes,(int)offset+8);
                if(width<=0||width>256||height<=0||height>512)continue;
                using(var data=new MemoryStream()){
                    data.Write(bytes,0,4);data.WriteByte(1);data.WriteByte(0);
                    data.Write(bytes,i,12);data.Write(BitConverter.GetBytes(22),0,4);
                    data.Write(bytes,(int)offset,(int)length);data.Position=0;
                    using(var ico=new Icon(data))
                    using(var bitmap=ico.ToBitmap())return FitImportedIcon(bitmap);
                }
            }catch{}
        }
        return null;
    }
    static Bitmap ReadImportedBytes(byte[] bytes){
        if(bytes!=null&&bytes.Length>=4&&bytes[0]==0&&bytes[1]==0&&bytes[2]==1&&bytes[3]==0)return ReadImportedIco(bytes);
        return ReadImportedRaster(bytes);
    }
    static byte[] ReadBoundedIconFile(string file){
        using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            if(stream.Length<1||stream.Length>ImportedIconBytes)return null;
            var bytes=new byte[(int)stream.Length];int pos=0;
            while(pos<bytes.Length){int n=stream.Read(bytes,pos,bytes.Length-pos);if(n==0)return null;pos+=n;}
            return bytes;
        }
    }
    static Bitmap ExtractInstalledIcon(AppIconLocation source){
        if(source==null||LocalIconFile(source.File)==null)return null;
        IntPtr big=IntPtr.Zero,small=IntPtr.Zero;
        try{
            var ext=Path.GetExtension(source.File).ToLowerInvariant();
            if(ext!=".exe"&&ext!=".dll")return ReadImportedBytes(ReadBoundedIconFile(source.File));
            // Documented Shell resource extraction; no execution of the PE.
            if(SHDefExtractIconW(source.File,source.Index,0,out big,out small,(uint)(256|(32<<16)))<0)return null;
            IntPtr handle=big!=IntPtr.Zero?big:small;
            if(handle==IntPtr.Zero)return null;
            using(var icon=Icon.FromHandle(handle))
            using(var image=icon.ToBitmap())return FitImportedIcon(image);
        }catch{return null;}
        finally{if(big!=IntPtr.Zero)DestroyImportedIcon(big);if(small!=IntPtr.Zero&&small!=big)DestroyImportedIcon(small);}
    }
    static Bitmap ImportDeckApplicationBitmap(string selected,CancellationToken cancel){
        foreach(var source in DeckAppIconLocations(selected).Take(8)){
            if(cancel.IsCancellationRequested)return null;
            var image=ExtractInstalledIcon(source);
            if(image!=null)return image;
        }
        return null;
    }

    static bool EnsureImportedIconDirectory(string folder){
        // Check parents before creating a directory; deny network/reparse paths.
        if(!BackupLocalPath(folder))return false;
        string root=Path.GetPathRoot(folder),part=root;
        if(!IsLocalLinkAvailable(root,true))return false;
        foreach(string next in folder.Substring(root.Length).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries)){
            part=Path.Combine(part,next);
            if(!Directory.Exists(part))Directory.CreateDirectory(part);
            if(!IsLocalLinkAvailable(part,true))return false;
        }
        return true;
    }
    static string StoreImportedIcon(string configPath,Bitmap image,CancellationToken cancel){
        if(image==null||cancel.IsCancellationRequested)return null;
        try{
            byte[] bytes;
            using(var stream=new MemoryStream()){image.Save(stream,ImageFormat.Png);bytes=stream.ToArray();}
            if(bytes.Length<1||bytes.Length>ImportedIconBytes)return null;
            string hash;
            using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
            string folder=Path.Combine(Path.GetDirectoryName(configPath),"deck-imported-icons");
            lock(importedIconGate){
                if(cancel.IsCancellationRequested||!EnsureImportedIconDirectory(folder))return null;
                string file=Path.Combine(folder,hash+".png");
                if(File.Exists(file)){
                    if(!IsLocalLinkAvailable(file,false))return null;
                    var existing=ReadBoundedIconFile(file);
                    using(var sha=SHA256.Create())if(existing!=null&&BitConverter.ToString(sha.ComputeHash(existing)).Replace("-","").ToLowerInvariant()==hash)return file;
                    return null;
                }
                // Never evict shared referenced artwork. Refuse new unique assets
                // beyond this explicit bound instead of deleting a preset's file.
                var files=Directory.EnumerateFiles(folder,"*.png").Take(ImportedIconFileLimit).ToArray();
                if(files.Length>=ImportedIconFileLimit)return null;
                long bytesOnDisk=0;
                foreach(var path in files){if(!IsLocalLinkAvailable(path,false))return null;bytesOnDisk+=new FileInfo(path).Length;if(bytesOnDisk>128*1024*1024)return null;}
                if(bytesOnDisk+bytes.Length>128*1024*1024)return null;
                string temporary=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
                try{
                    using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){output.Write(bytes,0,bytes.Length);output.Flush(true);}
                    if(cancel.IsCancellationRequested)return null;
                    if(!File.Exists(file))File.Move(temporary,file);
                    return IsLocalLinkAvailable(file,false)?file:null;
                }finally{if(File.Exists(temporary))File.Delete(temporary);}
            }
        }catch{return null;}
    }
}
