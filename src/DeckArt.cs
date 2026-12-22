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
        internal long Next;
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
    sealed class DeckArtRequest {
        internal readonly string[] Files;
        internal DeckArtRequest(string[] files){Files=files;}
    }
    sealed class DeckArtBatch : IDisposable {
        internal readonly DeckArtRequest Request;
        internal readonly Dictionary<string,DeckArt> Entries=new Dictionary<string,DeckArt>(deckArtComparer);
        internal DeckArtBatch(DeckArtRequest request){Request=request;}
        public void Dispose(){foreach(var item in Entries.Values)item.Dispose();Entries.Clear();}
    }
    readonly object deckMediaGate=new object();
    readonly Stopwatch deckMediaClock=Stopwatch.StartNew();
    DeckArtRequest requestedMedia;
    DeckArtBatch pendingMedia,visibleMedia;
    bool loadingMedia,deckMediaDirty=true;
    int deckMediaBank=-1;
    System.Windows.Forms.Timer deckAnimationTimer;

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
            if(budget<=0||string.IsNullOrEmpty(file)||!Path.IsPathRooted(file))return null;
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
            using(var provisional=new DeckArtBatch(request)){
                int left=DeckArtBudget;
                if(request!=null)foreach(string file in request.Files){
                    lock(deckMediaGate){if(closing||request!=requestedMedia)break;}
                    var art=ReadDeckArt(file.Substring(1),left,file[0]=='A');
                    if(art!=null){provisional.Entries.Add(file,art);left-=art.Cost;}
                }
                lock(deckMediaGate){
                    if(closing||requestedMedia==request){
                        if(!closing&&request!=null){
                            pendingMedia=new DeckArtBatch(request);
                            foreach(var item in provisional.Entries)pendingMedia.Entries.Add(item.Key,item.Value);
                            provisional.Entries.Clear();
                        }
                        loadingMedia=false;
                        return;
                    }
                }
            }
        }
    }

    void RefreshDeckMedia(bool visible){
        if(!visible){
            if(deckMediaBank>=0){deckMediaBank=-1;QueueDeckMedia(null);ClearVisibleDeckMedia();}
            return;
        }
        if(deckMediaBank!=bank||deckMediaDirty){
            deckMediaBank=bank;deckMediaDirty=false;
            var icons=tiles.Skip(bank*DeckPageSize).Take(DeckPageSize)
                .Where(t=>{int action=Array.IndexOf(actions,t.kind);
                    return !string.IsNullOrEmpty(t.icon)&&((action>=0&&action<11)||t.kind==SpoonerAction);})
                .Select(DeckArtKey).Distinct(deckArtComparer).ToArray();
            DeckArtRequest current;
            lock(deckMediaGate){current=requestedMedia;}
            if(current==null||!new HashSet<string>(current.Files,deckArtComparer).SetEquals(icons)){
                ClearVisibleDeckMedia();
                QueueDeckMedia(new DeckArtRequest(icons));
            }
        }
        DeckArtBatch next;
        lock(deckMediaGate){next=pendingMedia;pendingMedia=null;}
        if(next!=null){
            ClearVisibleDeckMedia();visibleMedia=next;
            Invalidate(new Rectangle(0,HeaderBottom,W,Math.Max(0,H-HeaderBottom-FooterHeight)));
        }
        SetDeckAnimation(orbitModalDepth==0);
    }
    static string DeckArtKey(Tile tile){return (tile.animateGif?"A":"S")+tile.icon;}
    Image FindDeckArt(Tile tile){
        DeckArt item;
        return visibleMedia!=null&&visibleMedia.Entries.TryGetValue(DeckArtKey(tile),out item)?item.Image:null;
    }

    void SetDeckAnimation(bool enabled){
        if(!enabled||visibleMedia==null||!visibleMedia.Entries.Values.Any(a=>a.IsMoving)){
            if(deckAnimationTimer!=null)deckAnimationTimer.Stop();
            return;
        }
        if(deckAnimationTimer==null){
            deckAnimationTimer=new System.Windows.Forms.Timer();
            deckAnimationTimer.Tick+=(s,e)=>AdvanceDeckAnimation();
        }
        if(!deckAnimationTimer.Enabled){
            long now=deckMediaClock.ElapsedMilliseconds;
            foreach(var a in visibleMedia.Entries.Values)a.ResetClock(now);
            ScheduleDeckAnimation(now);
        }
    }

    void ScheduleDeckAnimation(long now){
        long next=long.MaxValue;
        if(visibleMedia!=null)foreach(var art in visibleMedia.Entries.Values)
            if(art.IsMoving)next=Math.Min(next,art.Next);
        if(next==long.MaxValue){deckAnimationTimer.Stop();return;}
        int interval=(int)Math.Max(25,Math.Min(10000,next-now));
        if(deckAnimationTimer.Interval!=interval)deckAnimationTimer.Interval=interval;
        deckAnimationTimer.Start();
    }

    void AdvanceDeckAnimation(){
        if(closing||!deck||!RenderingVisible||orbitModalDepth!=0||deckMediaBank!=bank||visibleMedia==null){
            SetDeckAnimation(false);
            return;
        }
        long now=deckMediaClock.ElapsedMilliseconds;
        foreach(var item in visibleMedia.Entries){
            var art=item.Value;
            if(!art.IsMoving||art.Next>now)continue;
            try{art.Advance(now);}
            catch(ArgumentException){art.Delays=null;}
            catch(ExternalException){art.Delays=null;}
            for(int i=0;i<DeckPageSize;i++)
                if(deckArtComparer.Equals(DeckArtKey(tiles[bank*DeckPageSize+i]),item.Key))Invalidate(Cell(i));
        }
        ScheduleDeckAnimation(now);
    }

    void ClearVisibleDeckMedia(){
        if(deckAnimationTimer!=null)deckAnimationTimer.Stop();
        if(visibleMedia!=null){visibleMedia.Dispose();visibleMedia=null;}
    }
    void DisposeDeckMedia(){
        QueueDeckMedia(null);ClearVisibleDeckMedia();
        if(deckAnimationTimer!=null){deckAnimationTimer.Dispose();deckAnimationTimer=null;}
    }
}
