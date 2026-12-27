// SPDX-License-Identifier: MPL-2.0
using System.IO.Pipes;
using System.Text;
using static Frame.Format;

namespace Frame;

public static class Bridge
{
    static readonly UTF8Encoding Utf8=new(false);
    public static readonly string Pipe="FrameStudio-"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
        Encoding.UTF8.GetBytes(AppContext.BaseDirectory.ToLowerInvariant()+System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value)))[..20];
    public static async Task<string> Send(string message,int timeout=1800)
    {
        using var stream=new NamedPipeClientStream(".",Pipe,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        using var ct=new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try{await stream.ConnectAsync(timeout,ct.Token);}
        catch(TimeoutException){throw new InvalidOperationException("FRAME isn't running. Use frame_launch or open FRAME.exe.");}
        using var reader=new StreamReader(stream,Utf8);
        using var writer=new StreamWriter(stream,Utf8){AutoFlush=true};
        await writer.WriteLineAsync(message);
        return await reader.ReadLineAsync(ct.Token)??throw new IOException("FRAME disconnected.");
    }
    public static async Task Listen(Func<JsonElement,Task<object>> handle,CancellationToken ct)
    {
        while(!ct.IsCancellationRequested)
        {
            try
            {
                await using var pipe=new NamedPipeServerStream(Pipe,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(ct);
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(90));
                using var reader=new StreamReader(pipe,Utf8);
                using var writer=new StreamWriter(pipe,Utf8){AutoFlush=true};
                string? line=await reader.ReadLineAsync(timeout.Token);
                if(line==null)continue;
                string response;
                try
                {
                    Require(line.Length<=1000000,"Request too large.");
                    using var msg=JsonDocument.Parse(line);
                    var result=await handle(msg.RootElement);
                    response=JsonSerializer.Serialize(result,Json);
                }
                catch(Exception ex){response=JsonSerializer.Serialize(Mcp.Error(ex.Message),Json);}
                await writer.WriteLineAsync(response);
            }
            catch(OperationCanceledException)when(ct.IsCancellationRequested){return;}
            catch(Exception){await Task.Delay(150);}
        }
    }
}

public static class Mcp
{
    static object Field(string type,string description)=>new{type,description};
    static object Choices(params string[] options)=>new{type="string",@enum=options};
    static object Obj(object properties,params string[] required)=>new{type="object",properties,required,additionalProperties=false};
    static object Tool(string name,string description,object inputSchema,bool read=false)=>new{name,description,inputSchema,
        annotations=new{readOnlyHint=read,destructiveHint=false,openWorldHint=false}};
    public static object Error(string message)=>new{isError=true,content=new[]{new{type="text",text=message}}};
    public static object Text(object value)=>new{content=new[]{new{type="text",text=JsonSerializer.Serialize(value,Json)}}};
    static object[] Catalog()
    {
        var rev=Field("integer","Optional expected revision from frame_status. Rejects stale changes.");
        var clipId=Field("string","Existing clip ID.");
        var assetId=Field("string","Imported asset ID.");
        var name=Field("string","Simple file or project name without extension.");
        var startFrame=Field("integer","Zero-based start at the sequence rate.");
        var lengthFrames=Field("integer","Duration in frames, minimum 1.");
        var track=Field("string","Track ID from project.tracks.");
        var ratio=Choices(Project.Ratios);
        var fps=new{type="integer",@enum=Project.Rates};
        var shortEdge=new{type="integer",@enum=Project.Sizes};
        var property=Choices(Motion.Parameters.Select(p=>p.Name).ToArray());
        var ease=Choices(Motion.Easings);
        var frame=Field("integer","Local frame index relative to the clip start, beginning at 0.");
        var control=Field("number","Custom Bézier control value. X is 0–1. Y is -2 to 3.");
        var motionOp=Obj(new{
            op=Choices("key","moveKey","removeKey","clearKeys","effect","clearEffect","preset","resetEffects","transition"),
            clipId,property,frame,value=Field("number","Parameter value. See frame_motion_info for ranges."),ease,
            toFrame=Field("integer","Local destination frame for moveKey."),x1=control,y1=control,x2=control,y2=control,
            preset=Choices(Motion.Presets),style=Choices(Motion.Transitions),lengthFrames
        },"op","clipId");
        var box=Obj(new{left=Field("number","Normalized left edge."),top=Field("number","Normalized top edge."),width=Field("number","Fraction of canvas width."),height=Field("number","Fraction of canvas height.")},"left","top","width","height");
        var op=Obj(new{
            op=Choices("add","title","update","duplicate","split","delete","mute","format","remove_asset"),
            clipId,assetId,track,startFrame,lengthFrames,ratio,
            sourceSeconds=Field("number","In-point in source seconds."),
            speed=Field("number","0.25–4. On update set lengthFrames too if required."),
            gain=Field("number","Audio multiplier 0–3, zero silences the clip."),
            zoom=Field("number","0.1–4, 1 fits video inside the canvas."),
            x=Field("number","-1 to 1, center offset in half canvas widths."),
            y=Field("number","-1 to 1, center offset in half canvas heights."),
            opacity=Field("number","0–1"), saturation=Field("number","0–3"),brightness=Field("number","-0.5 to 0.5"),
            fadeIn=Field("integer","Fade length in frames, up to 60 seconds."),fadeOut=Field("integer","Fade length in frames, up to 60 seconds."),
            text=Field("string","Title text (1–500 characters)."),color=Field("string","Title #RRGGBB"),size=Field("integer","Title size 12–260 at 1080p"),
            backdrop=Field("boolean","Rounded dark background for a title."),serif=Field("boolean","Georgia instead of Segoe UI Bold."),
            ripple=Field("boolean","Close the gap on the deleted clip's track."),
            muted=Field("boolean","Hide and silence this entire track.")
        },"op");
        return [
            Tool("frame_bins","List bins and assets, create under parentId, reparent binId (omit parentId for root), select includes descendants, rename with name, delete a bin (keeps assets), move assetIds to binId or omit it to unfile. Select filters Media by optional binId (offline, loose or omit for all) and search. New imports go to the selected real bin.",Obj(new{action=Choices("list","create","rename","move","delete","select","reparent"),parentId=Field("string","Parent bin"),binId=Field("string","Bin ID"),name,assetIds=new{type="array",items=assetId},search=Field("string","Filename substring"),revision=rev},"action")),
            Tool("frame_relink","Inspect missing media with status. Replace one assetId using an absolute local file path or match offline filenames in a local folder path. Validates all trims and angles before one undoable commit. Detaches affected proxies.",Obj(new{action=Choices("status","replace","folder"),assetId,recursive=Field("boolean","Search subfolders on folder relink"),path=Field("string","Absolute file or folder path"),revision=rev},"action")),
            Tool("frame_proxy","Generate for video assetId or batch assetIds (up to 256 distinct videos, one undo step). Poll job.state using status or cancel. Retry restarts the last failed or cancelled batch in this open project with its original size. Attach an existing proxy path, detach without deleting, or enable proxy previews project-wide with enabled. Export requires originals.",Obj(new{action=Choices("status","generate","attach","detach","enable","cancel","retry"),assetId,assetIds=new{type="array",minItems=1,maxItems=256,items=assetId},path=Field("string","Local proxy file"),enabled=Field("boolean","Use proxies for preview"),maxEdge=new{type="integer",@enum=new[]{640,960,1280}},revision=rev},"action")),
            Tool("frame_nest","Create from clipIds and name in the parent. Linked partners follow. Open by nestId to edit with regular tools, then close to return. Place repeated instances, unpack one clipId onto original tracks, rename, resize or remove an unused child. Up to eight nested levels. Close goes back one timeline. Shared track settings.",Obj(new{action=Choices("list","create","open","close","place","unpack","rename","resize","remove"),nestId=Field("string","Child sequence ID"),name,clipIds=new{type="array",items=clipId},clipId,startFrame,lengthFrames,track,revision=rev},"action")),
            Tool("frame_multicam","Sync takes angles and returns suggested offsets and correlation scores from original audio. Pass returned angles to create or drift. Drift compares the first and last 10 seconds of at least 20 shared seconds against camera 1 without changing timing. Live opens the playing grid for clipId. Use liveStatus, liveFrame, cut or stop while it is open. Create with 2–8 video angles and optional nonnegative source offsets in sequence frames. Angle numbers start at 1. audioAngle places separate continuous sound, default 0 silent. Preview synchronized PNGs at startFrame or playhead. Cut splits selected clipId and changes its right side. Switch changes a whole segment. Flatten retains the current camera.",Obj(new{action=Choices("list","sync","drift","live","liveStatus","liveFrame","stop","create","preview","cut","switch","flatten"),clipId,angles=new{type="array",minItems=2,maxItems=8,items=Obj(new{assetId,offsetFrames=Field("integer","Source frames to skip at sync point")},"assetId")},angle=Field("integer","Camera number"),audioAngle=Field("integer","Master audio camera or 0"),audioTrack=track,track,startFrame,lengthFrames,revision=rev},"action")),
            Tool("frame_sequence","Read settings with status. Set fps, ratio or shortEdge (default export pixels). Match picks nearest presets for a video assetId. Rate changes retime existing cuts, keys and markers in one undo step. Refresh frame_status after changes.",Obj(new{action=Choices("status","set","match"),fps,ratio,shortEdge,assetId,revision=rev},"action")),
            Tool("frame_monitors","Read monitor status or set layout (dual or single) and keyboard focus (source or program). Open Source with frame_source. Compare returns two PNGs at current Source and Program heads without seeking. Source must be visual.",Obj(new{action=Choices("status","set","compare"),layout=Choices("dual","single"),focus=Choices("source","program"),revision=rev},"action")),
            Tool("frame_engine","Read renderer, GPU, cache, playback stats and warm job status. Configure session mode auto, gpu (requires hardware) or cpu for motion compositing. Basic projects use FFmpeg. Encoding is independent. Configure clears the cache. Warm pre-renders 1–240 playback frames asynchronously from startFrame or playhead. Poll status, cancel warm jobs or clear cache. Changes do not edit the project.",Obj(new{action=Choices("status","configure","warm","cancel","clear"),mode=Choices("auto","cpu","gpu"),cacheMB=Field("integer","0–1024 MiB. Zero disables caching."),readAhead=Field("integer","1–24 playback frames."),startFrame,lengthFrames,revision=rev},"action")),
            Tool("frame_source","Open assetId, seek by frame, play/pause, markIn or markOut at frame or source head, clear marks, patch targets or insert/overwrite at timeline startFrame (default playhead). Inclusive inFrame/outFrame at the sequence rate. Both creates a linked pair. Set assetId on writes to guard the open source. Use frame_preview with assetId for PNGs.",Obj(new{action=Choices("open","status","seek","play","pause","markIn","markOut","clear","patch","insert","overwrite","close"),assetId,frame,inFrame=frame,outFrame=frame,startFrame,mode=Choices("both","video","audio"),videoTrack=track,audioTrack=track,revision=rev},"action")),
            Tool("frame_tracks","List tracks or edit track order, name, mute and sync lock. Add needs kind. Other changes need track. Sync and mute require enabled. Remove empty tracks only. Up/down reorder within type.",Obj(new{action=Choices("list","add","up","down","rename","remove","sync","mute"),track,kind=Choices("video","audio"),name=Field("string","Track label up to 40 characters."),enabled=Field("boolean","Set the flag."),revision=rev},"action")),
            Tool("frame_link","Separate embedded audio to audioTrack and link it, link aligned video and audio via clipId and otherClipId, or unlink. Unlink keeps sound on the audio track.",Obj(new{action=Choices("separate","link","unlink"),clipId,otherClipId=clipId,audioTrack=track,revision=rev},"action","clipId")),
            Tool("frame_precision","One undoable precision edit. marker/unmark at startFrame with optional label. roll, slide, slip, ripple use clipId and signed frames (slip in source frames at the sequence rate). roll and ripple change the right cut. stretch sets absolute frame duration. insert/overwrite use assetId, sourceSeconds, startFrame, track and positive frames. lift/extract remove that range. Linked partners follow. Sync locks follow insert, extract and ripple. Global markers stay fixed.",Obj(new{action=Choices(MainWindow.Actions),clipId,track,assetId,startFrame,frames=Field("integer","Offset or duration."),label=Field("string","Marker label up to 100 characters."),sourceSeconds=Field("number","Source in-point."),revision=rev},"action")),
            Tool("frame_motion_info","List supported effect and keyframe properties, ranges, easing curves, presets and transitions. With clipId, inspect curves and evaluated values at a clip-local frame.",Obj(new{clipId,frame}),true),
            Tool("frame_motion","Apply one undoable batch. key sets property/frame/value with outgoing ease and optional Bézier x1,y1,x2,y2. moveKey needs toFrame. removeKey removes one. clearKeys omits property for all. effect sets a static property/value, overridden by keys. clearEffect resets it and its keys. preset sets a base look. transition sets the incoming style, lengthFrames (1–300) and ease. none removes it. Positions and times are relative to the clip.",Obj(new{operations=new{type="array",items=motionOp,minItems=1,maxItems=1000},revision=rev},"operations")),
            Tool("frame_track","Track a region of a video. reference returns the isolated clip PNG at timeline startFrame. start takes clipId, box in normalized canvas coordinates, optional timeline startFrame and lengthFrames (2–1800). Modes analyze, blur, label or follow. follow replaces X/Y keys in the range on targetClipId (T or video). Poll status or cancel. apply reuses an analyze result on the same revision. Check partial results for target loss.",Obj(new{action=Choices("reference","start","status","apply","cancel"),mode=Choices("analyze","blur","label","follow"),clipId,box,startFrame,lengthFrames,targetClipId=clipId,text=Field("string","New label text."),dx=Field("number","Label offset in half-widths."),dy=Field("number","Label offset in half-heights."),strength=Field("number","Blur strength 1–80."),includePoints=Field("boolean","Request full tracked path on status."),revision=rev},"action")),
            Tool("frame_licenses","Read the FRAME license, release source URL, and external FFmpeg installation status without launching the editor. Installed means both executables exist. Run the installer with -VerifyOnly to check integrity.",Obj(new{}),true),
            Tool("frame_launch","Start the local FRAME desktop editor or focus its window.",Obj(new{})),
            Tool("frame_status","Read the live project, media, track settings, clips, playhead, revision, recovery and export status. Start and length are frames at the sequence rate. In is seconds.",Obj(new{}),true),
            Tool("frame_project","Create, open or save a .frame project. Save writes a new file under Studio/Projects. New/open require no unsaved changes. Use showcase for Adrift or example for Afterglow.",Obj(new{action=Choices("new","open","save","example","showcase"),name,path=Field("string","Absolute local .frame path."),ratio,fps,shortEdge,revision=rev},"action")),
            Tool("frame_import","Import local video, audio or stills. Set append=true to also place in order on the default video or audio track.",Obj(new{paths=new{type="array",items=new{type="string"},minItems=1,maxItems=32},append=Field("boolean","Also append to timeline."),revision=rev},"paths")),
            Tool("frame_edit","Apply operations atomically as one undo step. Add uses assetId, title uses text, update/split/delete use clipId. Split at startFrame. Mute needs track and muted, format needs ratio. Times are integer frames. Tracks are ordered top first. T holds titles. Linked timing, split, duplicate and delete affect both clips. Same-track overlaps rejected.",Obj(new{operations=new{type="array",items=op,minItems=1,maxItems=150},revision=rev},"operations")),
            Tool("frame_history","Undo or redo one timeline change.",Obj(new{action=Choices("undo","redo"),revision=rev},"action")),
            Tool("frame_preview","Inspect rendered PNG frames from the timeline or an imported visual asset. Provide up to 6 frame numbers, default playhead. Does not move playback.",Obj(new{frames=new{type="array",items=new{type="integer"},minItems=1,maxItems=6},assetId}),true),
            Tool("frame_transport","Seek, play, pause or select a clip in the editor.",Obj(new{action=Choices("seek","play","pause","select"),startFrame,clipId},"action")),
            Tool("frame_speech","Run a local background job on one clip with audio. transcribe and silence only analyze. captions inserts editable titles on T. trim removes quiet ranges and ripples linked and sync-locked tracks. Poll status to retrieve timeline frame ranges and transcript. Changes abort if revision changes.",Obj(new{action=Choices("transcribe","captions","silence","trim","status","cancel"),clipId,language=Field("string","auto or two-letter speech language code, such as en or ar."),threshold=Field("integer","Silence threshold in dB, -65 to -15. Default -35."),minimum=Field("number","Minimum silence duration in seconds, 0.2 to 10. Default 0.5."),revision=rev},"action")),
            Tool("frame_export","Start an asynchronous H.264/AAC MP4 render in Studio/Exports. Output filename must be new. Height overrides the sequence short edge. Check frame_status for progress.",Obj(new{name,height=new{type="integer",@enum=new[]{720,1080,2160}},encoder=Choices("nvidia","cpu"),revision=rev},"name")),
            Tool("frame_cancel_export","Cancel the active render and discard its partial file.",Obj(new{}))
        ];
    }
    static async Task<object> Call(JsonElement request)
    {
        try
        {
            var tool=request.GetProperty("name").GetString();
            if(tool=="frame_licenses")return Text(Licensing.Report());
            if(tool=="frame_launch"&&!Licensing.Installed)return Error(Licensing.Setup);
            var msg=JsonSerializer.Serialize(request,Json);
            if(tool=="frame_launch")
            {
                try{return JsonSerializer.Deserialize<JsonElement>(await Bridge.Send(msg,150));}
                catch(InvalidOperationException)
                {
                    Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"FRAME.exe")){UseShellExecute=true,WorkingDirectory=AppContext.BaseDirectory});
                    return JsonSerializer.Deserialize<JsonElement>(await Bridge.Send(msg,75000));
                }
            }
            return JsonSerializer.Deserialize<JsonElement>(await Bridge.Send(msg));
        }
        catch(Exception ex){return Error(ex.Message);}
    }
    public static async Task<int> Run()
    {
        using var input=new StreamReader(Console.OpenStandardInput(),new UTF8Encoding(false));
        using var output=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true,NewLine="\n"};
        while(await input.ReadLineAsync() is {} line)
        {
            object? id=null;
            try
            {
                using var json=JsonDocument.Parse(line);
                var msg=json.RootElement;
                if(!msg.TryGetProperty("id",out var ident))continue;
                id=ident.Clone();
                object? result=null;
                switch(msg.GetProperty("method").GetString())
                {
                    case "initialize":
                        string? requested=msg.GetProperty("params").GetProperty("protocolVersion").GetString();
                        result=new{protocolVersion=requested is "2024-11-05" or "2025-03-26" or "2025-06-18" or "2025-11-25"?requested:"2025-11-25",
                            capabilities=new{tools=new{listChanged=false}},serverInfo=new{name="frame",version=Licensing.Version},
                            instructions="Use frame_launch, then frame_status. Check revision before editing. Inspect library.offline, editingNest and frame_multicam before replacing media or cutting. frame_source uses inclusive source marks. Read project.tracks and syncLocks before ripple edits. Use frame_status.fps for timeline and source frames. frame_motion keyframes are clip-local, frame_track uses timeline time. Inspect frame_motion_info for ranges and frame_preview for results."};break;
                    case "ping":result=new{};break;
                    case "tools/list":result=new{tools=Catalog()};break;
                    case "tools/call":result=await Call(msg.GetProperty("params"));break;
                }
                if(result==null)await output.WriteLineAsync(JsonSerializer.Serialize(new{jsonrpc="2.0",id,error=new{code=-32601,message="Method not found"}}));
                else await output.WriteLineAsync(JsonSerializer.Serialize(new{jsonrpc="2.0",id,result},Json));
            }
            catch(Exception ex)
            {
                await output.WriteLineAsync(JsonSerializer.Serialize(new{jsonrpc="2.0",id,error=new{code=ex is JsonException?-32700:-32602,message=ex.Message}}));
            }
        }
        return 0;
    }
}
