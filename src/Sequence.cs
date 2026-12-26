// SPDX-License-Identifier: MPL-2.0
using static Frame.Format;
namespace Frame;

public partial class Project
{
    public string[] Tracks {get;set;}=["T","V2","V1","A1","A2"];
    public List<string> SyncLocks {get;set;}=[];
    public Dictionary<string,string> TrackNames {get;set;}=[];
    public string TrackLabel(string t)=>TrackNames.TryGetValue(t,out var name)?t+" · "+name:t;
    public string DefaultTrack(char kind)=>Tracks.Contains(kind+"1")?kind+"1":Tracks.First(t=>t[0]==kind);

    void ValidateSequence()
    {
        Require(Tracks.Length is >=3 and <=65 && Tracks[0]=="T" && Tracks.Distinct().Count()==Tracks.Length &&
            Tracks.Skip(1).All(t=>System.Text.RegularExpressions.Regex.IsMatch(t,@"\A[VA][1-9][0-9]?\z")) &&
            Tracks.Any(t=>t[0]=='V') && Tracks.Any(t=>t[0]=='A') &&
            Tracks.SkipWhile(t=>t[0]!='A').All(t=>t[0]=='A'),"Keep T followed by video and audio tracks (65 tracks maximum).");
        Require(SyncLocks.Distinct().Count()==SyncLocks.Count && SyncLocks.All(Tracks.Contains) &&
            TrackNames.All(k=>Tracks.Contains(k.Key)&&k.Value.Length<=40&&!k.Value.Any(char.IsControl)),"Invalid sync locks or track names.");
        foreach(var group in Clips.Where(c=>c.Link!=null).GroupBy(c=>c.Link))
        {
            var pair=group.ToArray();
            Require(group.Key!.Length is >0 and <=32 && pair.Length==2 && pair.Any(c=>c.Track[0]=='V'&&c.VideoOnly)
                && pair.Any(c=>c.Track[0]=='A') && pair[0].Start==pair[1].Start && pair[0].Length==pair[1].Length,
                "A link requires one aligned video and audio pair.");
        }
        Require(Clips.All(c=>!c.VideoOnly||c.Track[0]=='V'),"Picture-only clips require a video track.");
    }
    public string ManageTrack(string action,string t,string? kind=null,string? name=null,bool? enabled=null)
    {
        var rows=Tracks.ToList();
        if(action=="add")
        {
            Require(kind is "video" or "audio","Choose video or audio.");
            string prefix=kind=="video"?"V":"A";
            t=Enumerable.Range(1,99).Select(i=>prefix+i).First(id=>!rows.Contains(id));
            rows.Insert(prefix=="V"?1:rows.Count,t);
        }
        else
        {
            Require(rows.Contains(t),"Unknown track.");
            int i=rows.IndexOf(t);
            switch(action)
            {
                case "remove":
                    Require(t!="T"&&rows.Count(x=>x[0]==t[0])>1,"Keep at least one track of each kind.");
                    Require(!Clips.Any(c=>c.Track==t),"Move or delete all clips on this track first.");
                    rows.Remove(t);Muted.Remove(t);SyncLocks.Remove(t);TrackNames.Remove(t);break;
                case "up":case "down":
                    int j=i+(action=="up"?-1:1);
                    Require(j>=0&&j<rows.Count&&rows[j][0]==t[0],"Reorder within the same track type.");
                    (rows[i],rows[j])=(rows[j],rows[i]);break;
                case "sync":case "mute":
                    var flags=action=="sync"?SyncLocks:Muted;
                    Require(enabled.HasValue,"Specify enabled.");
                    flags.Remove(t);if(enabled==true)flags.Add(t);break;
                case "rename":Require(name!=null,"Specify a name.");break;
                default:throw new ArgumentException("Unknown track action.");
            }
        }
        if((action is "add" or "rename")&&name!=null){
            if(name.Trim()=="")TrackNames.Remove(t);else TrackNames[t]=name.Trim();
        }
        Tracks=rows.ToArray();return t;
    }
    public Clip? Partner(Clip c)=>c.Link==null?null:Clips.First(x=>x.Link==c.Link&&x.Id!=c.Id);
    public void Match(Clip c,Clip old)
    {
        if(Partner(c) is not {} other)return;
        other.Start=c.Start;other.Length=c.Length;
        if(c.In!=old.In)other.In+=(c.In-old.In)*other.Speed/old.Speed;
        if(c.Speed!=old.Speed)other.Speed*=c.Speed/old.Speed;
        if(other.In is <0 and >-.000001)other.In=0;
    }
    public Clip LinkClips(string action,string id,string? other,string? audioTrack)
    {
        var c=Find(id);
        if(action=="unlink"){
            var mate=Partner(c)??throw new InvalidOperationException("This clip has no link.");
            c.Link=mate.Link=null;return mate;
        }
        Require(c.Link==null,"Unlink the existing pair first.");
        Clip a;
        if(action=="separate"){
            Require(c.Track[0]=='V' && !c.VideoOnly && Source(c.Media).Audio,"Select a video with embedded sound.");
            a=Insert(c.Media!,audioTrack??DefaultTrack('A'),c.Start,c.In,c.Length,c.Speed);
            a.Gain=c.Gain;a.FadeIn=c.FadeIn;a.FadeOut=c.FadeOut;
            a.Keys=c.Keys.Where(k=>k.Property=="gain").ToArray();
        }else{
            Require(action=="link","Unknown link action.");
            a=Find(other);
            if(c.Track[0]=='A')(a,c)=(c,a);
        }
        Require(c.Track[0]=='V' && a.Track[0]=='A' && a.Link==null && c.Start==a.Start && c.Length==a.Length,
            "Choose unlinked video and audio clips with matching start and duration.");
        c.VideoOnly=true;
        c.Keys=c.Keys.Where(k=>k.Property!="gain").ToArray();
        c.Link=a.Link=Id();return id==c.Id?a:c;
    }
    public Clip Duplicate(Clip c)
    {
        var mate=Partner(c);
        int start=Math.Max(TrackEnd(c.Track),mate==null?0:TrackEnd(mate.Track));
        var copy=c with {Id=Id(),Start=start,Link=mate==null?null:Id()};
        Clips.Add(copy);
        if(mate!=null)Clips.Add(mate with {Id=Id(),Start=start,Link=copy.Link});
        return copy;
    }
    public Clip Split(string id,int at)
    {
        var c=Find(id);var mate=Partner(c);
        var right=SplitOne(id,at);
        if(mate!=null){
            var second=SplitOne(mate.Id,at);
            right.Link=second.Link=Id();
        }
        return right;
    }
    public void Delete(string id,bool ripple)
    {
        var c=Find(id);
        if(ripple)RangeEdit(Partner(c) is {} mate?[c.Track,mate.Track]:[c.Track],"extract",c.Start,c.Length);
        else Clips.RemoveAll(x=>x.Id==id||c.Link!=null&&x.Link==c.Link);
    }
    // Split first so that only the linked fragments inside the edit follow their partners.
    public void RangeEdit(string[] targets,string action,int at,int length)
    {
        Require(at>=0&&length>0&&length<=MaxFrame&&at<=MaxFrame-length,"Choose a positive range within 24 hours.");
        var rows=targets.ToHashSet();
        if(action is "insert" or "extract")rows.UnionWith(SyncLocks);
        void Cut(int f){
            foreach(var c in Clips.Where(c=>rows.Contains(c.Track)&&c.Start<f&&c.End>f).ToArray())
                if(c.End>f)Split(c.Id,f);
        }
        Cut(at);
        if(action!="insert")Cut(at+length);
        var links=Clips.Where(c=>rows.Contains(c.Track)&&c.Link!=null).Select(c=>c.Link).ToHashSet();
        bool Included(Clip c)=>rows.Contains(c.Track)||links.Contains(c.Link);
        if(action!="insert")Clips.RemoveAll(c=>Included(c)&&c.Start>=at&&c.Start<at+length);
        if(action is "insert" or "extract")
            foreach(var c in Clips.Where(c=>Included(c)&&c.Start>=at))c.Start+=action=="insert"?length:-length;
    }
    public void Ripple(Clip c,int delta)
    {
        Require(c.Length+delta>0,"Ripple would erase the selected clip.");
        if(delta==0)return;
        var mate=Partner(c);
        string[] rows=mate==null?[c.Track]:[c.Track,mate.Track];
        if(delta<0){
            int fade=c.FadeOut,second=mate?.FadeOut??0;
            RangeEdit(rows,"extract",c.End+delta,-delta);
            c.FadeOut=fade;if(mate!=null)mate.FadeOut=second;
        }else{
            RangeEdit(rows,"insert",c.End,delta);
            c.Length+=delta;if(mate!=null)mate.Length+=delta;
        }
    }
}
