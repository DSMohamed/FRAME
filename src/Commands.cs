// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using static Frame.Format;
namespace Frame;

public partial class MainWindow
{
    static string Get(JsonElement o,string key)=>o.GetProperty(key).GetString()??throw new ArgumentException("Missing "+key);
    static string? Opt(JsonElement o,string key)=>o.TryGetProperty(key,out var x)?x.GetString():null;
    static int? Int(JsonElement o,string key)=>o.TryGetProperty(key,out var x)?x.GetInt32():null;
    static double? NumVal(JsonElement o,string key)=>o.TryGetProperty(key,out var x)?x.GetDouble():null;
    static bool? Flag(JsonElement o,string key)=>o.TryGetProperty(key,out var x)?x.GetBoolean():null;
    static string Target(JsonElement o,bool project)
    {
        string name=Get(o,"name");
        Require(name.Length is >0 and <=120 && SafeName(name)==name && !name.Contains('\\')&&!name.Contains('/'),"Use a simple name without path separators.");
        string full=Path.Combine(project?Storage.Projects:Storage.Exports,name+(project?".frame":".mp4"));
        Require(!File.Exists(full),"Name already in use. Choose a new name.");
        return full;
    }
    object Batch(JsonElement items)
    {
        Require(items.GetArrayLength() is >=1 and <=150,"Send 1–150 edits.");
        var p=Doc.Clone();
        List<string> changed=[];
        foreach(var o in items.EnumerateArray())
        {
            Clip c;
            int? start=Int(o,"startFrame"),len=Int(o,"lengthFrames");
            switch(Get(o,"op"))
            {
                case "add":
                    c=p.Insert(Get(o,"assetId"),Opt(o,"track"),start,NumVal(o,"sourceSeconds")??0,len,NumVal(o,"speed")??1);break;
                case "title":c=p.Title(Get(o,"text"),start??edit.Head,len??3*p.Fps);break;
                case "update":c=p.Find(Get(o,"clipId"));break;
                case "duplicate":changed.Add(p.Duplicate(p.Find(Get(o,"clipId"))).Id);continue;
                case "split":changed.Add(p.Split(Get(o,"clipId"),o.GetProperty("startFrame").GetInt32()).Id);continue;
                case "delete":p.Delete(Get(o,"clipId"),Flag(o,"ripple")??false);continue;
                case "mute":
                    p.ManageTrack("mute",Get(o,"track"),enabled:Flag(o,"muted"));continue;
                case "format":p.Ratio=Get(o,"ratio");continue;
                case "remove_asset":
                    var src=p.Source(Get(o,"assetId"));
                    Require(!p.References(src.Id),"Asset still in use.");p.Assets.Remove(src);continue;
                default:throw new ArgumentException("Unknown operation.");
            }
            var old=c with {};
            c.Track=Opt(o,"track")??c.Track;c.Start=start??c.Start;c.Length=len??c.Length;
            c.In=NumVal(o,"sourceSeconds")??c.In;c.Speed=NumVal(o,"speed")??c.Speed;
            c.Gain=NumVal(o,"gain")??c.Gain;c.Zoom=NumVal(o,"zoom")??c.Zoom;
            c.X=NumVal(o,"x")??c.X;c.Y=NumVal(o,"y")??c.Y;
            c.Opacity=NumVal(o,"opacity")??c.Opacity;c.Brightness=NumVal(o,"brightness")??c.Brightness;
            c.Saturation=NumVal(o,"saturation")??c.Saturation;
            c.FadeIn=Int(o,"fadeIn")??c.FadeIn;c.FadeOut=Int(o,"fadeOut")??c.FadeOut;
            c.Text=Opt(o,"text")??c.Text;c.Color=Opt(o,"color")??c.Color;c.Size=Int(o,"size")??c.Size;
            c.Serif=Flag(o,"serif")??c.Serif;c.Backdrop=Flag(o,"backdrop")??c.Backdrop;
            p.Match(c,old);changed.Add(c.Id);
        }
        edit.Commit($"MCP  ·  Applied {items.GetArrayLength()} edit(s)",p,changed.LastOrDefault());
        return Mcp.Text(new{edit.Revision,clipIds=changed,durationFrames=Doc.Duration});
    }
    async Task<object> Handle(JsonElement msg)
    {
        string tool=Get(msg,"name");
        var o=msg.TryGetProperty("arguments",out var args)?args:JsonSerializer.SerializeToElement(new{});
        if(tool is "focus" or "frame_launch")
        {
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            Activate();return Mcp.Text(new{ready=true,Doc.Name,edit.Revision});
        }
        PipeStatus.Text="MCP connected";
        if(tool=="frame_status")return Mcp.Text(new{edit.Revision,edit.Dirty,edit.FileName,edit.Selected,edit.CanUndo,edit.CanRedo,playing=playback.Playing,playhead=edit.Head,
            recovery=RecoveryInfo(),library=LibraryInfo(),proxyJob=ProxyStatus(),fps=Doc.Fps,sequence=SequenceInfo(),monitors=MonitorInfo(),durationFrames=Doc.Duration,project=Doc,engine=EngineStatus(),source=SourceInfo(),export=ExportState(),speech=speechState,tracking=TrackingInfo(false),version=Licensing.Version});
        if(tool=="frame_engine"&&Get(o,"action")=="status")return EngineCommand(o);
        if(tool=="frame_motion_info")return MotionDetails(o);
        if(tool=="frame_track"&&Get(o,"action") is "reference" or "status" or "cancel")return await TrackCommand(o);
        if(tool=="frame_cancel_export")
        {
            Require(rendering,"No export running.");exportStop?.Cancel();return Mcp.Text(new{cancelling=true});
        }
        if(tool=="frame_preview")
        {
            var p=Doc;
            int rev=edit.Revision;
            int[] frames=o.TryGetProperty("frames",out var f)?f.EnumerateArray().Select(x=>x.GetInt32()).ToArray():[Math.Clamp(edit.Head,0,Math.Max(0,p.Duration-1))];
            if(Opt(o,"assetId") is {} asset)
            {
                var a=p.Source(asset);
                Require(a.Kind!="audio","Choose a visual asset.");
                p=FrameCache.Source(a,p.Fps,p.UseProxies);
                if(!o.TryGetProperty("frames",out _))frames=[0];
            }
            Require(frames.Length is >0 and <=6 && frames.All(n=>n>=0&&n<p.Duration),"Request 1–6 frames inside the sequence.");
            List<object> content=[];
            foreach(int frame in frames)
            {
                var png=await Media.Preview(p,frame,frames.Length==1?540:360,lifetime.Token);
                content.Add(new{type="text",text=$"Revision {rev} · frame {frame} · {p.TC(frame)}"});
                content.Add(new{type="image",mimeType="image/png",data=Convert.ToBase64String(png)});
            }
            return new{content};
        }
        bool gridAction=tool=="frame_multicam"&&gridClip!=null&&Get(o,"action") is "liveStatus" or "liveFrame" or "stop" or "cut";
        Require((!Curtain.IsVisible||gridAction)&&IsEnabled&&!closing,"Finish the current dialog before editing.");
        if(Int(o,"revision") is int expected)Require(expected==edit.Revision,"Revision changed. Refresh frame_status before editing.");
        switch(tool)
        {
            case "frame_bins":return BinCommand(o);
            case "frame_relink":return await RelinkCommand(o);
            case "frame_proxy":return await ProxyCommand(o);
            case "frame_nest":return NestCommand(o);
            case "frame_multicam":return await CameraCommand(o);
            case "frame_sequence":return await SequenceCommand(o);
            case "frame_monitors":return await MonitorCommand(o);
            case "frame_engine":return EngineCommand(o);
            case "frame_source":return SourceCommand(o);
            case "frame_tracks":return TracksCommand(o);
            case "frame_link":return LinkCommand(o);
            case "frame_precision":return PrecisionCommand(o);
            case "frame_track":return await TrackCommand(o);
            case "frame_motion":return MotionCommand(o.GetProperty("operations"));
            case "frame_speech":
                string operation=Get(o,"action");
                if(operation=="cancel")speechStop?.Cancel();
                else if(operation!="status")StartSpeech(Get(o,"clipId"),operation,Opt(o,"language")??"auto",Int(o,"threshold")??-35,NumVal(o,"minimum")??.5);
                return Mcp.Text(new{state=speechState,error=speechError,revision=edit.Revision,segments=speechResults});
            case "frame_project":
                var action=Get(o,"action");
                if(action!="save")Require(!edit.Dirty,"Save changes before replacing this project.");
                switch(action)
                {
                    case "new":
                        edit.Open(new Project{Name=Opt(o,"name")??"Untitled",Ratio=Opt(o,"ratio")??"16:9",Fps=Int(o,"fps")??30,ShortEdge=Int(o,"shortEdge")??1080});
                        TimelineView.Fit();File.Delete(Previous);break;
                    case "example":OpenDemo();break;
                    case "showcase":OpenShowcase();break;
                    case "open":OpenFile(Local(Get(o,"path")));break;
                    case "save":edit.Save(Target(o,true),false);Atomic(Previous,edit.FileName!);break;
                    default:throw new InvalidOperationException("Unknown project action.");
                }
                return Mcp.Text(new{Doc.Name,edit.Revision,edit.FileName});
            case "frame_import":
                var paths=o.GetProperty("paths").EnumerateArray().Select(x=>x.GetString()!).ToArray();
                Require(paths.Length<=32,"Import up to 32 files.");
                var assets=await Import(paths,Flag(o,"append")??false);
                return Mcp.Text(new{edit.Revision,assets});
            case "frame_edit":return Batch(o.GetProperty("operations"));
            case "frame_history":
                string history=Get(o,"action");Require(history is "redo" or "undo","Use undo or redo.");
                edit.History(history=="redo");return Mcp.Text(new{edit.Revision});
            case "frame_export":
                int height=Int(o,"height")??Doc.ShortEdge;
                Require(height is 720 or 1080 or 2160,"Invalid resolution.");
                BeginExport(Target(o,false),height,Opt(o,"encoder")!="cpu",false);
                return Mcp.Text(ExportState());
            case "frame_transport":
                switch(Get(o,"action"))
                {
                    case "seek":Seek(o.GetProperty("startFrame").GetInt32());TimelineView.Follow();break;
                    case "select":var clip=Doc.Find(Get(o,"clipId"));Select(clip.Id);Seek(clip.Start);TimelineView.Follow();break;
                    case "play":if(Int(o,"startFrame") is int start)Seek(start);Play();break;
                    case "pause":Pause();break;
                    default:throw new ArgumentException("Invalid transport action.");
                }
                return Mcp.Text(new{playhead=edit.Head,playing=playback.Playing,edit.Selected});
            default:throw new InvalidOperationException("Unknown tool.");
        }
    }
}
