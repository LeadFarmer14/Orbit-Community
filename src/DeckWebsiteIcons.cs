using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

partial class Orbit {
    // A user-selected tile is not a web browser. Only fetch the site's origin and
    // same-origin raster icon, never send login data, cookies, referrers or proxies.
    sealed class WebIconBudget {
        readonly Stopwatch clock=Stopwatch.StartNew();
        internal readonly CancellationToken Cancel;
        internal WebIconBudget(CancellationToken cancel){Cancel=cancel;}
        internal int Left {
            get{Cancel.ThrowIfCancellationRequested();int ms=7600-(int)clock.ElapsedMilliseconds;if(ms<=0)throw new TimeoutException();return ms;}
        }
        internal void Wait(IAsyncResult operation){
            using(var handle=operation.AsyncWaitHandle)
                if(WaitHandle.WaitAny(new[]{handle,Cancel.WaitHandle},Left)!=0)throw new TimeoutException();
        }
    }
    static bool WebsiteIconAddress(Uri u){
        return u!=null&&u.IsAbsoluteUri&&(u.Scheme=="http"||u.Scheme=="https")&&u.UserInfo==""&&u.Host.Length>0&&u.Host.Length<=253;
    }
    static Uri IconOrigin(Uri u){return new UriBuilder(u.Scheme,u.Host,u.Port,"/").Uri;}
    static bool SameIconOrigin(Uri a,Uri b){return a.Scheme==b.Scheme&&a.IdnHost.Equals(b.IdnHost,StringComparison.OrdinalIgnoreCase)&&a.Port==b.Port;}
    static IPAddress UnmapIconIp(IPAddress a){return a.IsIPv4MappedToIPv6?a.MapToIPv4():a;}
    static bool PublicWebsiteIconAddress(IPAddress address){
        var a=UnmapIconIp(address);var b=a.GetAddressBytes();
        if(b.Length==4){
            return b[0]!=0&&b[0]!=10&&b[0]!=127&&b[0]<224&&
                !(b[0]==100&&b[1]>=64&&b[1]<=127)&&!(b[0]==169&&b[1]==254)&&
                !(b[0]==172&&b[1]>=16&&b[1]<=31)&&!(b[0]==192&&(b[1]==168||b[1]==0||b[1]==88&&b[2]==99))&&
                !(b[0]==198&&(b[1]==18||b[1]==19||b[1]==51&&b[2]==100))&&!(b[0]==203&&b[1]==0&&b[2]==113);
        }
        // Global unicast only, excluding documentation, Teredo/6to4 and special use.
        return b.Length==16&&(b[0]&0xe0)==0x20&&!(b[0]==0x20&&b[1]==1&&(b[2]<2||b[2]==0x0d&&b[3]==0xb8))&&
            !(b[0]==0x20&&b[1]==2)&&!(b[0]==0x3f&&b[1]==0xff);
    }
    static bool ExplicitLocalIconIp(IPAddress address){
        var a=UnmapIconIp(address);var b=a.GetAddressBytes();
        return IPAddress.IsLoopback(a)||(b.Length==4&&(b[0]==10||b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==192&&b[1]==168))||
            (b.Length==16&&(b[0]&0xfe)==0xfc);
    }
    static bool LocalIconOrigin(Uri u){
        IPAddress ip;
        return u.IdnHost.Equals("localhost",StringComparison.OrdinalIgnoreCase)||
            IPAddress.TryParse(u.IdnHost.Trim('[',']'),out ip)&&ExplicitLocalIconIp(ip);
    }
    static IPAddress[] IconAddresses(Uri u,Uri start,bool local,WebIconBudget budget){
        IPAddress literal;IPAddress[] addresses;
        if(IPAddress.TryParse(u.IdnHost.Trim('[',']'),out literal))addresses=new[]{literal};
        else {var operation=Dns.BeginGetHostAddresses(u.IdnHost,null,null);budget.Wait(operation);addresses=Dns.EndGetHostAddresses(operation);}
        if(addresses.Length==0||addresses.Length>32)return new IPAddress[0];
        // Connect to the exact vetted address, not a hostname re-resolved later.
        // Mixed public/private DNS results are rejected rather than guessed.
        bool explicitLocal=local&&LocalIconOrigin(start)&&SameIconOrigin(start,u);
        return addresses.All(a=>explicitLocal?ExplicitLocalIconIp(a):PublicWebsiteIconAddress(a))?addresses:new IPAddress[0];
    }
    static string IconLine(Stream stream,WebIconBudget budget,ref int remaining){
        var bytes=new List<byte>();int current;
        do{
            if(--remaining<0)throw new InvalidDataException("Header limit.");
            stream.ReadTimeout=budget.Left;current=stream.ReadByte();
            if(current<0)throw new EndOfStreamException();
            if(current!=10)bytes.Add((byte)current);
        }while(current!=10);
        if(bytes.Count==0||bytes[bytes.Count-1]!=13)throw new InvalidDataException("Invalid HTTP line ending.");
        return Encoding.ASCII.GetString(bytes.Take(bytes.Count-1).ToArray());
    }
    static void CopyIconBytes(Stream input,MemoryStream result,int count,int limit,WebIconBudget budget){
        if(count<0||count>limit-result.Length)throw new InvalidDataException("Body limit.");
        var buffer=new byte[Math.Min(8192,Math.Max(1,count))];
        while(count>0){input.ReadTimeout=budget.Left;int n=input.Read(buffer,0,Math.Min(buffer.Length,count));if(n==0)throw new EndOfStreamException();result.Write(buffer,0,n);count-=n;}
    }
    sealed class IconHttpResult {
        internal Uri Final,Redirect;
        internal byte[] Bytes;
        internal string ContentType;
    }
    static IconHttpResult RequestIconAddress(Uri u,IPAddress address,int limit,WebIconBudget budget){
        using(var client=new TcpClient(address.AddressFamily))
        using(budget.Cancel.Register(()=>{try{client.Close();}catch{}})){
            var connecting=client.BeginConnect(address,u.Port,null,null);
            budget.Wait(connecting);client.EndConnect(connecting);
            using(var network=client.GetStream()){
                Stream stream=network;SslStream tls=null;
                try{
                    if(u.Scheme=="https"){
                        tls=new SslStream(network,false);
                        var connectingTls=tls.BeginAuthenticateAsClient(u.IdnHost.Trim('[',']'),null,SslProtocols.Tls12,false,null,null);
                        budget.Wait(connectingTls);tls.EndAuthenticateAsClient(connectingTls);stream=tls;
                    }
                    string host=u.Host+(u.IsDefaultPort?"":":"+u.Port);
                    var request=Encoding.ASCII.GetBytes("GET "+u.PathAndQuery+" HTTP/1.1\r\nHost: "+host+"\r\nConnection: close\r\nAccept: text/html,image/*,*/*;q=0.1\r\nAccept-Encoding: identity\r\nUser-Agent: ORBIT-Deck\r\n\r\n");
                    stream.WriteTimeout=budget.Left;stream.Write(request,0,request.Length);stream.Flush();
                    int lines=16384;
                    string status=IconLine(stream,budget,ref lines);var pieces=status.Split(' ');
                    int code;if(pieces.Length<2||!status.StartsWith("HTTP/1.",StringComparison.Ordinal)||!int.TryParse(pieces[1],out code))return null;
                    var headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);string line;
                    while((line=IconLine(stream,budget,ref lines))!=""){
                        int colon=line.IndexOf(':');if(colon<=0)return null;
                        var name=line.Substring(0,colon);if(headers.ContainsKey(name)){
                            if(name.Equals("Content-Length",StringComparison.OrdinalIgnoreCase)||name.Equals("Transfer-Encoding",StringComparison.OrdinalIgnoreCase)||
                                name.Equals("Location",StringComparison.OrdinalIgnoreCase)||name.Equals("Content-Encoding",StringComparison.OrdinalIgnoreCase))return null;
                        }else headers[name]=line.Substring(colon+1).Trim();
                    }
                    string value;
                    if(code==301||code==302||code==303||code==307||code==308){
                        Uri redirect;
                        if(headers.TryGetValue("Location",out value)&&value.Length<=2048&&Uri.TryCreate(u,value,out redirect)&&WebsiteIconAddress(redirect))
                            return new IconHttpResult{Final=u,Redirect=redirect};
                        return null;
                    }
                    if(code!=200||headers.TryGetValue("Content-Encoding",out value)&&!value.Equals("identity",StringComparison.OrdinalIgnoreCase))return null;
                    var result=new IconHttpResult{Final=u};headers.TryGetValue("Content-Type",out result.ContentType);
                    using(var body=new MemoryStream()){
                        if(headers.TryGetValue("Transfer-Encoding",out value)){
                            if(!value.Equals("chunked",StringComparison.OrdinalIgnoreCase)||headers.ContainsKey("Content-Length"))return null;
                            int chunkLines=16384;
                            for(;;){
                                string chunk=IconLine(stream,budget,ref chunkLines).Split(';')[0].Trim();int count;
                                if(!int.TryParse(chunk,System.Globalization.NumberStyles.AllowHexSpecifier,System.Globalization.CultureInfo.InvariantCulture,out count)||count<0)return null;
                                if(count==0)break;
                                CopyIconBytes(stream,body,count,limit,budget);
                                if(IconLine(stream,budget,ref chunkLines)!="")return null;
                            }
                        }else if(headers.TryGetValue("Content-Length",out value)){
                            int count;if(!int.TryParse(value,out count)||count<0||count>limit)return null;CopyIconBytes(stream,body,count,limit,budget);
                        }else{
                            var buffer=new byte[8192];int n;
                            for(;;){stream.ReadTimeout=budget.Left;n=stream.Read(buffer,0,buffer.Length);if(n==0)break;if(body.Length+n>limit)return null;body.Write(buffer,0,n);}
                        }
                        result.Bytes=body.ToArray();
                    }
                    return result;
                }finally{if(tls!=null)tls.Dispose();}
            }
        }
    }
    static IconHttpResult FetchWebsiteIcon(Uri u,Uri start,bool local,int limit,WebIconBudget budget,bool sameOriginOnly){
        for(int hop=0;hop<=3;hop++){
            if(!WebsiteIconAddress(u)||start.Scheme=="https"&&u.Scheme!="https"||
                (sameOriginOnly||local&&LocalIconOrigin(start))&&!SameIconOrigin(start,u))return null;
            // Do not transmit a query or fragment that may contain session data.
            u=new UriBuilder(u){Query="",Fragment=""}.Uri;
            var addresses=IconAddresses(u,start,local,budget);if(addresses.Length==0)return null;
            IconHttpResult result=null;
            foreach(var address in addresses.Take(4)){
                try{result=RequestIconAddress(u,address,limit,budget);if(result!=null)break;}catch{if(budget.Cancel.IsCancellationRequested)return null;try{int left=budget.Left;}catch{return null;}}
            }
            if(result==null)return null;
            if(result.Redirect==null)return result;
            if(u.Scheme=="https"&&result.Redirect.Scheme!="https")return null;
            u=result.Redirect;
        }
        return null;
    }
    static Uri[] WebsiteIconLinks(string html,Uri page){
        var links=new List<Uri>();
        if(html!=null){
            foreach(Match link in Regex.Matches(html,@"<link\b[^>]{0,2048}>",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(150))){
                var attrs=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                foreach(Match attr in Regex.Matches(link.Value,@"(?<key>[a-zA-Z][a-zA-Z0-9:_-]*)\s*=\s*(?:""(?<v>[^""]*)""|'(?<v>[^']*)'|(?<v>[^\s>]+))",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100)))
                    if(!attrs.ContainsKey(attr.Groups["key"].Value))attrs[attr.Groups["key"].Value]=WebUtility.HtmlDecode(attr.Groups["v"].Value);
                string rel,href,type;Uri candidate;
                if(!attrs.TryGetValue("rel",out rel)||!rel.Split(new[]{' ','\t','\n','\r'},StringSplitOptions.RemoveEmptyEntries).Any(r=>r.Equals("icon",StringComparison.OrdinalIgnoreCase)||r.Equals("apple-touch-icon",StringComparison.OrdinalIgnoreCase))||
                    !attrs.TryGetValue("href",out href)||href.Length>1024||!Uri.TryCreate(page,href,out candidate)||!WebsiteIconAddress(candidate)||!SameIconOrigin(page,candidate))continue;
                if(attrs.TryGetValue("type",out type)&&type.IndexOf("svg",StringComparison.OrdinalIgnoreCase)>=0||candidate.AbsolutePath.EndsWith(".svg",StringComparison.OrdinalIgnoreCase))continue;
                candidate=new UriBuilder(candidate){Query="",Fragment=""}.Uri;
                if(!links.Contains(candidate))links.Add(candidate);
                if(links.Count>=3)break;
            }
        }
        var fallback=new Uri(IconOrigin(page),"favicon.ico");if(!links.Contains(fallback))links.Add(fallback);
        return links.ToArray();
    }
    static Bitmap ImportDeckWebsiteBitmap(string target,bool explicitLocal,CancellationToken cancel){
        try{
            Uri selected;if(!Uri.TryCreate(target,UriKind.Absolute,out selected)||!WebsiteIconAddress(selected))return null;
            var origin=IconOrigin(selected);var budget=new WebIconBudget(cancel);
            bool local=explicitLocal&&LocalIconOrigin(origin);
            if(LocalIconOrigin(origin)&&!local)return null;
            var page=FetchWebsiteIcon(origin,origin,local,192*1024,budget,false);
            Uri resolved=page==null?origin:page.Final;
            string html=page==null||page.Bytes==null?null:Encoding.UTF8.GetString(page.Bytes);
            foreach(var candidate in WebsiteIconLinks(html,resolved)){
                var response=FetchWebsiteIcon(candidate,resolved,local,ImportedIconBytes,budget,true);
                if(response==null||response.Bytes==null)continue;
                // Automatic site icons are static; do not decode animated GIFs from the network.
                if(response.Bytes.Length>=3&&response.Bytes[0]==71&&response.Bytes[1]==73&&response.Bytes[2]==70)continue;
                var bitmap=ReadImportedBytes(response.Bytes);if(bitmap!=null)return bitmap;
            }
        }catch{}
        return null;
    }
}
