// SPDX-License-Identifier: MPL-2.0
using System.Text.RegularExpressions;

namespace Frame;

public static class Format
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { MaxDepth = 40 };
    public static string Id() => Guid.NewGuid().ToString("N")[..12];
    public static string Num(double n) => n.ToString("0.######", CultureInfo.InvariantCulture);
    public static void Require(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }
    public static string Local(string path)
    {
        Require(Path.IsPathFullyQualified(path) && Regex.IsMatch(path, @"^[A-Za-z]:[\\/]") && !path[2..].Contains(':'),
            "Choose a file on a local drive.");
        var full = Path.GetFullPath(path);
        Require(new DriveInfo(Path.GetPathRoot(full)!).DriveType is DriveType.Fixed or DriveType.Removable or DriveType.Ram, "Use a local file.");
        return full;
    }
    public static void Atomic(string path, string contents, bool overwrite = true, string? backup = null)
    {
        var tmp = path + "." + Id() + ".tmp";
        try {
            File.WriteAllText(tmp, contents);
            if(backup!=null&&File.Exists(path))File.Replace(tmp,path,backup);
            else File.Move(tmp,path,overwrite);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
}

public record Asset
{
    public string Id {get;init;} = Format.Id();
    public string? BinId {get;init;}
    public string? ProxyPath {get;init;}
    public long ProxyStamp {get;init;}
    [JsonIgnore] public bool Online=>File.Exists(Path);
    [JsonIgnore] public bool ProxyReady=>ProxyPath!=null&&File.Exists(ProxyPath)&&(!Online||File.GetLastWriteTimeUtc(Path).Ticks==ProxyStamp);
    public string Path {get;init;} = "";
    public string Kind {get;init;} = "video";
    public bool Audio {get;init;}
    public double SourceFps {get;init;}
    public int Width {get;init;}
    public int Height {get;init;}
    public double Duration {get;init;}
    [JsonIgnore] public string Name => System.IO.Path.GetFileName(Path);
    [JsonIgnore] public bool Still => Kind == "image";
}

public record Clip
{
    public string Id {get;set;} = Format.Id();
    public string? Link {get;set;}
    public string? NestId {get;set;}
    public Camera[] Angles {get;set;}=[];
    public bool VideoOnly {get;set;}
    public string? Media {get;set;}
    public string Track {get;set;} = "V1";
    public int Start {get;set;}
    public int Length {get;set;}
    public double In {get;set;}
    public double Speed {get;set;} = 1;
    public double Gain {get;set;} = 1;
    public double Zoom {get;set;} = 1;
    public double X {get;set;}
    public double Y {get;set;}
    public double Opacity {get;set;} = 1;
    public double Saturation {get;set;} = 1;
    public double Brightness {get;set;}
    public int FadeIn {get;set;}
    public int FadeOut {get;set;}
    public string Text {get;set;} = "";
    public string Color {get;set;} = "#FFFFFF";
    public int Size {get;set;} = 72;
    public bool Backdrop {get;set;}
    public bool Serif {get;set;}
    public KeyPoint[] Keys {get;set;} = [];
    public Dictionary<string,double> Effects {get;set;} = [];
    public string Transition {get;set;} = "none";
    public int TransitionFrames {get;set;} = 15;
    public string TransitionEase {get;set;} = "smooth";
    public void ShiftKeys(int delta)
    {
        if(delta!=0 && Keys.Length>0) Keys=Keys.Select(k=>k with {Frame=k.Frame+delta}).ToArray();
    }
    [JsonIgnore] public int End => Start + Length;
    [JsonIgnore] public bool IsTitle => Track == "T" || Track.StartsWith("T:");
    public void TrimLeft(int at,int fps)
    {
        ShiftKeys(Start-at);
        if (Media != null || NestId!=null) In = Math.Max(0, In + (at - Start) * Speed / fps);
        Length -= at - Start;
        Start = at;
    }
}

public partial class Project
{
    public static readonly string[] Ratios = ["16:9", "9:16", "1:1", "4:5"];
    public int Version {get; set;} = 7;
    public List<Cue> Markers {get;set;}=[];
    public string Name {get;set;} = "Untitled";
    public string Ratio {get;set;} = "16:9";
    public List<Asset> Assets {get;set;} = [];
    public List<Clip> Clips {get;set;} = [];
    public List<string> Muted {get;set;} = [];
    [JsonIgnore] internal int MinimumDuration;
    [JsonIgnore] public int Duration => Math.Max(MinimumDuration,Clips.Count==0?0:Clips.Max(c=>c.End));
    public Project Clone() => new() {
        Bins=[..Bins],UseProxies=UseProxies,EditingNest=EditingNest,NestPath=[..NestPath],
        Parent=Parent?.Select(c=>c with {}).ToList(),
        Nests=Nests.Select(n=>n with {Clips=n.Clips.Select(c=>c with {}).ToList(),Markers=[..n.Markers]}).ToList(),
        Fps=Fps, ShortEdge=ShortEdge, Tracks=[..Tracks], SyncLocks=[..SyncLocks], TrackNames=new(TrackNames), Markers=[..Markers], Name=Name, Ratio=Ratio, Assets=[..Assets], Clips=Clips.Select(c=>c with {}).ToList(), Muted=[..Muted] };
    public Clip Find(string? id) => Clips.FirstOrDefault(c=>c.Id==id) ?? throw new InvalidOperationException("Select an existing clip.");
    public Asset Source(string? id) => Assets.FirstOrDefault(a=>a.Id==id) ?? throw new InvalidOperationException("Media not found.");
    public string Label(Clip c) => c.NestId!=null?"▣  "+Nest(c.NestId).Name:
        c.Angles.Length>0?$"CAM {Array.FindIndex(c.Angles,x=>x.AssetId==c.Media)+1}  ·  {Source(c.Media).Name}":c.IsTitle ? c.Text.ReplaceLineEndings(" ") : Source(c.Media).Name;
    public int TrackEnd(string track) => Clips.Where(c=>c.Track==track).Select(c=>c.End).DefaultIfEmpty().Max();
    public (int Width,int Height) Dimensions(int height) => Ratio switch
    {
        "9:16" => (height, height * 16 / 9),
        "4:5" => (height, height * 5 / 4),
        "1:1" => (height,height),
        _ => (height * 16 / 9, height)
    };
    public Clip Insert(string media,string? track = null,int? at=null,double from=0,int? length=null,double speed=1)
    {
        var a=Source(media);
        track ??= DefaultTrack(a.Kind=="audio"?'A':'V');
        var c=new Clip { Media=media, Track=track, Start=at??TrackEnd(track), In=from, Speed=speed,
            Length=length??(a.Still?5*Fps:Math.Max(1, Frames((a.Duration-from)/speed))) };
        Clips.Add(c);
        return c;
    }
    public Clip Title(string text,int at,int length)
    {
        var c=new Clip { Track="T", Text=text, Start=at, Length=length };
        Clips.Add(c);
        return c;
    }
    Clip SplitOne(string id,int at)
    {
        var c=Find(id);
        Format.Require(at>c.Start && at<c.End,"Move the playhead inside the clip to split.");
        var b=c with { Id=Format.Id(), FadeIn=0, Transition="none" };
        b.TrimLeft(at,Fps);
        c.Length=at-c.Start;
        c.FadeOut=0;
        Clips.Add(b);
        return b;
    }
    public static void CheckPath(string path)
    {
        Format.Local(path);
        Format.Require(Media.Extensions.Contains(Path.GetExtension(path)), "Unsupported media extension.");
        Format.Require(File.Exists(path), "Missing file: " + path);
    }
    public void Validate(bool files=false)
    {
        Format.Require(Version==7 && Rates.Contains(Fps) && Sizes.Contains(ShortEdge) && Markers.All(m=>m.Frame>=0 && m.Frame<=MaxFrame && m.Label.Length<=100) && Ratios.Contains(Ratio) && !string.IsNullOrWhiteSpace(Name) && Name.Length<=120,"Invalid project settings.");
        Format.Require(Assets.Count<=2048 && Clips.Count<=5000, "This project exceeds the clip limit.");
        var ids = new HashSet<string>();
        foreach(var a in Assets)
        {
            Format.Require(Regex.IsMatch(a.Id,"^[a-z0-9]{1,32}$") && ids.Add(a.Id) && a.Kind is "image" or "video" or "audio" &&
                a.SourceFps>=0 && double.IsFinite(a.SourceFps) && a.Duration is >=0 and <=86400 && a.Width is >=0 and <=32768 && a.Height is >=0 and <=32768, "Invalid media entry.");
            if(files){
                CheckReference(a.Path);
                if(a.ProxyPath!=null)CheckReference(a.ProxyPath);
            }
        }
        ValidateLibrary(ids);
    }
    static void CheckReference(string path)
    {
        Format.Require(Media.Extensions.Contains(Path.GetExtension(path)),"Unsupported media extension.");
        Format.Require(Regex.IsMatch(path,@"^[A-Za-z]:[\\/]")&&!path[2..].Contains(':'),"Use local media references.");
        string full=Path.GetFullPath(path);
        if(DriveInfo.GetDrives().Any(d=>d.Name.Equals(Path.GetPathRoot(full),StringComparison.OrdinalIgnoreCase)))Format.Local(full);
    }
    void ValidateLayer(HashSet<string> ids)
    {
        ValidateSequence();
        foreach(var c in Clips)
        {
            Format.Require(Regex.IsMatch(c.Id,"^[a-z0-9]{1,32}$") && ids.Add(c.Id) && Tracks.Contains(c.Track),"Invalid clip or track.");
            Format.Require(c.Start>=0 && c.Start<=MaxFrame && c.Length>=1 && c.Length<=MaxFrame-c.Start, "Clips must be at least one frame, within 24 hours.");
            Format.Require(c.Speed is >=.25 and <=4 && c.Gain is >=0 and <=3 && c.Zoom is >=.1 and <=4 &&
                c.X is >=-1 and <=1 && c.Y is >=-1 and <=1 && c.Opacity is >=0 and <=1 &&
                c.Brightness is >=-.5 and <=.5 && c.Saturation is >=0 and <=3 && c.In is >=0 and <=86400 &&
                c.FadeIn>=0 && c.FadeIn<=60*Fps && c.FadeOut>=0 && c.FadeOut<=60*Fps, "Clip settings outside allowed range.");
            Motion.Validate(c);
            if(c.NestId!=null){ValidateInstance(c);continue;}
            if(c.Angles.Length!=0)CheckAngles(c);
            if(c.IsTitle)
            {
                Format.Require(c.Media==null && !string.IsNullOrWhiteSpace(c.Text) && c.Text.Length<=500 &&
                    Regex.IsMatch(c.Color,"^#[0-9a-fA-F]{6}$") && c.Size is >=12 and <=260, "Titles need 1–500 characters, a #RRGGBB color and size 12–260.");
            }
            else
            {
                var a=Source(c.Media);
                Format.Require(c.Track.StartsWith('A') ? a.Audio : a.Kind!="audio", "Move audio to audio tracks and visuals to video tracks.");
                Format.Require(a.Still || (c.In<a.Duration && c.In + c.Length*c.Speed/Fps <= a.Duration+c.Speed/Fps+.001), "Trim exceeds source duration.");
            }
        }
        foreach(var t in Tracks)
        {
            int end=0;
            foreach(var c in Clips.Where(c=>c.Track==t).OrderBy(c=>c.Start))
            {
                Format.Require(c.Start>=end, $"Clips overlap on {t}. Move to an empty space or another track.");
                end=c.End;
            }
        }
        Format.Require(Muted.All(Tracks.Contains), "Unknown muted track.");
    }
    public string Serialize() => JsonSerializer.Serialize(this,Format.Json);
    public static Project Load(string file)
    {
        Format.Require(Path.GetExtension(file).Equals(".frame", StringComparison.OrdinalIgnoreCase) && new FileInfo(Format.Local(file)).Length<=16_000_000, "Choose a .frame project.");
        var p=JsonSerializer.Deserialize<Project>(File.ReadAllText(file),Format.Json)??throw new InvalidDataException("Invalid project.");
        for(int i=0;i<p.Assets.Count;i++)
        {
            var a=p.Assets[i];
            if(a.Path==Path.GetFileName(a.Path))
                p.Assets[i]=a with { Path=Path.Combine(Path.GetDirectoryName(file)!,a.Path) };
        }
        if(p.Version is >=1 and <=4){p.Version=5;p.Fps=30;p.ShortEdge=1080;}
        if(p.Version is 5 or 6)p.Version=7;
        p.Validate(true);
        return p;
    }
}

public sealed class Editor
{
    public Project Doc {get;private set;} = new();
    public string? Selected {get;set;}
    public int Head {get;set;}
    public string? FileName {get;private set;}
    public bool Dirty {get; private set;}
    public int Revision {get;private set;}
    readonly List<Project> undo=[], redo=[];
    public bool CanUndo=>undo.Count>0;
    public bool CanRedo=>redo.Count>0;
    public Clip? Active => Doc.Clips.FirstOrDefault(c=>c.Id==Selected);
    public event Action<string>? Changed;
    void Notify(string status)
    {
        Head=Math.Clamp(Head,0,Doc.Duration);
        if(Active==null) Selected=null;
        Revision++;
        Changed?.Invoke(status);
    }
    public void Open(Project doc,string? file=null,bool dirty=false)
    {
        doc.Validate(true);
        Doc=doc; Selected=null; Head=0; FileName=file; Dirty=dirty;
        undo.Clear(); redo.Clear(); Notify("Opened " + doc.Name);
    }
    public void Save(string path,bool overwrite)
    {
        Format.Require(Path.GetExtension(path).Equals(".frame",StringComparison.OrdinalIgnoreCase),"Save a .frame file.");
        Format.Atomic(Format.Local(path),Doc.Serialize(),overwrite);
        FileName=path; Dirty=false; Notify("Project saved");
    }
    public void Change(string label,Action<Project> action)
    {
        var next=Doc.Clone();
        action(next);
        Commit(label,next);
    }
    public void Commit(string label,Project next,string? select=null)
    {
        next.Validate();
        undo.Add(Doc);
        if(undo.Count>80)undo.RemoveAt(0);
        redo.Clear();
        Head=next.ConvertFrame(Head,Doc.Fps);
        Doc=next; Dirty=true;
        if(select!=null) Selected=select;
        Notify(label);
    }
    public void History(bool forward)
    {
        var from=forward ? redo:undo;
        var to=forward ? undo:redo;
        Format.Require(from.Count>0,forward?"Nothing to redo.":"Nothing to undo.");
        Head=from[^1].ConvertFrame(Head,Doc.Fps);
        to.Add(Doc); Doc=from[^1]; from.RemoveAt(from.Count-1);
        Dirty=true;
        Notify(forward?"Redo":"Undo");
    }
}
