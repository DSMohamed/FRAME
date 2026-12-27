// SPDX-License-Identifier: MPL-2.0
using static Frame.Format;
namespace Frame;

public partial class MainWindow
{
    object NestCommand(JsonElement o)
    {
        var op=Get(o,"action");
        string? id=Opt(o,"nestId"),clipId=Opt(o,"clipId");
        if(op!="list"){
            var p=Doc.Clone();
            var track=Opt(o,"track");
            string? selected=null;
            switch(op){
                case "create":
                    var ids=o.GetProperty("clipIds").EnumerateArray().Select(x=>x.GetString()!).ToArray();
                    var made=p.MakeNest(Get(o,"name").Trim(),ids,track);
                    id=made.NestId;selected=made.Id;break;
                case "close":p.LeaveNest();break;
                case "unpack":p.Unpack(p.Find(clipId));break;
                default:
                    var n=p.Nest(id??throw new ArgumentException("Specify nestId."));
                    switch(op){
                        case "open":p.EnterNest(n);break;
                        case "place":selected=p.PlaceNest(n,Int(o,"startFrame"),track).Id;break;
                        case "rename":p.Nests[p.Nests.IndexOf(n)]=n with {Name=Get(o,"name").Trim()};break;
                        case "resize":p.Nests[p.Nests.IndexOf(n)]=n with {Length=o.GetProperty("lengthFrames").GetInt32()};break;
                        case "remove":
                            Require(p.EditingNest!=id&&!p.NestPath.Contains(id)&&!p.AllClips().Any(c=>c.NestId==id),"Unpack or delete all placements and close this nest first.");
                            p.Nests.Remove(n);break;
                        default:throw new ArgumentException("Unknown nest action.");
                    }
                    break;
            }
            edit.Commit("Nested sequence · "+op,p,selected);
            if(op is "open" or "close"){Seek(0);TimelineView.Fit();}
            clipId=selected;
        }
        return Mcp.Text(new{edit.Revision,Doc.EditingNest,Doc.NestPath,nestId=id,clipId,nests=Doc.Nests.Select(n=>new{
            n.Id,n.Name,lengthFrames=n.Length,clipCount=(Doc.EditingNest==n.Id?Doc.Clips:n.Clips).Count,
            instances=Doc.AllClips().Where(c=>c.NestId==n.Id).Select(c=>c.Id)})});
    }
    async Task<byte[]> AngleImage(Project snapshot,Clip c,int i,int frame)
    {
        Require(frame>=c.Start&&frame<c.End,"Choose a frame inside the selected multicam clip.");
        var camera=c.Angles[i];
        var asset=snapshot.Source(camera.AssetId);
        var reel=FrameCache.Source(asset,snapshot.Fps,snapshot.UseProxies);
        int f=snapshot.Frames(snapshot.CameraTime(c,camera)+(frame-c.Start)*c.Speed/snapshot.Fps);
        return await Media.Preview(reel,Math.Clamp(f,0,reel.Duration-1),360,lifetime.Token);
    }
    async Task<object> CameraCommand(JsonElement o)
    {
        string op=Get(o,"action");
        int at=Int(o,"startFrame")??edit.Head;
        string? id=Opt(o,"clipId")??edit.Selected;
        if(op=="liveStatus")return Mcp.Text(GridInfo());
        if(op=="liveFrame")return ReadGrid();
        if(op=="stop"){
            if(gridClip!=null)DismissClick(null,null);
            return Mcp.Text(GridInfo());
        }
        if(op=="live"){
            var clip=Doc.Find(id);
            if(Int(o,"startFrame")==null)at=Math.Clamp(at,clip.Start,clip.End-1);
            Require(clip.Angles.Length>=2&&at>=clip.Start&&at<clip.End,"Choose a multicam segment and a frame inside it.");
            CameraGrid(clip,true,at);
            return Mcp.Text(GridInfo());
        }
        if(op=="cut"&&gridClip!=null){
            Require(Opt(o,"clipId")==null||id==gridClip.Id,"Cut the displayed camera segment.");
            var next=GridCut(o.GetProperty("angle").GetInt32(),Int(o,"startFrame"));
            return Mcp.Text(new{edit.Revision,clipId=next.Id,grid=GridInfo()});
        }
        if(op=="drift"){
            int rev=edit.Revision;
            var angles=o.GetProperty("angles").EnumerateArray().Select(a=>new Camera(Get(a,"assetId"),Int(a,"offsetFrames")??0)).ToArray();
            var readings=await CameraSync.Drift(Doc,angles,lifetime.Token);
            Require(edit.Revision==rev,"Project changed during analysis.");
            return Mcp.Text(new{revision=rev,reference=angles[0].AssetId,readings});
        }
        if(op=="sync"){
            int rev=edit.Revision;
            var ids=o.GetProperty("angles").EnumerateArray().Select(a=>Get(a,"assetId")).ToArray();
            var match=await CameraSync.Match(Doc,ids,lifetime.Token);
            Require(edit.Revision==rev,"Project changed during sync.");
            return Mcp.Text(new{revision=rev,match.Angles,match.Scores});
        }
        if(op=="preview"){
            var snapshot=Doc;int rev=edit.Revision;
            var c=snapshot.Find(id);
            Require(c.Angles.Length>0,"Choose a multicam clip.");
            List<object> content=[];
            for(int i=0;i<c.Angles.Length;i++){
                var png=await AngleImage(snapshot,c,i,at);
                content.Add(new{type="text",text=$"Camera {i+1} · {snapshot.Source(c.Angles[i].AssetId).Name} · frame {at} · revision {rev}"});
                content.Add(new{type="image",mimeType="image/png",data=Convert.ToBase64String(png)});
            }
            return new{content};
        }
        if(op!="list"){
            var p=Doc.Clone();
            Clip c;
            switch(op){
                case "create":
                    var cams=o.GetProperty("angles").EnumerateArray().Select(a=>new Camera(Get(a,"assetId"),Int(a,"offsetFrames")??0)).ToArray();
                    c=p.MakeCameras(cams,Int(o,"angle")??1,at,Int(o,"lengthFrames"),Opt(o,"track"),Int(o,"audioAngle")??0,Opt(o,"audioTrack"));break;
                case "cut":case "switch":
                    c=p.SwitchCamera(p.Find(id),o.GetProperty("angle").GetInt32(),at,op=="cut");break;
                case "flatten":
                    c=p.Find(id);Require(c.Angles.Length>0,"Choose a multicam clip.");c.Angles=[];break;
                default:throw new ArgumentException("Unknown multicam action.");
            }
            id=c.Id;
            edit.Commit("Multicam · "+op,p,id);
            Seek(op=="switch"||op=="flatten"?c.Start:at);TimelineView.Follow();
        }
        return Mcp.Text(new{edit.Revision,clipId=id,clips=Doc.Clips.Where(c=>c.Angles.Length>0).Select(c=>new{
            c.Id,c.Start,c.Length,c.Track,c.Angles,angle=Array.FindIndex(c.Angles,x=>x.AssetId==c.Media)+1})});
    }
}
