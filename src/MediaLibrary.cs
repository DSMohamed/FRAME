// SPDX-License-Identifier: MPL-2.0
using static Frame.Format;
namespace Frame;

public partial class MainWindow
{
    string? currentBin;
    string search="";
    bool VisibleAsset(Asset a)=>(currentBin switch{
        null=>true,"loose"=>a.BinId==null,"offline"=>!a.Online,_=>Doc.BinPath(a.BinId).Any(b=>b.Id==currentBin)
    })&&a.Name.Contains(search,StringComparison.OrdinalIgnoreCase);
    object LibraryInfo()=>new{currentBin,search,Doc.UseProxies,offline=Doc.Assets.Where(a=>!a.Online).Select(a=>a.Id),
        usingProxies=Doc.Assets.Where(a=>Doc.UseProxies&&a.ProxyReady).Select(a=>a.Id)};
    object MediaReport()=>new{edit.Revision,library=LibraryInfo(),Doc.Bins,visible=Doc.Assets.Where(VisibleAsset).Select(a=>a.Id),
        assets=Doc.Assets.Select(a=>new{a.Id,a.Name,a.BinId,a.Path,a.Online,a.ProxyPath,a.ProxyReady,
            preview=Doc.UseProxies&&a.ProxyReady?"proxy":a.Online?"original":"offline"})};

    object BinCommand(JsonElement o)
    {
        string op=Get(o,"action");
        string? id=Opt(o,"binId");
        string? parent=Opt(o,"parentId");
        var bin=Doc.Bins.Find(b=>b.Id==id);
        if(op=="select"){
            Require(id is null or "offline" or "loose"||bin!=null,"Unknown bin.");
            currentBin=id;search=Opt(o,"search")??"";RenderBin();
        }else if(op!="list"){
            var p=Doc.Clone();
            switch(op){
                case "create":
                    id=Id();p.Bins.Add(new(id,Get(o,"name").Trim(),parent));break;
                case "reparent":
                    Require(bin!=null,"Choose a bin.");
                    p.Bins[p.Bins.IndexOf(bin!)]=bin! with {ParentId=parent};break;
                case "rename":
                    Require(bin!=null,"Choose a bin.");
                    p.Bins[p.Bins.IndexOf(bin!)]=bin! with {Name=Get(o,"name").Trim()};break;
                case "move":
                    Require(id==null||bin!=null,"Unknown bin.");
                    var ids=o.GetProperty("assetIds").EnumerateArray().Select(x=>x.GetString()).ToArray();
                    Require(ids.Length is >=1 and <=2048,"Choose assets to move.");
                    foreach(string? key in ids){
                        var a=p.Source(key);p.Assets[p.Assets.IndexOf(a)]=a with {BinId=id};
                    }
                    break;
                case "delete":
                    Require(bin!=null,"Choose a bin.");p.Bins.Remove(bin!);
                    p.Bins=p.Bins.Select(b=>b.ParentId==id?b with {ParentId=bin!.ParentId}:b).ToList();
                    p.Assets=p.Assets.Select(a=>a.BinId==id?a with {BinId=bin!.ParentId}:a).ToList();break;
                default:throw new ArgumentException("Unknown bin action.");
            }
            edit.Commit("Bin · "+op,p);
        }
        return Mcp.Text(new{binId=id,report=MediaReport()});
    }
    async Task<object> RelinkCommand(JsonElement o)
    {
        string op=Get(o,"action");
        if(op=="status")return Mcp.Text(MediaReport());
        Require(op is "replace" or "folder","Choose replace or folder.");
        string path=Local(Get(o,"path"));
        int revision=edit.Revision;
        var p=Doc.Clone();
        var matches=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        if(op=="folder"){
            var missing=p.Assets.Where(a=>!a.Online).Select(a=>a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            bool recurse=Flag(o,"recursive")==true;
            await Task.Run(()=>{
                var options=new EnumerationOptions{RecurseSubdirectories=recurse,AttributesToSkip=FileAttributes.ReparsePoint,
                    IgnoreInaccessible=false,MaxRecursionDepth=32};
                foreach(string candidate in Directory.EnumerateFiles(path,"*",options)){
                    lifetime.Token.ThrowIfCancellationRequested();
                    string file=Path.GetFileName(candidate);
                    if(missing.Contains(file))Require(matches.TryAdd(file,candidate),"Duplicate matches for "+file+". Choose a narrower folder.");
                }
            });
        }
        Asset[] targets=op=="replace"?[p.Source(Get(o,"assetId"))]:p.Assets.Where(a=>!a.Online&&matches.ContainsKey(a.Name)).ToArray();
        Require(targets.Length>0,"No matching offline filenames in this folder.");
        if(op=="folder")Require(targets.DistinctBy(a=>a.Name,StringComparer.OrdinalIgnoreCase).Count()==targets.Length,
            "Ambiguous offline filenames. Relink each file individually.");
        foreach(var a in targets){
            var file=op=="replace"?path:matches[a.Name];
            var replacement=await Media.Probe(file,lifetime.Token);
            Require(a.Kind==replacement.Kind&&(!a.Audio||replacement.Audio),"Replacement must preserve media type and required sound.");
            p.Assets[p.Assets.IndexOf(a)]=replacement with {Id=a.Id,BinId=a.BinId};
        }
        Require(revision==edit.Revision&&!closing,"Project changed during relink. Try again.");
        edit.Commit($"Relinked {targets.Length} file(s)",p);
        return Mcp.Text(MediaReport());
    }

    string proxyState="idle",proxyError="";
    string? proxyAsset;
    double proxyProgress;
    Task? proxyTask;
    CancellationTokenSource? proxyStop;
    bool proxyBusy=>proxyTask is {IsCompleted:false};
    string[] proxyQueue=[];
    int prepared,proxyEdge,proxyEpoch;
    bool CanRetryProxy=>!proxyBusy&&proxyQueue.Length>0&&proxyState is "cancelled" or "error";
    void ResetProxyQueue()
    {
        proxyEpoch++;
        proxyStop?.Cancel();
        proxyQueue=[];proxyAsset=null;proxyError="";proxyState="idle";
        prepared=proxyEdge=0;proxyProgress=0;
    }
    object ProxyStatus()=>new{state=proxyState,error=proxyError,progress=proxyProgress,assetId=proxyAsset,queue=proxyQueue,prepared,maxEdge=proxyEdge,canRetry=CanRetryProxy,edit.Revision,Doc.UseProxies};
    async Task<Asset> CheckProxy(Asset a,string path,long stamp,CancellationToken ct)
    {
        Require(!string.Equals(path,a.Path,StringComparison.OrdinalIgnoreCase),"Choose a different video for the proxy.");
        var proxy=await Media.Probe(path,ct);
        ct.ThrowIfCancellationRequested();
        Require(proxy.Kind=="video"&&(!a.Audio||proxy.Audio)&&Math.Abs(proxy.Duration-a.Duration)<=Math.Max(.1,1d/Doc.Fps)
            &&Math.Abs((double)proxy.Width*a.Height/(a.Width*1d*proxy.Height)-1)<.025,
            "Proxy must match video shape, duration and required sound.");
        Require(!closing&&(!a.Online||File.GetLastWriteTimeUtc(a.Path).Ticks==stamp),"Proxy source changed.");
        return a with {ProxyPath=path,ProxyStamp=stamp};
    }
    // Commit once against the latest timeline. Unrelated cuts and bin moves are safe.
    async Task GenerateProxies(Asset[] videos,int size,CancellationToken ct)
    {
        int epoch=proxyEpoch;
        var paths=new List<string>();
        var updates=new Dictionary<string,Asset>();
        string dir=Path.Combine(Storage.Root,"Proxies");
        try{
            var stamps=videos.Select(a=>File.GetLastWriteTimeUtc(a.Path).Ticks).ToArray();
            Directory.CreateDirectory(dir);
            foreach(var a in videos){
                ct.ThrowIfCancellationRequested();
                proxyAsset=a.Id;
                string path=Path.Combine(dir,Id()+".mp4");
                paths.Add(path);
                long stamp=stamps[prepared];
                int edge=Math.Min(size,Math.Max(a.Width,a.Height));
                string scale=$"scale={edge}:{edge}:force_original_aspect_ratio=decrease:force_divisible_by=2:reset_sar=1";
                await Media.Run(["-v","error","-nostdin","-n","-protocol_whitelist","file","-i",a.Path,"-map","0:V:0","-map","0:a:0?",
                    "-vf",scale,"-c:v","libx264","-threads","4","-preset","veryfast","-crf","22","-g","12","-pix_fmt","yuv420p",
                    "-c:a","aac","-ar","48000","-b:a","160k","-progress","pipe:1","-nostats",path],ct,progress:line=>{
                        if(epoch==proxyEpoch&&line.StartsWith("out_time_us=")&&long.TryParse(line[12..],out var us))
                            proxyProgress=(prepared+Math.Clamp(us/1e6/a.Duration,0,.99))/videos.Length;
                    });
                updates.Add(a.Id,await CheckProxy(a,path,stamp,ct));
                proxyProgress=++prepared/(double)videos.Length;
            }
            ct.ThrowIfCancellationRequested();
            edit.Change($"Attached {prepared} proxy file(s)",p=>{
                foreach(var old in videos){
                    var current=p.Source(old.Id);
                    var update=updates[old.Id];
                    Require(current==(old with {BinId=current.BinId})&&current.Online&&update.ProxyReady,"Proxy target changed. Retry the batch.");
                    p.Assets[p.Assets.IndexOf(current)]=update with {BinId=current.BinId};
                }
            });
            proxyState="complete";proxyProgress=1;
        }catch(Exception e){
            foreach(string file in paths)try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
            if(epoch!=proxyEpoch){if(!closing)RenderBin();return;}
            proxyState=ct.IsCancellationRequested?"cancelled":"error";
            proxyError=ct.IsCancellationRequested?"Proxy cancelled.":e.Message;
            if(!closing)Status(proxyError,true);
        }
        if(!closing)RenderBin();
    }
    async Task<object> ProxyCommand(JsonElement o)
    {
        string op=Get(o,"action");
        if(op=="cancel")proxyStop?.Cancel();
        else if(op=="enable"){
            bool enable=Flag(o,"enabled")??throw new ArgumentException("Specify enabled.");
            edit.Change(enable?"Proxy previews enabled":"Original previews enabled",p=>p.UseProxies=enable);
        }else if(op!="status"){
            Require(!proxyBusy,"Wait for the current proxy job or cancel it.");
            if(op is "generate" or "retry"){
                if(op=="retry"){
                    Require(CanRetryProxy,"No failed or cancelled batch in this project.");
                    Require(!o.TryGetProperty("assetId",out _)&&!o.TryGetProperty("assetIds",out _)&&!o.TryGetProperty("maxEdge",out _),
                        "Retry reuses the previous IDs and size. Use generate to change them.");
                    o=Args(new{assetIds=proxyQueue,maxEdge=proxyEdge});
                }
                bool batch=o.TryGetProperty("assetIds",out var list);
                Require(!batch||Opt(o,"assetId")==null,"Use assetId or assetIds.");
                var videos=batch?list.EnumerateArray().Select(x=>Doc.Source(x.GetString())).ToArray():[Doc.Source(Get(o,"assetId"))];
                int edge=Int(o,"maxEdge")??960;
                Require(edge is 640 or 960 or 1280&&videos.Length is >=1 and <=256&&videos.All(a=>a.Kind=="video"&&a.Online)
                    &&videos.DistinctBy(a=>a.Id).Count()==videos.Length,"Choose 1–256 distinct online videos and a 640, 960 or 1280 pixel long edge.");
                proxyStop?.Dispose();proxyStop=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
                proxyEdge=edge;proxyState="running";proxyError="";prepared=0;proxyProgress=0;proxyQueue=videos.Select(a=>a.Id).ToArray();
                Status($"Creating proxies · {videos.Length} video(s)");
                proxyTask=GenerateProxies(videos,edge,proxyStop.Token);RenderBin();
            }else{
                var a=Doc.Source(Get(o,"assetId"));
                Require(a.Kind=="video","Choose a video.");
                if(op=="attach"){
                    int revision=edit.Revision;
                    var updated=await CheckProxy(a,Local(Get(o,"path")),File.GetLastWriteTimeUtc(a.Path).Ticks,lifetime.Token);
                    Require(revision==edit.Revision,"Project changed while attaching proxy.");
                    edit.Change("Attached proxy · "+a.Name,p=>p.Assets[p.Assets.IndexOf(a)]=updated);
                }else if(op=="detach"){
                    edit.Change("Detached proxy",p=>p.Assets[p.Assets.IndexOf(a)]=a with {ProxyPath=null,ProxyStamp=0});
                }else throw new ArgumentException("Unknown proxy action.");
            }
        }
        return Mcp.Text(new{job=ProxyStatus(),report=MediaReport()});
    }
}
