using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Drawing;
using System.Threading;

static class OrbitUpdateSmoke {
    [STAThread] static int Main(string[] args){
        if(args.Length>=3&&args[0]=="--update-smoke-fixture"){
            var process=Process.GetCurrentProcess();
            using(process)File.WriteAllLines(args[1],new[]{process.Id.ToString(CultureInfo.InvariantCulture),string.Join(" ",args)});
            Thread.Sleep(int.Parse(args[2],CultureInfo.InvariantCulture));
            return 0;
        }
        try{return Orbit.RunUpdateSmoke(args);}
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}

partial class Orbit {
    static void RequireUpdateSmoke(bool okay,string detail){
        if(!okay)throw new InvalidOperationException(detail);
    }

    static ReleaseReply SmokeRelease(string tag,bool beta,bool downloadable=true){
        return new ReleaseReply{Tag=tag,Prerelease=beta,Assets=new[]{
            new ReleaseAsset{Name=OrbitZip,State="uploaded",Size=16384,
                Digest=downloadable?"sha256:"+new string('c',64):null,
                Url=OrbitRepo+"download/"+tag+"/"+OrbitZip}
        }};
    }

    internal static int RunUpdateSmoke(string[] args){
        // Reproduce the legacy process default seen in Framework-compiled builds.
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls;
        var request=OrbitRequest(new Uri(OrbitBetaApi),6000);
        RequireUpdateSmoke(ServicePointManager.SecurityProtocol==SecurityProtocolType.Tls12&&request.RequestUri.Scheme=="https",
            "The updater did not select TLS 1.2 before creating its HTTPS request.");
        var installedBeta=ReadOrbitBuild("v0.2.1-beta.1");
        var installedStable=ReadOrbitBuild("v0.2.1");
        var list=new[]{
            SmokeRelease("v0.2.1-beta.2",true),
            SmokeRelease("v0.3.9-beta.1",true,false),
            SmokeRelease("v0.2.1",false),
            SmokeRelease("v0.2.2-beta.10",true),
            SmokeRelease("v0.2.2-beta.3",true),
            SmokeRelease("v0.2.0",false)
        };
        var badUrl=SmokeRelease("v0.4.0-beta.1",true);
        badUrl.Assets[0].Url="https://www.example.com/"+OrbitZip;
        var draft=SmokeRelease("v0.3.2-beta.1",true);draft.Draft=true;
        var notUploaded=SmokeRelease("v0.3.5-beta.1",true);notUploaded.Assets[0].State="new";
        var wrongChannel=SmokeRelease("v0.4.0-beta.1",false);
        var selected=SelectOrbitRelease(new[]{draft,badUrl,notUploaded,wrongChannel,list[1],list[4],list[2],list[0],list[3]},installedBeta);
        RequireUpdateSmoke(selected!=null&&selected.Tag=="v0.2.2-beta.10","Beta ranking or verified asset filtering failed.");
        selected=SelectOrbitRelease(new[]{list[0],list[2]},installedBeta);
        RequireUpdateSmoke(selected!=null&&selected.Tag=="v0.2.1","Stable did not supersede a same-version beta.");
        RequireUpdateSmoke(SelectOrbitRelease(list,installedStable)==null,"A stable installation opted into beta or downgraded.");
        RequireUpdateSmoke(SelectOrbitRelease(new[]{list[0]},installedBeta).Tag=="v0.2.1-beta.2","Same-version beta revision was ignored.");
        RequireUpdateSmoke(ParseOrbitRelease(list[5],installedBeta)==null,"A downgrade was offered.");
        RequireUpdateSmoke(ParseOrbitRelease(SmokeRelease("v0.2.2-beta.0",true),installedBeta)==null,"An invalid beta tag was offered.");
        RequireUpdateSmoke(OrbitReopenArgs(2,true,DeckPageLimit-1)=="--display 2 --fullscreen --orbit-resume-deck "+(DeckPageLimit-1)+" ",
            "Updater lost the expanded Deck page or display arguments.");

        var visibleVersion=ReadOrbitBuild("v0.4.2-beta");
        var matching=SmokeRelease("v0.4.2-beta",true);
        var newer=SmokeRelease("v0.4.3-beta",true);
        RequireUpdateSmoke(OrbitVersionLabel(visibleVersion)=="v0.4.2-beta"&&
            EvaluateOrbitChannel(new[]{matching},visibleVersion).State==OrbitVersionState.Current,
            "Green current must require matching official release metadata.");
        RequireUpdateSmoke(EvaluateOrbitChannel(new[]{matching,newer},visibleVersion).State==OrbitVersionState.Outdated&&
            EvaluateOrbitChannel(new[]{matching,newer},visibleVersion).Offer.Tag=="v0.4.3-beta",
            "Outdated did not identify the actual verified newer download.");
        RequireUpdateSmoke(EvaluateOrbitChannel(new[]{SmokeRelease("v0.4.3-beta",true,false),matching},visibleVersion).State==
            OrbitVersionState.Unavailable&&EvaluateOrbitChannel(null,visibleVersion).State==OrbitVersionState.Unavailable,
            "A missing response or unpublished package appeared current.");
        RequireUpdateSmoke(EvaluateOrbitChannel(new[]{SmokeRelease("v0.4.1-beta",true)},visibleVersion).State==
            OrbitVersionState.Ahead&&EvaluateOrbitChannel(new[]{matching},ReadOrbitBuild("v0.4.2")).State==OrbitVersionState.Unavailable,
            "Local ahead or unavailable stable channel mislabeled.");

        var previousStable=ReadOrbitBuild("v0.7.5");
        var stableOffer=EvaluateOrbitChannel(new[]{SmokeRelease("v0.7.6",false),SmokeRelease("v0.7.7-beta",true)},previousStable);
        RequireUpdateSmoke(stableOffer.State==OrbitVersionState.Outdated&&stableOffer.Offer.Tag=="v0.7.6",
            "Published stable v0.7.5 must offer v0.7.6 stable, never a newer beta.");
        RequireUpdateSmoke(SelectOrbitRelease(new[]{SmokeRelease("v0.7.6-beta",true)},previousStable)==null,
            "The v0.7.5 stable channel must not silently opt into a beta.");
        CheckOrbitAutomaticPoll();

        var previousPublic=ReadOrbitBuild("v0.2.1-beta.5");
        var transition=ParseOrbitRelease(SmokeRelease("v0.3.0-beta.1",true),previousPublic);
        RequireUpdateSmoke(transition!=null&&transition.Digest!=null&&transition.Build.Version.Equals(new Version(0,3,0,0)),
            "The beta.5 transition release must remain compatible.");
        var nextBare=ParseOrbitRelease(SmokeRelease("v0.4.0-beta",true),ReadOrbitBuild("v0.3.0-beta.1"));
        RequireUpdateSmoke(nextBare!=null&&nextBare.Build.Beta==1&&nextBare.Build.BareBeta&&nextBare.Build.ChannelSuffix=="-beta",
            "A subsequent unnumbered beta must be discoverable.");
        RequireUpdateSmoke(ParseOrbitRelease(SmokeRelease("v0.4.0-beta",true),ReadOrbitBuild("v0.3.0"))==null,
            "Stable received an unnumbered beta.");
        RequireUpdateSmoke(ReadOrbitBuild("v0.4.0-beta").CompareTo(ReadOrbitBuild("v0.4.0-beta.1"))==0&&
            ReadOrbitBuild("v0.4.0-beta").CompareTo(ReadOrbitBuild("v0.4.0-beta.2"))<0&&
            ReadOrbitBuild("v0.4.0-beta").CompareTo(ReadOrbitBuild("v0.4.0"))<0,
            "Bare beta, numbered beta, and stable ordering disagreed.");
        string binary=Path.GetFullPath(args.Length>0?args[0]:@"dist\Orbit.exe");
        RequireUpdateSmoke(OrbitExecutableMatches(binary,installedOrbitBuild),"Built Orbit executable does not carry its expected assembly and release metadata.");
        using(var icon=Icon.ExtractAssociatedIcon(binary))
        using(var bitmap=icon==null?null:icon.ToBitmap()){
            int goldPixels=0;
            if(bitmap!=null)for(int y=0;y<bitmap.Height;y++)for(int x=0;x<bitmap.Width;x++){
                Color pixel=bitmap.GetPixel(x,y);
                if(pixel.A>180&&pixel.R>160&&pixel.G>115&&pixel.B<75)goldPixels++;
            }
            RequireUpdateSmoke(goldPixels>=12,"Orbit.exe does not expose the embedded gold app icon.");
        }
        if(installedOrbitBuild.Beta!=0){
            RequireUpdateSmoke(!OrbitExecutableMatches(binary,new OrbitBuild{Version=orbitVersion,Beta=installedOrbitBuild.Beta+1}),
                "A mismatched beta executable passed the version check.");
            RequireUpdateSmoke(!OrbitExecutableMatches(binary,new OrbitBuild{Version=orbitVersion}),
                "A beta executable passed as a stable release.");
        }
        SmokeReplaceAndReopen();
        Console.WriteLine("Orbit updater: channel ranking, executable metadata, and Windows replace/reopen passed.");
        return 0;
    }

    static void CheckOrbitAutomaticPoll(){
        var startup=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
        var schedule=new OrbitPollSchedule();
        var installed=ReadOrbitBuild("v0.5.0-beta");
        RequireUpdateSmoke(!schedule.Start(startup,false,true,false)&&!schedule.Start(startup,true,false,false),
            "Automatic checks should skip disabled and minimized Orbit.");
        RequireUpdateSmoke(schedule.Start(startup,true,true,false)&&!schedule.Start(startup,true,true,true),
            "Automatic startup did not start, or accepted a concurrent manual check.");
        var old=EvaluateOrbitChannel(new[]{SmokeRelease("v0.5.0-beta",true)},installed);
        old.ETag=OrbitETag("W/\"abcdef\"");
        RequireUpdateSmoke(old.State==OrbitVersionState.Current&&old.ETag=="W/\"abcdef\""&&
            OrbitETag("\"Bad\r\nHeader\"")==null,"Conditional GitHub request metadata was not validated.");
        var request=OrbitRequest(new Uri(OrbitBetaApi),6000);
        request.Headers[HttpRequestHeader.IfNoneMatch]=old.ETag;
        RequireUpdateSmoke(request.Headers[HttpRequestHeader.IfNoneMatch]==old.ETag,
            "The .NET updater did not accept a safe conditional request header.");
        schedule.Complete(startup.AddSeconds(1),true,DateTime.MinValue);
        var due=startup.AddMinutes(5).AddSeconds(1);
        RequireUpdateSmoke(!schedule.Start(due.AddSeconds(-1),true,true,false)&&
            !schedule.Start(due,true,false,false)&&schedule.Start(due,true,true,false),
            "The next scheduled check repeated too soon or failed to resume after restoring.");
        var newRelease=EvaluateOrbitChannel(new[]{SmokeRelease("v0.5.1-beta",true),SmokeRelease("v0.5.0-beta",true)},installed);
        RequireUpdateSmoke(newRelease.State==OrbitVersionState.Outdated&&newRelease.Offer.Tag=="v0.5.1-beta",
            "A new bare beta published while the application stayed open was not offered.");
        schedule.Complete(due,false,DateTime.MinValue);
        RequireUpdateSmoke(schedule.Due==due.AddMinutes(1)&&!schedule.Start(due.AddSeconds(59),true,true,false)&&
            schedule.Start(due.AddMinutes(1),true,true,false),"Transient failure was not delayed before retry.");
        var limitHeaders=new WebHeaderCollection();limitHeaders["Retry-After"]="900";
        var until=OrbitRateLimit((HttpStatusCode)429,limitHeaders,due);
        schedule.Complete(due,false,until);
        schedule.ResetPreference();
        RequireUpdateSmoke(until==due.AddMinutes(15)&&!schedule.Start(until.AddSeconds(-1),true,true,true)&&
            schedule.Start(until,true,true,false),"Rate limits did not also block manual retries and preference toggles.");
        schedule.Complete(until,true,DateTime.MinValue);
        RequireUpdateSmoke(schedule.Start(until.AddSeconds(1),false,true,true),
            "A user should be able to request a one-off check with automatic checks off.");
    }

    static void SmokeReplaceAndReopen(){
        string folder=Path.Combine(Path.GetTempPath(),"Orbit-update-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string working=Path.Combine(folder,"test-stage");
        Directory.CreateDirectory(working);
        string oldMarker=Path.Combine(folder,"old.txt"),newMarker=Path.Combine(folder,"new.txt");
        string target=Path.Combine(folder,"Orbit.exe"),staged=Path.Combine(working,"next.exe");
        Process old=null,newApp=null;
        try{
            string fixture=Assembly.GetExecutingAssembly().Location;
            File.Copy(fixture,target);
            File.Copy(fixture,staged);
            using(var bytes=new FileStream(staged,FileMode.Append,FileAccess.Write,FileShare.None))bytes.WriteByte(0x5A);
            string before=FileSha256(target),after=FileSha256(staged);
            RequireUpdateSmoke(before!=after,"The old and new fixture executables must have distinct hashes.");

            old=StartUpdatedOrbit(target,"--update-smoke-fixture \""+oldMarker+"\" 3000");
            var clock=Stopwatch.StartNew();
            while(!File.Exists(oldMarker)&&!old.HasExited&&clock.ElapsedMilliseconds<5000)Thread.Sleep(25);
            RequireUpdateSmoke(File.Exists(oldMarker)&&!old.HasExited,"The old executable was not running before update.");
            string reopen="--update-smoke-fixture \""+newMarker+"\" 4500 "+OrbitReopenArgs(2,true,DeckPageLimit-1);
            string failure=ApplyOrbitUpdate(working,target,old.Id,after,reopen,"--orbit-clean-update fixture");
            RequireUpdateSmoke(failure==null,failure??"The fixture update failed.");
            RequireUpdateSmoke(old.HasExited,"The helper replaced the app before the old process exited.");
            RequireUpdateSmoke(MatchDigest(target,after)&&MatchDigest(Path.Combine(working,"previous.exe"),before),
                "Windows did not replace the installed executable and preserve the backup.");
            RequireUpdateSmoke(File.Exists(newMarker),"The updated process did not report a live restart.");
            string[] receipt=File.ReadAllLines(newMarker);
            RequireUpdateSmoke(receipt.Length==2&&receipt[1].Contains("--display 2 --fullscreen --orbit-resume-deck "+(DeckPageLimit-1))&&
                receipt[1].Contains("--orbit-clean-update fixture"),"The reopened process did not receive its display, Deck and cleanup arguments.");
            try{newApp=Process.GetProcessById(int.Parse(receipt[0],CultureInfo.InvariantCulture));}catch(ArgumentException){}
        }finally{
            if(old!=null)using(old){if(!old.WaitForExit(5000))old.Kill();}
            if(newApp!=null)using(newApp){if(!newApp.WaitForExit(5000))newApp.Kill();}
            try{Directory.Delete(folder,true);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
