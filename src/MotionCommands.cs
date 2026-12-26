// SPDX-License-Identifier: MPL-2.0
using static Frame.Format;
namespace Frame;
public partial class MainWindow
{
    object MotionDetails(JsonElement o)
    {
        object? sample=null;
        if(Opt(o,"clipId") is {} id)
        {
            var c=Doc.Find(id);int frame=Int(o,"frame")??Math.Clamp(edit.Head-c.Start,0,c.Length-1);
            Require(frame>=0&&frame<c.Length,"Frame must be local to the clip.");
            sample=new{c.Id,c.Length,frame,c.Transition,c.TransitionFrames,c.TransitionEase,c.Keys,
                values=Motion.Parameters.ToDictionary(x=>x.Name,x=>Motion.At(c,x.Name,frame))};
        }
        return Mcp.Text(new { edit.Revision,Motion.Parameters,Motion.Easings,Motion.Presets,Motion.Transitions,sample });
    }
    object MotionCommand(JsonElement operations)
    {
        Require(operations.GetArrayLength() is >=1 and <=1000,"Send 1–1000 changes.");
        var p=Doc.Clone();
        var changed=new List<string>();
        foreach(var o in operations.EnumerateArray())
        {
            var c=p.Find(Get(o,"clipId"));
            string Prop()=>Get(o,"property");
            int Local()=>o.GetProperty("frame").GetInt32();
            double Value()=>o.GetProperty("value").GetDouble();
            switch(Get(o,"op"))
            {
                case "key":
                    Motion.Put(c,new(Prop(),Local(),Value(),Opt(o,"ease")??"smooth",NumVal(o,"x1")??.25,NumVal(o,"y1")??.1,
                        NumVal(o,"x2")??.25,NumVal(o,"y2")??1));break;
                case "moveKey":
                    var k=c.Keys.FirstOrDefault(x=>x.Frame==Local()&&x.Property==Prop())??throw new ArgumentException("No key at that frame.");
                    Motion.Clear(c,k.Property,k.Frame);Motion.Put(c,k with {Frame=o.GetProperty("toFrame").GetInt32()});break;
                case "removeKey":Motion.Clear(c,Prop(),Local());break;
                case "clearKeys":Motion.Clear(c,Opt(o,"property"));break;
                case "effect":Motion.Set(c,Prop(),Value());break;
                case "clearEffect":Motion.Set(c,Prop(),Motion.Spec(Prop()).Default);Motion.Clear(c,Prop());break;
                case "preset":Motion.Preset(c,Get(o,"preset"));break;
                case "resetEffects":ResetEffects(c);break;
                case "transition":Motion.Join(c,Get(o,"style"),Int(o,"lengthFrames")??15,Opt(o,"ease")??"smooth");break;
                default:throw new ArgumentException("Unknown motion command.");
            }
            changed.Add(c.Id);
        }
        edit.Commit($"MCP  ·  Applied {changed.Count} animation changes",p,changed[^1]);
        return Mcp.Text(new{edit.Revision,clipIds=changed.Distinct()});
    }
    static void ResetEffects(Clip c)
    {
        c.Effects=[];c.Keys=[];c.Gain=c.Zoom=c.Opacity=c.Saturation=1;
        c.X=c.Y=c.Brightness=0;c.FadeIn=c.FadeOut=0;c.Transition="none";
    }
    async Task<object> TrackCommand(JsonElement o)
    {
        var action=Get(o,"action");
        string mode=Opt(o,"mode")??"analyze",text=Opt(o,"text")??"Subject";
        string? target=Opt(o,"targetClipId");
        double dx=NumVal(o,"dx")??0,dy=NumVal(o,"dy")??(mode=="label"?-.2:0),strength=NumVal(o,"strength")??32;
        switch(action)
        {
            case "cancel":trackStop?.Cancel();break;
            case "status":break;
            case "apply":ApplyTrack(mode,target,text,dx,dy,strength);break;
            case "start":
            case "reference":
                var clip=Doc.Find(Get(o,"clipId"));
                int first=Int(o,"startFrame")??clip.Start;
                Require(first>=clip.Start&&first<clip.End,"Start frame must be inside this clip.");
                if(action=="reference")
                {
                    int revision=edit.Revision;
                    var png=await Compositor.Png(ObjectTracker.Isolate(Doc,clip),first,360,lifetime.Token);
                    return new{content=new object[]{new{type="text",text=$"Timeline frame {first}, revision {revision}. Select a normalized box on the full image."},
                        new{type="image",mimeType="image/png",data=Convert.ToBase64String(png)}}};
                }
                var rect=o.GetProperty("box");
                var box=new SelectionBox(rect.GetProperty("left").GetDouble(),rect.GetProperty("top").GetDouble(),
                    rect.GetProperty("width").GetDouble(),rect.GetProperty("height").GetDouble());
                StartTrack(clip,box,first,Int(o,"lengthFrames")??Math.Min(1800,clip.End-first),mode,target,text,dx,dy,strength);break;
            default:throw new ArgumentException("Invalid tracker action.");
        }
        return Mcp.Text(TrackingInfo(Flag(o,"includePoints")??false));
    }
}
