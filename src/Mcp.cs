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
        var startFrame=Field("integer","Zero-based start at 30 fps.");
        var lengthFrames=Field("integer","Duration in frames, minimum 1.");
        var track=Choices(Project.Tracks);
        var ratio=Choices(Project.Ratios);
        var op=Obj(new{
            op=Choices("add","title","update","split","delete","mute","format","remove_asset"),
            clipId,assetId,track,startFrame,lengthFrames,ratio,
            sourceSeconds=Field("number","In-point in source seconds."),
            speed=Field("number","0.25–4. On update set lengthFrames too if required."),
            gain=Field("number","Audio multiplier 0–3, zero silences the clip."),
            zoom=Field("number","0.1–4, 1 fits video inside the canvas."),
            x=Field("number","-1 to 1, center offset in half canvas widths."),
            y=Field("number","-1 to 1, center offset in half canvas heights."),
            opacity=Field("number","0–1"), saturation=Field("number","0–3"),brightness=Field("number","-0.5 to 0.5"),
            fadeIn=Field("integer","Fade length in frames, 0–1800."),fadeOut=Field("integer","Fade length in frames, 0–1800."),
            text=Field("string","Title text (1–500 characters)."),color=Field("string","Title #RRGGBB"),size=Field("integer","Title size 12–260 at 1080p"),
            backdrop=Field("boolean","Rounded dark background for a title."),serif=Field("boolean","Georgia instead of Segoe UI Bold."),
            ripple=Field("boolean","Close the gap on the deleted clip's track."),
            muted=Field("boolean","Hide and silence this entire track.")
        },"op");
        return [
            Tool("frame_launch","Start the local FRAME desktop editor or focus its window.",Obj(new{})),
            Tool("frame_status","Read the live project, media, track settings, clips, playhead, revision and export status. Start and length are frames at 30 fps. In is seconds.",Obj(new{}),true),
            Tool("frame_project","Create, open or save a .frame project. Save writes a new file under Studio/Projects. New/open require no unsaved changes. Pass path for open.",Obj(new{action=Choices("new","open","save","example"),name,path=Field("string","Absolute local .frame path."),ratio,revision=rev},"action")),
            Tool("frame_import","Import local video, audio or stills. Set append=true to also place in order on V1 or A1.",Obj(new{paths=new{type="array",items=new{type="string"},minItems=1,maxItems=32},append=Field("boolean","Also append to timeline."),revision=rev},"paths")),
            Tool("frame_edit","Apply operations atomically as one undo step. Add uses assetId, title uses text, update/split/delete use clipId. Split at startFrame. Mute needs track and muted, format needs ratio. Times are integer frames. V2 overlays V1, T holds titles, A1/A2 mix audio. Same-track overlaps rejected.",Obj(new{operations=new{type="array",items=op,minItems=1,maxItems=150},revision=rev},"operations")),
            Tool("frame_history","Undo or redo one timeline change.",Obj(new{action=Choices("undo","redo"),revision=rev},"action")),
            Tool("frame_preview","Inspect rendered PNG frames from the timeline or an imported visual asset. Provide up to 6 frame numbers, default playhead. Does not move playback.",Obj(new{frames=new{type="array",items=new{type="integer"},minItems=1,maxItems=6},assetId}),true),
            Tool("frame_transport","Seek, play, pause or select a clip in the editor.",Obj(new{action=Choices("seek","play","pause","select"),startFrame,clipId},"action")),
            Tool("frame_speech","Run a local background job on one clip with audio. transcribe and silence only analyze. captions inserts editable titles on T. trim removes quiet ranges and ripples only that track. Poll status to retrieve timeline frame ranges and transcript. Changes abort if revision changes.",Obj(new{action=Choices("transcribe","captions","silence","trim","status","cancel"),clipId,language=Field("string","auto or two-letter speech language code, such as en or ar."),threshold=Field("integer","Silence threshold in dB, -65 to -15. Default -35."),minimum=Field("number","Minimum silence duration in seconds, 0.2 to 10. Default 0.5."),revision=rev},"action")),
            Tool("frame_export","Start an asynchronous H.264/AAC MP4 render in Studio/Exports. Output filename must be new. Check frame_status for progress.",Obj(new{name,height=new{type="integer",@enum=new[]{720,1080,2160}},encoder=Choices("nvidia","cpu"),revision=rev},"name")),
            Tool("frame_cancel_export","Cancel the active render and discard its partial file.",Obj(new{}))
        ];
    }
    static async Task<object> Call(JsonElement request)
    {
        try
        {
            var tool=request.GetProperty("name").GetString();
            var msg=JsonSerializer.Serialize(request,Json);
            if(tool=="frame_launch")
            {
                try{return JsonSerializer.Deserialize<JsonElement>(await Bridge.Send(msg,150));}
                catch(InvalidOperationException)
                {
                    Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"FRAME.exe")){UseShellExecute=true,WorkingDirectory=AppContext.BaseDirectory});
                    return JsonSerializer.Deserialize<JsonElement>(await Bridge.Send(msg,20000));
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
                            capabilities=new{tools=new{listChanged=false}},serverInfo=new{name="frame",version="0.1.0"},
                            instructions="Use frame_launch, then frame_status. Check revision before editing. Time units are frames at 30 fps. Use frame_preview to check edits."};break;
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
