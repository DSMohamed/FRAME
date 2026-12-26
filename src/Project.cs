using System.Text.RegularExpressions;

namespace Frame;

public static class Format
{
    public const int Fps = 30;
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { MaxDepth = 40 };
    public static string Id() => Guid.NewGuid().ToString("N")[..12];
    public static int Frames(double seconds) => checked((int)Math.Round(seconds * Fps, MidpointRounding.AwayFromZero));
    public static string Num(double n) => n.ToString("0.######", CultureInfo.InvariantCulture);
    public static string Sec(int f) => Num(f / (double)Fps);
    public static string TC(int f) => $"{f / 108000:00}:{f / 1800 % 60:00}:{f / 30 % 60:00}:{f % 30:00}";
    public static string Short(int f) => $"{f / 1800:00}:{f / 30 % 60:00}";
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
    public static void Atomic(string path, string contents, bool overwrite = true)
    {
        var tmp = path + "." + Id() + ".tmp";
        try { File.WriteAllText(tmp, contents); File.Move(tmp, path, overwrite); }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
}

public record Asset
{
    public string Id {get;init;} = Format.Id();
    public string Path {get;init;} = "";
    public string Kind {get;init;} = "video";
    public bool Audio {get;init;}
    public int Width {get;init;}
    public int Height {get;init;}
    public double Duration {get;init;}
    [JsonIgnore] public string Name => System.IO.Path.GetFileName(Path);
    [JsonIgnore] public bool Still => Kind == "image";
}

public record Clip
{
    public string Id {get;set;} = Format.Id();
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
    [JsonIgnore] public bool IsTitle => Track == "T";
    public void TrimLeft(int at)
    {
        ShiftKeys(Start-at);
        if (Media != null) In = Math.Max(0, In + (at - Start) * Speed / Format.Fps);
        Length -= at - Start;
        Start = at;
    }
}

public class Project
{
    public static readonly string[] Tracks = ["T","V2","V1","A1","A2"];
    public static readonly string[] Ratios = ["16:9", "9:16", "1:1", "4:5"];
    public int Version {get; set;} = 3;
    public List<Cue> Markers {get;set;}=[];
    public string Name {get;set;} = "Untitled";
    public string Ratio {get;set;} = "16:9";
    public List<Asset> Assets {get;set;} = [];
    public List<Clip> Clips {get;set;} = [];
    public List<string> Muted {get;set;} = [];
    [JsonIgnore] public int Duration => Clips.Count == 0 ? 0 : Clips.Max(c => c.End);
    public Project Clone() => new() { Markers=[..Markers], Name=Name, Ratio=Ratio, Assets=[..Assets], Clips=Clips.Select(c=>c with {}).ToList(), Muted=[..Muted] };
    public Clip Find(string? id) => Clips.FirstOrDefault(c=>c.Id==id) ?? throw new InvalidOperationException("Select an existing clip.");
    public Asset Source(string? id) => Assets.FirstOrDefault(a=>a.Id==id) ?? throw new InvalidOperationException("Media not found.");
    public string Label(Clip c) => c.IsTitle ? c.Text.ReplaceLineEndings(" ") : Source(c.Media).Name;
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
        track ??= a.Kind=="audio" ? "A1":"V1";
        var c=new Clip { Media=media, Track=track, Start=at??TrackEnd(track), In=from, Speed=speed,
            Length=length??(a.Still?150:Math.Max(1, Format.Frames((a.Duration-from)/speed))) };
        Clips.Add(c);
        return c;
    }
    public Clip Title(string text,int at,int length)
    {
        var c=new Clip { Track="T", Text=text, Start=at, Length=length };
        Clips.Add(c);
        return c;
    }
    public Clip Split(string id,int at)
    {
        var c=Find(id);
        Format.Require(at>c.Start && at<c.End,"Move the playhead inside the clip to split.");
        var b=c with { Id=Format.Id(), FadeIn=0, Transition="none" };
        b.TrimLeft(at);
        c.Length=at-c.Start;
        c.FadeOut=0;
        Clips.Add(b);
        return b;
    }
    public void Delete(string id,bool ripple)
    {
        var c=Find(id);
        Clips.Remove(c);
        if (ripple) foreach(var next in Clips.Where(x=>x.Track==c.Track && x.Start>=c.End)) next.Start-=c.Length;
    }
    public static void CheckPath(string path)
    {
        Format.Local(path);
        Format.Require(Media.Extensions.Contains(Path.GetExtension(path)), "Unsupported media extension.");
        Format.Require(File.Exists(path), "Missing file: " + path);
    }
    public void Validate(bool files=false)
    {
        Format.Require(Version==3 && Markers.All(m=>m.Frame is >=0 and <=2592000 && m.Label.Length<=100) && Ratios.Contains(Ratio) && !string.IsNullOrWhiteSpace(Name) && Name.Length<=120,"Invalid project settings.");
        Format.Require(Assets.Count<=2048 && Clips.Count<=5000, "This project exceeds the clip limit.");
        var ids = new HashSet<string>();
        foreach(var a in Assets)
        {
            Format.Require(Regex.IsMatch(a.Id,"^[a-z0-9]{1,32}$") && ids.Add(a.Id) && a.Kind is "image" or "video" or "audio" &&
                a.Duration is >=0 and <=86400 && a.Width is >=0 and <=32768 && a.Height is >=0 and <=32768, "Invalid media entry.");
            if(files) CheckPath(a.Path);
        }
        foreach(var c in Clips)
        {
            Format.Require(Regex.IsMatch(c.Id,"^[a-z0-9]{1,32}$") && ids.Add(c.Id) && Tracks.Contains(c.Track),"Invalid clip or track.");
            Format.Require(c.Start is >=0 and <=2592000 && c.Length is >=1 and <=2592000 && c.End<=2592000, "Clips must be at least one frame, within 24 hours.");
            Format.Require(c.Speed is >=.25 and <=4 && c.Gain is >=0 and <=3 && c.Zoom is >=.1 and <=4 &&
                c.X is >=-1 and <=1 && c.Y is >=-1 and <=1 && c.Opacity is >=0 and <=1 &&
                c.Brightness is >=-.5 and <=.5 && c.Saturation is >=0 and <=3 && c.In is >=0 and <=86400 &&
                c.FadeIn is >=0 and <=1800 && c.FadeOut is >=0 and <=1800, "Clip settings outside allowed range.");
            Motion.Validate(c);
            if(c.IsTitle)
            {
                Format.Require(c.Media==null && !string.IsNullOrWhiteSpace(c.Text) && c.Text.Length<=500 &&
                    Regex.IsMatch(c.Color,"^#[0-9a-fA-F]{6}$") && c.Size is >=12 and <=260, "Titles need 1–500 characters, a #RRGGBB color and size 12–260.");
            }
            else
            {
                var a=Source(c.Media);
                Format.Require(c.Track.StartsWith('A') ? a.Audio : a.Kind!="audio", "Move audio to A1/A2 and visuals to V1/V2.");
                Format.Require(a.Still || (c.In<a.Duration && c.In + c.Length*c.Speed/30 <= a.Duration+c.Speed/30+.001), "Trim exceeds source duration.");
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
        if(p.Version is 1 or 2)p.Version=3;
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
        Doc=next; Dirty=true;
        if(select!=null) Selected=select;
        Notify(label);
    }
    public void History(bool forward)
    {
        var from=forward ? redo:undo;
        var to=forward ? undo:redo;
        Format.Require(from.Count>0,forward?"Nothing to redo.":"Nothing to undo.");
        to.Add(Doc); Doc=from[^1]; from.RemoveAt(from.Count-1);
        Dirty=true;
        Notify(forward?"Redo":"Undo");
    }
}
