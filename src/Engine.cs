// SPDX-License-Identifier: MPL-2.0
using System.Runtime.CompilerServices;
namespace Frame;

// The editor commits cloned snapshots. A weak identity avoids retaining old
// projects in cache entries. Replacing a source also changes the media stamp.
static class Engine
{
    public static volatile string Mode="auto";
    public static int ReadAhead=8;
    public static long GpuFrames,CpuFrames;
    public static string Backend=>Mode!="cpu"&&NativeRenderer.Available?"d3d11":"cpu";
    public static string Route(Project p)=>Motion.Active(p.RenderView(false))?Backend:"ffmpeg";
    public static object Info(Project p)=>new{mode=Mode,backend=Backend,route=Route(p),
        adapter=NativeRenderer.Adapter,gpuAvailable=NativeRenderer.Available,error=NativeRenderer.Error,
        gpuFrames=Interlocked.Read(ref GpuFrames),cpuFrames=Interlocked.Read(ref CpuFrames),
        readAhead=ReadAhead,cache=FrameCache.Info()};
}

static class FrameCache
{
    public readonly record struct Snapshot(long Id,long Generation,int Stamp);
    readonly record struct Key(Snapshot Snapshot,int Frame,int Size,bool Raw);
    sealed record Entry(Key Key,byte[] Bytes);
    sealed class Identity {public readonly long Id=Interlocked.Increment(ref serial);}
    static readonly ConditionalWeakTable<object,Identity> ids=new();
    static readonly Dictionary<Key,LinkedListNode<Entry>> map=[];
    static readonly LinkedList<Entry> order=new();
    static readonly object gate=new();
    static long serial,generation,used,hits,misses,evictions,rawHits;
    public static int LimitMB {get;private set;}=256;
    const long MB=1024*1024;
    static readonly ConditionalWeakTable<Asset,System.Collections.Concurrent.ConcurrentDictionary<int,Project>> sources=new();
    public static Project Source(Asset asset,int fps,bool proxies)=>sources.GetOrCreateValue(asset).GetOrAdd(proxies?fps:-fps,_=>{
        var p=new Project{Fps=fps,UseProxies=proxies,Assets=[asset],Ratio=Project.NearestRatio(asset)};
        p.Insert(asset.Id);
        return p;
    });
    static long pressureClears;
    public static void PrepareExport()
    {
        // Make room for full-resolution surfaces, codecs and driver allocations.
        // Cache eviction alone only releases references, especially on the LOH.
        var info=GC.GetGCMemoryInfo();
        if(info.HighMemoryLoadThresholdBytes<=0||
           info.MemoryLoadBytes<info.HighMemoryLoadThresholdBytes*.88)return;
        Clear();
        Interlocked.Increment(ref pressureClears);
        GC.Collect(GC.MaxGeneration,GCCollectionMode.Aggressive,blocking:true,compacting:true);
    }
    public static Snapshot Capture(Project p)
    {
        long epoch=Interlocked.Read(ref generation);
        var hash=new HashCode();
        hash.Add(Engine.Mode);
        hash.Add(NativeRenderer.Error);
        foreach(var asset in p.Assets)
        {
            var f=new FileInfo(p.UseProxies&&asset.ProxyReady?asset.ProxyPath!:asset.Path);
            hash.Add(f.FullName);
            if(f.Exists){hash.Add(f.LastWriteTimeUtc.Ticks);hash.Add(f.Length);}
            else hash.Add(-1L);
        }
        return new(ids.GetValue(p,_=>new Identity()).Id,epoch,hash.ToHashCode());
    }
    public static void Clear(int? limit=null)
    {
        lock(gate){
            if(limit!=null)LimitMB=limit.Value;
            Interlocked.Increment(ref generation);
            map.Clear();order.Clear();used=0;
        }
    }
    public static string Summary(){
        lock(gate)return $"Cache  ·  {used/(double)MB:0.0} / {LimitMB} MiB    ·    {hits} hits    ·    {evictions} evicted";
    }
    public static object Info()
    {
        lock(gate)return new{limitMB=LimitMB,bytes=used,entries=map.Count,hits,rawHits,misses,evictions,pressureClears};
    }
    public static byte[]? Get(Snapshot snap,int frame,int size,bool raw)
    {
        lock(gate){
            if(!map.TryGetValue(new(snap,frame,size,raw),out var node)){misses++;return null;}
            hits++;if(raw)rawHits++;
            order.Remove(node);order.AddFirst(node);
            return node.Value.Bytes;
        }
    }
    public static void Store(Snapshot snap,int frame,int size,bool raw,byte[] bytes)
    {
        var key=new Key(snap,frame,size,raw);
        lock(gate){
            long capacity=LimitMB*MB;
            if(snap.Generation!=generation||bytes.Length>capacity||map.ContainsKey(key))return;
            while(used+bytes.Length>capacity||map.Count>=4096){
                var last=order.Last!.Value;
                used-=last.Bytes.Length;map.Remove(last.Key);order.RemoveLast();evictions++;
            }
            map.Add(key,order.AddFirst(new Entry(key,bytes)));used+=bytes.Length;
        }
    }
    public static async Task<byte[]> Preview(Project p,int frame,int height,CancellationToken ct,int delay)
    {
        var key=await Task.Run(()=>Capture(p),ct).ConfigureAwait(false);
        if(Get(key,frame,height,false) is {} cached)return cached;
        if(delay>0)await Task.Delay(delay,ct).ConfigureAwait(false);
        var bytes=await Media.RenderPreview(p.RenderView(false),frame,height,ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        Store(key,frame,height,false,bytes);
        return bytes;
    }
}
