using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

partial class Orbit {
    const int DeckArtBudget=32*1024*1024,DeckArtFileLimit=8*1024*1024;
    static readonly StringComparer deckArtComparer=StringComparer.OrdinalIgnoreCase;
    sealed class DeckArt : IDisposable {
        internal Image Image;
        internal MemoryStream Source;
        internal int[] Delays;
        internal int Frame,Cost;
        internal long Next,LastUse;
        internal DeckArtStamp Stamp;
        internal bool IsMoving {get{return Delays!=null;}}
        internal void ResetClock(long now){Next=IsMoving?now+Delays[Frame]:0;}
        internal void Advance(long now){
            int next=(Frame+1)%Delays.Length;
            Image.SelectActiveFrame(FrameDimension.Time,next);
            Frame=next;ResetClock(now);
        }
        public void Dispose(){
            if(Image!=null){Image.Dispose();Image=null;}
            if(Source!=null){Source.Dispose();Source=null;}
            Delays=null;
        }
    }
    struct DeckArtStamp : IEquatable<DeckArtStamp> {
        internal long Length,LastWrite;
        public bool Equals(DeckArtStamp other){return Length==other.Length&&LastWrite==other.LastWrite;}
    }
    sealed class DeckArtRequest {
        internal readonly string[] Files;
        internal readonly Dictionary<string,DeckArtStamp> Known;
        internal readonly int Budget;
        internal DeckArtRequest(string[] files,Dictionary<string,DeckArtStamp> known,int budget){
            Files=files;Known=known;Budget=budget;
        }
    }
    sealed class DeckArtBatch : IDisposable {
        internal readonly DeckArtRequest Request;
        internal readonly Dictionary<string,DeckArt> Entries=new Dictionary<string,DeckArt>(deckArtComparer);
        internal readonly HashSet<string> Stale=new HashSet<string>(deckArtComparer);
        internal bool ReloadChanged;
        internal DeckArtBatch(DeckArtRequest request){Request=request;}
        public void Dispose(){foreach(var item in Entries.Values)item.Dispose();Entries.Clear();}
    }
    readonly object deckMediaGate=new object();
    readonly Stopwatch deckMediaClock=Stopwatch.StartNew();
    readonly Dictionary<string,DeckArt> deckArtCache=new Dictionary<string,DeckArt>(deckArtComparer);
    HashSet<string> deckArtActive=new HashSet<string>(deckArtComparer);
    DeckArtRequest requestedMedia;
    DeckArtBatch pendingMedia;
    bool loadingMedia,deckMediaDirty=true;
    int deckMediaBank=-1,deckArtCost;
    long deckArtUse;
    System.Windows.Forms.Timer deckAnimationTimer;

    static bool TryDeckArtStamp(string file,out DeckArtStamp stamp){
        stamp=new DeckArtStamp();
        try{
            if(!BackupIconPath(file)||!IsLocalLinkAvailable(file,false))return false;
            var root=Path.GetPathRoot(file);
            if(string.IsNullOrEmpty(root)||root.Length!=3||new DriveInfo(root).DriveType==DriveType.Network)return false;
            var info=new FileInfo(file);
            if(!info.Exists||info.Length<=0||info.Length>DeckArtFileLimit)return false;
            stamp=new DeckArtStamp{Length=info.Length,LastWrite=info.LastWriteTimeUtc.Ticks};
            return true;
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
         catch(NotSupportedException){}catch(System.Security.SecurityException){}
        return false;
    }

    static int[] GifDelays(Image image,int count){
        var delays=Enumerable.Repeat(100,count).ToArray();
        try{
            var item=image.GetPropertyItem(0x5100);
            if(item==null||item.Value==null)return delays;
            for(int i=0;i<count&&i<item.Value.Length/4;i++){
                uint duration=BitConverter.ToUInt32(item.Value,i*4);
                delays[i]=duration==0?100:(int)Math.Max(25,Math.Min(10000,10L*duration));
            }
        }catch(ArgumentException){}catch(ExternalException){}
        return delays;
    }

    static Image StaticDeckArt(Image image){
        int width=image.Width,height=image.Height;
        double scale=Math.Min(1,320.0/Math.Max(width,height));
        var bmp=new Bitmap(Math.Max(1,(int)Math.Round(width*scale)),Math.Max(1,(int)Math.Round(height*scale)),PixelFormat.Format32bppPArgb);
        try{
            using(var graphics=Graphics.FromImage(bmp)){
                graphics.CompositingMode=CompositingMode.SourceCopy;
                graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(image,new Rectangle(0,0,bmp.Width,bmp.Height));
            }
            return bmp;
        }catch{bmp.Dispose();throw;}
    }

    static DeckArt ReadDeckArt(string file,int budget,bool animate=true){
        Image image=null;
        MemoryStream source=null;
        try{
            if(budget<=0||!BackupIconPath(file)||!IsLocalLinkAvailable(file,false))return null;
            var root=Path.GetPathRoot(file);
            if(string.IsNullOrEmpty(root)||root.Length!=3||new DriveInfo(root).DriveType==DriveType.Network)return null;
            byte[] bytes;
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                long length=stream.Length;
                if(length<1||length>DeckArtFileLimit)return null;
                bytes=new byte[(int)length];
                for(int at=0;at<bytes.Length;){
                    int n=stream.Read(bytes,at,bytes.Length-at);
                    if(n==0)return null;
                    at+=n;
                }
            }
            source=new MemoryStream(bytes,false);
            image=Image.FromStream(source,false,false);
            int width=image.Width,height=image.Height;
            if(width<1||height<1||width>2048||height>2048)return null;
            if(animate&&image.RawFormat.Guid==ImageFormat.Gif.Guid&&image.FrameDimensionsList.Contains(FrameDimension.Time.Guid)){
                int frames=image.GetFrameCount(FrameDimension.Time);
                long cost=bytes.Length+(long)width*height*4*frames;
                if(frames>1&&frames<=120&&width<=384&&height<=384&&cost<=Math.Min(budget,12*1024*1024)){
                    var result=new DeckArt{Image=image,Source=source,Delays=GifDelays(image,frames),Cost=(int)cost};
                    image=null;source=null;return result;
                }
            }
            var preview=StaticDeckArt(image);
            int staticCost=preview.Width*preview.Height*4;
            if(staticCost>budget){preview.Dispose();return null;}
            return new DeckArt{Image=preview,Cost=staticCost};
        }catch(IOException){return null;}
        catch(UnauthorizedAccessException){return null;}
        catch(System.Security.SecurityException){return null;}
        catch(ArgumentException){return null;}
        catch(NotSupportedException){return null;}
        catch(ExternalException){return null;}
        catch(OutOfMemoryException){return null;}
        finally{if(image!=null)image.Dispose();if(source!=null)source.Dispose();}
    }

    void InvalidateDeckMedia(){deckMediaDirty=true;}

    void QueueDeckMedia(DeckArtRequest request){
        lock(deckMediaGate){
            requestedMedia=request;
            if(pendingMedia!=null){pendingMedia.Dispose();pendingMedia=null;}
            if(request==null||request.Files.Length==0||loadingMedia)return;
            loadingMedia=true;
            ThreadPool.QueueUserWorkItem(_=>LoadDeckMedia());
        }
    }

    void LoadDeckMedia(){
        for(;;){
            DeckArtRequest request;
            lock(deckMediaGate){request=requestedMedia;}
            bool posted=false,done=false;
            using(var provisional=new DeckArtBatch(request)){
                int left=request==null?0:request.Budget;
                if(request!=null)foreach(string key in request.Files){
                    lock(deckMediaGate){if(closing||request!=requestedMedia)break;}
                    string path=key.Substring(1);
                    DeckArtStamp seen,known;
                    bool exists=TryDeckArtStamp(path,out seen);
                    if(request.Known.TryGetValue(key,out known)){
                        if(!exists||!known.Equals(seen)){
                            // Discard the old entry on the UI thread before
                            // reserving capacity for its replacement.
                            provisional.Stale.Add(key);
                            provisional.ReloadChanged|=exists;
                        }
                        continue;
                    }
                    if(!exists||left<=0)continue;
                    var art=ReadDeckArt(path,left,key[0]=='A');
                    if(art==null)continue;
                    DeckArtStamp after;
                    if(!TryDeckArtStamp(path,out after)||!seen.Equals(after)){art.Dispose();continue;}
                    art.Stamp=seen;
                    provisional.Entries.Add(key,art);left-=art.Cost;
                }
                lock(deckMediaGate){
                    if(closing||requestedMedia==request){
                        if(!closing&&request!=null){
                            pendingMedia=new DeckArtBatch(request){ReloadChanged=provisional.ReloadChanged};
                            foreach(var item in provisional.Entries)pendingMedia.Entries.Add(item.Key,item.Value);
                            pendingMedia.Stale.UnionWith(provisional.Stale);
                            provisional.Entries.Clear();posted=true;
                        }
                        loadingMedia=false;
                        done=true;
                    }
                }
            }
            if(posted)try{
                BeginInvoke((Action)(()=>RefreshDeckMedia(DeckMediaShown())));
            }catch(InvalidOperationException){}
            if(done)return;
        }
    }

    bool DeckMediaShown(){
        return RenderingVisible&&deck&&(spoonerReturn==null||!spoonerReturn.IsPresented);
    }

    void EvictDeckArt(string key){
        DeckArt art;
        if(!deckArtCache.TryGetValue(key,out art))return;
        deckArtCache.Remove(key);
        deckArtCost-=art.Cost;
        art.Dispose();
    }

    static int ExpectedDeckArtBudget(string key){
        // A .gif can need animated storage. Other formats get the maximum
        // decoded thumbnail size; a renamed image may fall back to a still.
        return key[0]=='A'&&key.EndsWith(".gif",StringComparison.OrdinalIgnoreCase)?12*1024*1024:320*320*4;
    }

    void RequestDeckArt(string[] keys){
        var known=new Dictionary<string,DeckArtStamp>(deckArtComparer);
        int reserve=0;
        foreach(var key in keys){
            DeckArt art;
            if(deckArtCache.TryGetValue(key,out art)){
                art.LastUse=++deckArtUse;
                known.Add(key,art.Stamp);
            }else reserve=Math.Min(DeckArtBudget,reserve+ExpectedDeckArtBudget(key));
        }
        // Protect the active page, then make just enough room using the
        // least-recently used off-page entries. The one pending request can
        // never retain more than the reserved portion of the same budget.
        if(deckArtCost+reserve>DeckArtBudget){
            foreach(var cold in deckArtCache.Where(p=>!deckArtActive.Contains(p.Key))
                .OrderBy(p=>p.Value.LastUse).Select(p=>p.Key).ToArray()){
                if(deckArtCost+reserve<=DeckArtBudget)break;
                EvictDeckArt(cold);
            }
        }
        QueueDeckMedia(new DeckArtRequest(keys,known,Math.Min(reserve,DeckArtBudget-deckArtCost)));
    }

    void InvalidateDeckArtwork(HashSet<string> changed){
        if(changed.Count==0)return;
        for(int i=0;i<DeckPageSize;i++)
            if(changed.Contains(DeckArtKey(tiles[bank*DeckPageSize+i])))Invalidate(Cell(i));
    }

    void RefreshDeckMedia(bool visible){
        if(closing)return;
        DeckArtBatch next;
        DeckArtRequest request;
        lock(deckMediaGate){next=pendingMedia;pendingMedia=null;request=requestedMedia;}
        bool retry=false;
        if(next!=null)using(next){
            if(next.Request==request){
                foreach(var key in next.Stale)EvictDeckArt(key);
                foreach(var p in next.Entries){
                    p.Value.LastUse=++deckArtUse;
                    p.Value.ResetClock(deckMediaClock.ElapsedMilliseconds);
                    deckArtCache.Add(p.Key,p.Value);
                    deckArtCost+=p.Value.Cost;
                }
                var changed=next.Stale;
                changed.UnionWith(next.Entries.Keys);
                next.Entries.Clear();
                if(visible&&bank==deckMediaBank)InvalidateDeckArtwork(changed);
                retry=next.ReloadChanged;
            }
        }
        if(!visible){
            if(deckMediaBank>=0){deckMediaBank=-1;deckArtActive.Clear();QueueDeckMedia(null);}
            SetDeckAnimation(false);
            return;
        }
        if(deckMediaBank!=bank||deckMediaDirty||retry){
            if(deckMediaBank!=bank)SetDeckAnimation(false);
            deckMediaBank=bank;deckMediaDirty=false;
            var icons=tiles.Skip(bank*DeckPageSize).Take(DeckPageSize)
                .Where(t=>{int action=Array.IndexOf(actions,t.kind);
                    return !string.IsNullOrEmpty(t.icon)&&((action>=0&&action<11)||t.kind==SpoonerAction||IsDeckPageNavigation(t.kind));})
                .Select(DeckArtKey).Distinct(deckArtComparer).ToArray();
            deckArtActive=new HashSet<string>(icons,deckArtComparer);
            RequestDeckArt(icons);
        }
        SetDeckAnimation(orbitModalDepth==0);
        if(next!=null&&deckAnimationTimer!=null&&deckAnimationTimer.Enabled)
            ScheduleDeckAnimation(deckMediaClock.ElapsedMilliseconds);
    }
    static string DeckArtKey(Tile tile){return (tile.animateGif?"A":"S")+tile.icon;}
    Image FindDeckArt(Tile tile){
        DeckArt item;
        return deckArtCache.TryGetValue(DeckArtKey(tile),out item)?item.Image:null;
    }

    void SetDeckAnimation(bool enabled){
        if(!enabled||!deckArtActive.Any(key=>deckArtCache.ContainsKey(key)&&deckArtCache[key].IsMoving)){
            if(deckAnimationTimer!=null)deckAnimationTimer.Stop();
            return;
        }
        if(deckAnimationTimer==null){
            deckAnimationTimer=new System.Windows.Forms.Timer();
            deckAnimationTimer.Tick+=(s,e)=>AdvanceDeckAnimation();
        }
        if(!deckAnimationTimer.Enabled){
            long now=deckMediaClock.ElapsedMilliseconds;
            foreach(var key in deckArtActive){
                DeckArt a;
                if(deckArtCache.TryGetValue(key,out a))a.ResetClock(now);
            }
            ScheduleDeckAnimation(now);
        }
    }

    void ScheduleDeckAnimation(long now){
        long next=long.MaxValue;
        foreach(var key in deckArtActive){
            DeckArt art;
            if(deckArtCache.TryGetValue(key,out art)&&art.IsMoving)next=Math.Min(next,art.Next);
        }
        if(next==long.MaxValue){deckAnimationTimer.Stop();return;}
        int interval=(int)Math.Max(25,Math.Min(10000,next-now));
        if(deckAnimationTimer.Interval!=interval)deckAnimationTimer.Interval=interval;
        deckAnimationTimer.Start();
    }

    void AdvanceDeckAnimation(){
        if(closing||!DeckMediaShown()||orbitModalDepth!=0||deckMediaBank!=bank){
            SetDeckAnimation(false);
            return;
        }
        long now=deckMediaClock.ElapsedMilliseconds;
        foreach(var key in deckArtActive){
            DeckArt art;
            if(!deckArtCache.TryGetValue(key,out art)||!art.IsMoving||art.Next>now)continue;
            if(art.Next==0){art.ResetClock(now);continue;}
            try{art.Advance(now);}
            catch(ArgumentException){art.Delays=null;}
            catch(ExternalException){art.Delays=null;}
            for(int i=0;i<DeckPageSize;i++)
                if(deckArtComparer.Equals(DeckArtKey(tiles[bank*DeckPageSize+i]),key))Invalidate(Cell(i));
        }
        ScheduleDeckAnimation(now);
    }

    void DisposeDeckMedia(){
        QueueDeckMedia(null);
        deckArtActive.Clear();
        foreach(var art in deckArtCache.Values)art.Dispose();
        deckArtCache.Clear();deckArtCost=0;
        if(deckAnimationTimer!=null){deckAnimationTimer.Dispose();deckAnimationTimer=null;}
    }
}
