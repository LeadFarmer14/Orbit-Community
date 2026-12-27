using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;

static class OrbitImportedIconSmoke {
    [STAThread] static void Main(string[] args){Orbit.CheckImportedIcons(args.Length>0&&args[0]=="--installed-discord");}
}
partial class Orbit {
    static void RequireIcon(bool passed,string name){if(!passed)throw new Exception("Imported icons: "+name);}
    static void SyntheticIconShortcut(string shortcut,string target,string icon,string arguments){
        object com=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
        try{
            var link=(DeckShellLink)com;
            RequireIcon(link.SetPath(target)>=0,"set synthetic target");
            if(icon!=null)RequireIcon(link.SetIconLocation(icon,0)>=0,"set synthetic icon");
            if(arguments!=null)RequireIcon(link.SetArguments(arguments)>=0,"set synthetic arguments");
            ((IPersistFile)com).Save(shortcut,true);
        }finally{Marshal.FinalReleaseComObject(com);}
    }
    internal static void CheckImportedIcons(bool installedDiscord=false){
        string root=Path.Combine(Path.GetTempPath(),"orbit-icon-smoke-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try{
            var configPath=Path.Combine(root,"deck-pages-v5.txt");
            string source=Path.Combine(root,"Sample.png");
            using(var art=new Bitmap(256,256)){using(var g=Graphics.FromImage(art))g.Clear(Color.CornflowerBlue);art.Save(source,ImageFormat.Png);}
            string exe=Assembly.GetExecutingAssembly().Location;
            string shortcut=Path.Combine(root,"Demo.lnk");
            SyntheticIconShortcut(shortcut,exe,source,null);
            using(var art=ImportDeckApplicationBitmap(shortcut,CancellationToken.None)){
                RequireIcon(art!=null&&art.Width==256&&art.Height==256&&art.GetPixel(127,127).ToArgb()==Color.CornflowerBlue.ToArgb(),"exact shortcut image");
                string stored=StoreImportedIcon(configPath,art,CancellationToken.None);
                RequireIcon(stored!=null&&File.Exists(stored)&&stored==StoreImportedIcon(configPath,art,CancellationToken.None),"immutable managed dedupe");
                File.Delete(source);
                RequireIcon(File.Exists(stored),"source removal retains imported snapshot");
                using(var retained=Image.FromFile(stored))RequireIcon(retained.Width==256,"retained image readable");
            }
            using(var art=ImportDeckApplicationBitmap(exe,CancellationToken.None))RequireIcon(art!=null,"PE resource extraction");
            RequireIcon(ImportDeckApplicationBitmap(Path.Combine(root,"missing.exe"),CancellationToken.None)==null,"missing app fallback");
            RequireIcon(ImportDeckApplicationBitmap(@"\\invalid\app.exe",CancellationToken.None)==null,"network path denied");
            var update=Path.Combine(root,"Update.exe");var app=Path.Combine(root,"app-1.2.3");Directory.CreateDirectory(app);
            File.Copy(exe,update);File.Copy(exe,Path.Combine(app,"Sample.exe"));
            string squirrel=Path.Combine(root,"Squirrel.lnk");
            SyntheticIconShortcut(squirrel,update,null,"--processStart Sample.exe");
            RequireIcon(DeckAppIconLocations(squirrel).Any(x=>x.File==Path.Combine(app,"Sample.exe")),"Squirrel process target");
            var cancellation=new CancellationTokenSource();cancellation.Cancel();
            RequireIcon(ImportDeckApplicationBitmap(exe,cancellation.Token)==null,"canceled request");
            var ico=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","assets","orbit.ico");
            if(File.Exists(ico)){
                var bytes=File.ReadAllBytes(ico);
                using(var art=ReadImportedIco(bytes)){
                    int largest=0;
                    for(int i=0;i<BitConverter.ToUInt16(bytes,4);i++)largest=Math.Max(largest,bytes[6+i*16]==0?256:bytes[6+i*16]);
                    RequireIcon(art!=null&&art.Width==largest,"largest ICO frame");
                }
            }
            foreach(string ip in new[]{"127.0.0.1","169.254.169.254","192.168.1.2","10.0.0.1","172.16.0.1","100.64.0.1","::1","fd00::1","::ffff:10.1.2.3","2001:db8::1"})
                RequireIcon(!PublicWebsiteIconAddress(IPAddress.Parse(ip)),"private/special address denied");
            RequireIcon(PublicWebsiteIconAddress(IPAddress.Parse("1.1.1.1"))&&PublicWebsiteIconAddress(IPAddress.Parse("2606:4700:4700::1111")),"public addresses");
            var links=WebsiteIconLinks("<link rel='icon' href='/good.png?session=secret'><link rel=icon href='http://127.0.0.1/a.png'><link rel='icon' href='https://elsewhere.example/no.png'><link rel=icon href='javascript:void(0)'><link rel=icon href='/bad.svg'>",new Uri("https://example.com/"));
            RequireIcon(links.Length==2&&links[0].AbsoluteUri=="https://example.com/good.png"&&links[1].AbsolutePath=="/favicon.ico","same origin and no query");
            // In-process loopback fixture. Automatic requests cannot contact it.
            byte[] png;using(var img=new Bitmap(64,64)){using(var stream=new MemoryStream()){img.Save(stream,ImageFormat.Png);png=stream.ToArray();}}
            var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;
            string url="http://127.0.0.1:"+port+"/private?token=secret";
            RequireIcon(ImportDeckWebsiteBitmap(url,false,CancellationToken.None)==null&&!listener.Pending(),"automatic local fetch blocked");
            Exception fixtureError=null;int requests=0;
            var server=new Thread(()=>{
                try{
                    for(int i=0;i<2;i++){
                        using(var connection=listener.AcceptTcpClient())
                        using(var stream=connection.GetStream()){
                            stream.ReadTimeout=4000;
                            byte[] body;string type,first;
                            // Do not dispose StreamReader before writing.
                            var reader=new StreamReader(stream,Encoding.ASCII);
                            first=reader.ReadLine();string line;
                            do{line=reader.ReadLine();}while(!string.IsNullOrEmpty(line));
                            if(first=="GET / HTTP/1.1"){body=Encoding.UTF8.GetBytes("<html><link rel='icon' href='/icon.png?secret=x'></html>");type="text/html";}
                            else if(first=="GET /icon.png HTTP/1.1"){body=png;type="image/png";}
                            else throw new InvalidDataException("Unexpected request path");
                            byte[] header=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: "+type+"\r\nContent-Length: "+body.Length+"\r\nConnection: close\r\n\r\n");
                            stream.Write(header,0,header.Length);stream.Write(body,0,body.Length);requests++;
                        }
                    }
                }catch(Exception error){fixtureError=error;}
            });server.IsBackground=true;server.Start();
            try{using(var result=ImportDeckWebsiteBitmap(url,true,CancellationToken.None))RequireIcon(result!=null&&result.Width==64,"explicit local site icon");}
            finally{listener.Stop();server.Join(2000);}
            RequireIcon(fixtureError==null&&requests==2,"direct root and icon only");
            CheckWebsiteIconDeadline();
            if(installedDiscord){
                var link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Discord Inc","Discord.lnk");
                RequireIcon(File.Exists(link),"real installed Discord shortcut");
                using(var art=ImportDeckApplicationBitmap(link,CancellationToken.None))RequireIcon(art!=null&&art.Width>=128,"real Discord high-resolution extraction");
                Console.WriteLine("Installed Discord icon extracted at high resolution, without launch.");
            }
            Console.WriteLine("App extraction, largest ICO, shortcut, Squirrel, managed retention, cancellation, private address and direct website fixture passed.");
        }finally{Directory.Delete(root,true);}
    }

    static void CheckWebsiteIconDeadline(){
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        var stop=new ManualResetEvent(false);var accepted=new ManualResetEvent(false);
        var server=new Thread(()=>{
            try{for(int i=0;i<2;i++)using(var connection=listener.AcceptTcpClient()){accepted.Set();stop.WaitOne(11000);stop.Reset();}}
            catch(SocketException){}catch(ObjectDisposedException){}
        });server.IsBackground=true;server.Start();
        string url="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/";
        try{
            var elapsed=System.Diagnostics.Stopwatch.StartNew();
            using(var canceled=new CancellationTokenSource()){
                var cancel=new Thread(()=>{accepted.WaitOne(3500);Thread.Sleep(100);canceled.Cancel();});cancel.IsBackground=true;cancel.Start();
                RequireIcon(ImportDeckWebsiteBitmap(url,true,canceled.Token)==null&&elapsed.ElapsedMilliseconds<2500,"cancellation interrupts slow network read");cancel.Join(2000);
            }
            stop.Set();elapsed.Restart();
            RequireIcon(ImportDeckWebsiteBitmap(url,true,CancellationToken.None)==null&&elapsed.ElapsedMilliseconds>=6000&&elapsed.ElapsedMilliseconds<10500,"slow website total deadline");
        }finally{stop.Set();listener.Stop();server.Join(2000);if(!server.IsAlive){stop.Dispose();accepted.Dispose();}}
    }}
