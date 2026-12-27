// SPDX-License-Identifier: MPL-2.0
using System.Text.RegularExpressions;
using static Frame.Format;
namespace Frame;

public record MediaBin(string Id,string Name,string? ParentId=null);
public record Camera(string AssetId,int OffsetFrames=0);
public record ChildSequence(string Id,string Name,int Length,List<Clip> Clips,List<Cue> Markers);

public partial class Project
{
    public List<MediaBin> Bins {get;set;}=[];
    public bool UseProxies {get;set;}=true;
    public List<ChildSequence> Nests {get;set;}=[];
    // The normal editor always works on Clips. While inside a child its slot is
    // empty and Parent holds the outer timeline, including in recovery saves.
    public string? EditingNest {get;set;}
    public List<string> NestPath {get;set;}=[];
    public IEnumerable<Clip> AllClips()=>Clips.Concat(Parent??[]).Concat(Nests.SelectMany(n=>n.Clips));
    public IEnumerable<MediaBin> BinPath(string? id)
    {
        var seen=new HashSet<string>();
        while(id!=null){
            Require(seen.Add(id),"A bin cannot contain itself.");
            var bin=Bins.Find(b=>b.Id==id)??throw new ArgumentException("Unknown parent bin.");
            yield return bin;
            id=bin.ParentId;
        }
    }
    public string BinLabel(MediaBin b)=>string.Join(" / ",BinPath(b.Id).Reverse().Select(x=>x.Name));
    public List<Clip>? Parent {get;set;}
    public ChildSequence Nest(string id)=>Nests.FirstOrDefault(n=>n.Id==id)??throw new ArgumentException("Unknown nested sequence.");
    public bool References(string id)=>AllClips()
        .Any(c=>c.Media==id||c.Angles.Any(a=>a.AssetId==id));
    Project Layer(List<Clip> clips)
    {
        var layer=(Project)MemberwiseClone();
        layer.Clips=clips;
        return layer;
    }
    void ValidateLibrary(HashSet<string> ids)
    {
        static bool Named(string s)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=60&&!s.Any(char.IsControl);
        bool Unique(string s)=>Regex.IsMatch(s,@"\A[a-z0-9]{1,32}\z")&&ids.Add(s);
        Require(Bins.Count<=256&&Bins.All(b=>Unique(b.Id)&&Named(b.Name))&&
            Bins.GroupBy(b=>b.ParentId).All(g=>g.DistinctBy(b=>b.Name,StringComparer.OrdinalIgnoreCase).Count()==g.Count()),
            "Choose unique sibling bin names of 1–60 characters.");
        foreach(var b in Bins)Require(BinPath(b.Id).Count()<=16,"Limit bins to 16 levels.");
        Require(Assets.All(a=>(a.BinId==null||Bins.Any(b=>b.Id==a.BinId))&&(a.ProxyPath==null||a.Kind=="video")),"Invalid bin or proxy.");
        Require(Nests.Count<=128&&Nests.All(n=>Unique(n.Id)&&Named(n.Name)&&n.Length>=1&&n.Length<=MaxFrame)
            &&(Parent==null)==(EditingNest==null)&& (EditingNest==null||Nest(EditingNest).Clips.Count==0),"Invalid nested sequence.");
        Require(Clips.Count+(Parent?.Count??0)+Nests.Sum(n=>n.Clips.Count)<=5000,"Maximum 5,000 clips across timelines.");
        var main=Parent??Clips;
        Require((EditingNest!=null||NestPath.Count==0)&&NestPath.Count<8&&NestPath.Distinct().Count()==NestPath.Count&&
            NestPath.All(id=>id!=EditingNest&&Nests.Any(n=>n.Id==id)),"Invalid sequence history.");
        Layer(main).ValidateLayer(ids);
        // Bound the expanded graph, including repeated and currently unplaced children.
        var active=new HashSet<string>();
        var costs=new Dictionary<string,(int Size,int Depth)>();
        (int Size,int Depth) Cost(List<Clip> clips)
        {
            int size=clips.Count,depth=0;
            foreach(var c in clips){
                if(c.NestId is not string id)continue;
                Require(active.Add(id),"Circular sequence reference.");
                Require(active.Count<=8,"Limit nesting to eight levels.");
                if(!costs.TryGetValue(id,out var sub))
                    costs[id]=sub=Cost(id==EditingNest?Clips:Nest(id).Clips);
                active.Remove(id);
                size+=sub.Size;
                depth=Math.Max(depth,1+sub.Depth);
                Require(depth<=8&&size<=20000,"Limit nesting to eight levels and 20,000 expanded clips.");
            }
            return (size,depth);
        }
        Cost(main);
        foreach(var n in Nests){
            var layer=Layer(n.Id==EditingNest?Clips:n.Clips);
            Require(layer.Duration<=n.Length,"Edit exceeds the child duration. Resize the nest first.");
            Require(n.Markers.All(m=>m.Frame>=0&&m.Frame<=MaxFrame&&m.Label.Length<=100),"Invalid markers.");
            layer.ValidateLayer(ids);
            Require(Cost(layer.Clips).Depth<8,"Limit nesting to eight levels.");
        }
    }
    void ValidateInstance(Clip c)
    {
        Require(c.Track[0]=='V'&&c.Media==null&&c.Link==null&&c.Angles.Length==0&&!c.VideoOnly,
            "Nests occupy a video track.");
        Require(c.Speed==1&&Math.Abs(c.In*Fps-Frames(c.In))<.001&&Frames(c.In)+c.Length<=Nest(c.NestId!).Length,
            "Trim inside the child duration at normal speed.");
        Require(c.Opacity==1&&c.Gain==1&&c.Zoom==1&&c.X==0&&c.Y==0&&c.Saturation==1&&c.Brightness==0&&
            c.FadeIn==0&&c.FadeOut==0&&c.Transition=="none"&&c.Keys.Length==0&&c.Effects.Count==0,
            "Open the nest to adjust effects, audio or motion on its clips.");
    }
    public Clip MakeNest(string name,string[] selected,string? track)
    {
        Require(selected.Length>0,"Select clips to nest.");
        var group=selected.Select(Find).ToHashSet();
        foreach(var c in group.ToArray())if(Partner(c) is {} mate)group.Add(mate);
        int start=group.Min(c=>c.Start),len=group.Max(c=>c.End)-start;
        var children=Clips.Where(group.Contains).Select(c=>c with {Start=c.Start-start}).ToList();
        Clips.RemoveAll(group.Contains);
        var nest=new ChildSequence(Id(),name,len,children,[]);
        Nests.Add(nest);
        return PlaceNest(nest,start,track??children.FirstOrDefault(c=>c.Track[0]=='V')?.Track);
    }
    public Clip PlaceNest(ChildSequence n,int? at,string? track)
    {
        track??=DefaultTrack('V');
        var c=new Clip{NestId=n.Id,Start=at??TrackEnd(track),Length=n.Length,Track=track};
        Clips.Add(c);
        return c;
    }
    public void EnterNest(ChildSequence n)
    {
        Require(n.Id!=EditingNest&&!NestPath.Contains(n.Id)&&NestPath.Count<7,"Close the active sequence or its parents before opening this sequence.");
        if(EditingNest!=null){
            NestPath.Add(EditingNest);
            StoreChild();
        }else Parent=Clips;
        EditingNest=n.Id;
        Nests[Nests.IndexOf(n)]=n with {Clips=[],Markers=Markers};
        Clips=n.Clips;Markers=n.Markers;
    }
    void StoreChild()
    {
        var n=Nest(EditingNest??throw new ArgumentException("Already on the main sequence."));
        Nests[Nests.IndexOf(n)]=n with {Clips=Clips,Markers=Markers};
        EditingNest=null;Markers=n.Markers;
    }
    public void LeaveNest()
    {
        StoreChild();
        Clips=Parent!;Parent=null;
        if(NestPath.Count>0){
            string id=NestPath[^1];NestPath.RemoveAt(NestPath.Count-1);
            EnterNest(Nest(id));
        }
    }
    // Intersect the instance's source window with each child. No media is baked.
    IEnumerable<Clip> Contents(Clip instance,bool render)
    {
        int from=Frames(instance.In),to=from+instance.Length;
        var links=new Dictionary<string,string>();
        foreach(var child in Nest(instance.NestId!).Clips){
            if(child.Start>=to||child.End<=from)continue;
            var copy=child with {Id=render?instance.Id+":"+child.Id:Id()};
            if(copy.Start<from){copy.TrimLeft(from,Fps);copy.Transition="none";copy.FadeIn=0;}
            if(copy.End>to){copy.Length=to-copy.Start;copy.FadeOut=0;}
            copy.Start+=instance.Start-from;
            if(copy.Link is {} link){
                if(!links.TryGetValue(link,out var newId))links[link]=newId=Id();
                copy.Link=newId;
            }
            yield return copy;
        }
    }
    public void Unpack(Clip c)
    {
        Require(c.NestId!=null,"Select a nest.");
        Clips.Remove(c);Clips.AddRange(Contents(c,false));
    }
    public Project RenderView(bool master)
    {
        var view=Layer([]);
        view.MinimumDuration=Duration;
        var tracks=new List<string>();
        void Expand(IEnumerable<Clip> clips,string suffix)
        {
            var rows=clips.ToLookup(c=>c.Track);
            foreach(string track in Tracks){
                if(Muted.Contains(track)||!rows.Contains(track))continue;
                tracks.Add(track+suffix);
                foreach(var c in rows[track]){
                    if(c.NestId!=null)Expand(Contents(c,true),":"+c.Id);
                    else view.Clips.Add(suffix==""?c:c with {Track=track+suffix});
                }
            }
        }
        Expand(Clips,"");
        view.Tracks=tracks.ToArray();
        var needed=view.Clips.Select(c=>c.Media).OfType<string>().ToHashSet();
        view.Assets=Assets.Select(a=>!master&&UseProxies&&needed.Contains(a.Id)&&a.ProxyReady?a with {Path=a.ProxyPath!}:a).ToList();
        var missing=view.Assets.Where(a=>needed.Contains(a.Id)&&!a.Online).ToArray();
        if(missing.Length>0){
            Require(!master,"Relink offline originals before export: "+string.Join(", ",missing.Take(4).Select(a=>a.Name)));
            var skip=missing.Select(a=>a.Id).ToHashSet();
            view.Clips.RemoveAll(c=>c.Media!=null&&skip.Contains(c.Media));
        }
        return view;
    }
    public void CheckAngles(Clip c)
    {
        Require(c.Track.StartsWith('V')&&c.VideoOnly&&c.Angles.Length is >=2 and <=8&&c.Angles.Any(a=>a.AssetId==c.Media)&&
            c.Angles.DistinctBy(a=>a.AssetId).Count()==c.Angles.Length&&
            c.Angles.All(a=>a.OffsetFrames>=0&&a.OffsetFrames<=MaxFrame&&Source(a.AssetId).Kind=="video"),"Choose 2–8 different camera videos and nonnegative offsets.");
        foreach(var cam in c.Angles){
            double input=CameraTime(c,cam);
            Require(input>=-.000001&&input<Source(cam.AssetId).Duration&&input+c.Length*c.Speed/Fps<=Source(cam.AssetId).Duration+c.Speed/Fps+.001,
                "All camera angles must cover this edit.");
        }
    }
    public double CameraTime(Clip c,Camera cam)=>c.In+(cam.OffsetFrames-c.Angles.First(a=>a.AssetId==c.Media).OffsetFrames)/(double)Fps;
    public Clip MakeCameras(Camera[] cams,int angle,int start,int? length,string? track,int audioAngle,string? audioTrack)
    {
        Require(cams.Length is >=2 and <=8&&angle>=1&&angle<=cams.Length&&audioAngle>=0&&audioAngle<=cams.Length,"Choose a valid one-based angle, or audio angle 0 for silence.");
        Require(cams.All(a=>a.OffsetFrames>=0&&a.OffsetFrames<=MaxFrame),"Invalid camera offset.");
        int span=cams.Min(a=>Frames(Source(a.AssetId).Duration)-a.OffsetFrames);
        int len=length??span;
        Require(len>=1&&len<=span,"Camera sources must cover the full edit after offsets.");
        var first=cams[angle-1];
        var clip=Insert(first.AssetId,track??DefaultTrack('V'),start,first.OffsetFrames/(double)Fps,len);
        clip.Angles=cams;clip.VideoOnly=true;
        if(audioAngle>0){
            var mic=cams[audioAngle-1];
            Require(Source(mic.AssetId).Audio&&(audioTrack==null||audioTrack.StartsWith('A')),"Choose a camera with audio and an audio track.");
            Insert(mic.AssetId,audioTrack??DefaultTrack('A'),start,mic.OffsetFrames/(double)Fps,len);
        }
        return clip;
    }
    public Clip SwitchCamera(Clip c,int angle,int at,bool cut)
    {
        Require(angle>=1&&angle<=c.Angles.Length,"Angle unavailable.");
        if(cut){
            Require(at>=c.Start&&at<c.End,"Choose a frame inside the selected multicam clip.");
            if(at>c.Start)c=Split(c.Id,at);
        }
        var cam=c.Angles[angle-1];
        c.In=Math.Max(0,CameraTime(c,cam));c.Media=cam.AssetId;
        return c;
    }
}
