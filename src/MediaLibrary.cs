// SPDX-License-Identifier: MPL-2.0
using static Frame.Format;
namespace Frame;

public partial class MainWindow
{
    string? currentBin;
    string search="";
    bool VisibleAsset(Asset a)=>(currentBin switch{
        null=>true,"loose"=>a.BinId==null,"offline"=>!a.Online,_=>currentBin==a.BinId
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
        var bin=Doc.Bins.Find(b=>b.Id==id);
        if(op=="select"){
            Require(id is null or "offline" or "loose"||bin!=null,"Unknown bin.");
            currentBin=id;search=Opt(o,"search")??"";RenderBin();
        }else if(op!="list"){
            var p=Doc.Clone();
            switch(op){
                case "create":
                    id=Id();p.Bins.Add(new(id,Get(o,"name").Trim()));break;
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
                    p.Assets=p.Assets.Select(a=>a.BinId==id?a with {BinId=null}:a).ToList();break;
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
        Asset[] targets=op=="replace"?[p.Source(Get(o,"assetId"))]:p.Assets.Where(a=>!a.Online&&File.Exists(Path.Combine(path,a.Name))).ToArray();
        Require(targets.Length>0,"No matching offline filenames in this folder.");
        if(op=="folder")Require(targets.DistinctBy(a=>a.Name,StringComparer.OrdinalIgnoreCase).Count()==targets.Length,
            "Ambiguous offline filenames. Relink each file individually.");
        foreach(var a in targets){
            var file=op=="replace"?path:Path.Combine(path,a.Name);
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
    object ProxyStatus()=>new{state=proxyState,error=proxyError,progress=proxyProgress,assetId=proxyAsset,edit.Revision,Doc.UseProxies};
    async Task AttachProxy(Asset a,string path,int revision,long stamp,CancellationToken ct)
    {
        Require(!string.Equals(path,a.Path,StringComparison.OrdinalIgnoreCase),"Choose a different video for the proxy.");
        var proxy=await Media.Probe(path,ct);
        ct.ThrowIfCancellationRequested();
        Require(proxy.Kind=="video"&&(!a.Audio||proxy.Audio)&&Math.Abs(proxy.Duration-a.Duration)<=Math.Max(.1,1d/Doc.Fps)
            &&Math.Abs((double)proxy.Width*a.Height/(a.Width*1d*proxy.Height)-1)<.025,
            "Proxy must match video shape, duration and required sound.");
        Require(!closing&&revision==edit.Revision&&(!a.Online||File.GetLastWriteTimeUtc(a.Path).Ticks==stamp),
            "Source or project changed while preparing the proxy. Try again.");
        edit.Change("Attached proxy · "+a.Name,p=>p.Assets[p.Assets.IndexOf(a)]=a with {ProxyPath=path,ProxyStamp=stamp});
    }
    async Task GenerateProxy(Asset a,int size,CancellationToken ct)
    {
        int rev=edit.Revision;
        string dir=Path.Combine(Storage.Root,"Proxies"),path=Path.Combine(dir,Id()+".mp4");
        try{
            long stamp=File.GetLastWriteTimeUtc(a.Path).Ticks;
            Directory.CreateDirectory(dir);
            int edge=Math.Min(size,Math.Max(a.Width,a.Height));
            string scale=$"scale={edge}:{edge}:force_original_aspect_ratio=decrease:force_divisible_by=2:reset_sar=1";
            await Media.Run(["-v","error","-nostdin","-n","-protocol_whitelist","file","-i",a.Path,"-map","0:V:0","-map","0:a:0?",
                "-vf",scale,"-c:v","libx264","-threads","4","-preset","veryfast","-crf","22","-g","12","-pix_fmt","yuv420p",
                "-c:a","aac","-ar","48000","-b:a","160k","-progress","pipe:1","-nostats",path],ct,progress:line=>{
                    if(line.StartsWith("out_time_us=")&&long.TryParse(line[12..],out var us))
                        proxyProgress=Math.Clamp(us/1e6/a.Duration,0,.99);
                });
            await AttachProxy(a,path,rev,stamp,ct);
            proxyState="complete";proxyProgress=1;
        }catch(Exception e){
            proxyState=ct.IsCancellationRequested?"cancelled":"error";
            proxyError=ct.IsCancellationRequested?"Proxy cancelled.":e.Message;
            try{File.Delete(path);}catch(IOException){}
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
            var a=Doc.Source(Get(o,"assetId"));
            Require(a.Kind=="video","Choose a video.");
            switch(op){
                case "generate":
                    int edge=Int(o,"maxEdge")??960;
                    Require(edge is 640 or 960 or 1280 && a.Online,"Use an online video and a 640, 960 or 1280 pixel long edge.");
                    proxyStop?.Dispose();proxyStop=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
                    proxyState="running";proxyError="";proxyAsset=a.Id;proxyProgress=0;
                    Status("Creating proxy · "+a.Name);
                    proxyTask=GenerateProxy(a,edge,proxyStop.Token);RenderBin();break;
                case "attach":
                    await AttachProxy(a,Local(Get(o,"path")),edit.Revision,File.GetLastWriteTimeUtc(a.Path).Ticks,lifetime.Token);break;
                case "detach":
                    edit.Change("Detached proxy",p=>p.Assets[p.Assets.IndexOf(a)]=a with {ProxyPath=null,ProxyStamp=0});break;
                default:throw new ArgumentException("Unknown proxy action.");
            }
        }
        return Mcp.Text(new{job=ProxyStatus(),report=MediaReport()});
    }
}
