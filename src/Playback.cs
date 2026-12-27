// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Threading.Channels;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NAudio.Wave;
using static Frame.Format;

namespace Frame;

// Read raw frames or PCM from bounded graphs. Pre-open the following graph just
// before the cut, allowing FFmpeg to prepare its first frame while the current one plays.
sealed class Decoder(Project project,int start,bool video,int bytesPerFrame,CancellationToken ct) : IDisposable
{
    readonly Queue<(int Start,int Count)> queue=new(Media.Parts(project,start));
    sealed class Reader(Process process,long remaining,CancellationToken ct):IDisposable
    {
        readonly CancellationTokenRegistration stop=ct.Register(()=>Media.Stop(process));
        public readonly Task<string> Errors=process.StandardError.ReadToEndAsync();
        public long Left=remaining;
        public Stream Data=>process.StandardOutput.BaseStream;
        public void Dispose(){stop.Dispose();Media.Stop(process);process.Dispose();}
    }
    Reader? current,next;
    Compositor? compositor;
    int frame=start;
    readonly bool animated=video&&Motion.Active(project);
    Reader Open()
    {
        ct.ThrowIfCancellationRequested();
        var (first,count)=queue.Dequeue();
        var args=Media.Graph(project,first,count,360,video,!video);
        if(video)args.AddRange(["-pix_fmt","bgra","-threads","2","-f","rawvideo","pipe:1"]);
        else args.AddRange(["-ac","2","-ar","48000","-f","s16le","pipe:1"]);
        return new Reader(Media.Start(args),(long)count*bytesPerFrame,ct);
    }
    public async Task<int> Read(byte[] buffer)
    {
        ct.ThrowIfCancellationRequested();
        if(animated){
            compositor??=new Compositor(project,360,ct);
            compositor.Render(frame++,buffer);
            return buffer.Length;
        }
        if(current==null || current.Left==0)
        {
            current?.Dispose();current=next;next=null;
            if(current==null&&queue.Count==0)return 0;
            current??=Open();
        }
        if(next==null&&queue.Count>0&&current.Left<=(long)bytesPerFrame*project.Fps)next=Open();
        int n=(int)Math.Min(buffer.Length,current.Left);
        try{await current.Data.ReadExactlyAsync(buffer.AsMemory(0,n),ct);}
        catch(EndOfStreamException)
        {
            ct.ThrowIfCancellationRequested();
            string msg=(await current.Errors).Trim();
            throw new IOException(msg==""?"Media ended before the requested frame.":msg);
        }
        current.Left-=n;
        return n;
    }
    public void Dispose(){current?.Dispose();next?.Dispose();compositor?.Dispose();}
}

// The producer owns every decoder. A contiguous cache hit at the beginning
// of a range skips decoding. After a miss, preserve forward-only timing.
static class VideoFrames
{
    public static async IAsyncEnumerable<byte[]> Read(Project project,int start,int count,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var (w,h)=project.Dimensions(360);
        int bytes=checked(w*h*4);
        var key=FrameCache.Capture(project);
        var view=project.RenderView(false);
        Decoder? decoder=null;
        try{
            for(int i=start;i<start+count;i++){
                ct.ThrowIfCancellationRequested();
                if(decoder==null&&FrameCache.Get(key,i,360,true) is {} cached){
                    yield return cached;
                    continue;
                }
                decoder??=new Decoder(view,i,true,bytes,ct);
                var pixels=GC.AllocateUninitializedArray<byte>(bytes);
                Require(await decoder.Read(pixels)==bytes,"Missing playback frame.");
                ct.ThrowIfCancellationRequested();
                FrameCache.Store(key,i,360,true,pixels);
                yield return pixels;
            }
        }
        finally{decoder?.Dispose();}
    }
    public static async Task Produce(Project project,int start,ChannelWriter<byte[]> sink,CancellationToken ct)
    {
        try{
            await foreach(var pixels in Read(project,start,project.Duration-start,ct))
                await sink.WriteAsync(pixels,ct);
            sink.TryComplete();
        }
        catch(Exception ex){sink.TryComplete(ex);}
    }
}

public class Playback
{
    public event Action<BitmapSource,int>? FrameReady;
    public event Action<string>? Error;
    public event Action? Ended;
    CancellationTokenSource? pending;
    public bool Playing {get;private set;}
    int presented,skipped,late,starved;
    double startupMs,maxGapMs;
    public string Summary()=>$"Playback  ·  {presented} presented    ·    {skipped} skipped    ·    {startupMs:0} ms startup";
    public object Stats()=>new{Playing,presented,skipped,late,starved,startupMs=Math.Round(startupMs,1),maxGapMs=Math.Round(maxGapMs,1)};
    public void Stop()
    {
        pending?.Cancel();pending?.Dispose();pending=null;
        Playing=false;
    }
    public async void Seek(Project p,int frame,bool immediate=false)
    {
        Stop();
        if(p.Duration==0)return;
        var token=(pending=new()).Token;
        try
        {
            var bytes=await Media.Preview(p,Math.Clamp(frame,0,p.Duration-1),540,token,immediate?0:38);
            if(!token.IsCancellationRequested)FrameReady?.Invoke(Media.Bitmap(bytes),frame);
        }
        catch(Exception ex){if(!token.IsCancellationRequested) Error?.Invoke(ex.Message);}
    }
    public async void Play(Project p,int start,bool muted)
    {
        Stop();
        if(p.Duration==0)return;
        if(start>=p.Duration)start=0;
        var source=pending=new();
        var ct=source.Token;
        Playing=true;
        var request=Stopwatch.StartNew();
        presented=skipped=late=starved=0;startupMs=maxGapMs=0;
        using var worker=CancellationTokenSource.CreateLinkedTokenSource(ct);
        var frames=Channel.CreateBounded<byte[]>(new BoundedChannelOptions(Engine.ReadAhead){
            SingleReader=true,SingleWriter=true,FullMode=BoundedChannelFullMode.Wait});
        var producer=Task.Run(()=>VideoFrames.Produce(p,start,frames.Writer,worker.Token));
        WaveOutEvent? player=null;
        Decoder? sound=null;
        Task? pump=null;

        try
        {
            int count=p.Duration-start;
            var (w,h)=p.Dimensions(360);
            var surface=new WriteableBitmap(w,h,96,96,PixelFormats.Bgra32,null);
            {
                var pixels=await frames.Reader.ReadAsync(ct);
                ct.ThrowIfCancellationRequested();
                var mix=p.RenderView(false);
                if(!muted && mix.Clips.Any(c=>c.End>start && !c.VideoOnly && c.Media!=null && mix.Source(c.Media).Audio && (c.Gain>0||c.Keys.Any(k=>k.Property=="gain")) && !mix.Muted.Contains(c.Track)))
                {
                    sound=new Decoder(mix,start,false,4*p.SamplesPerFrame,ct);
                    var buf=new BufferedWaveProvider(new WaveFormat(48000,16,2)){BufferDuration=TimeSpan.FromSeconds(2)};
                    pump=Task.Run(async ()=>{
                        var bytes=new byte[9600];
                        while(!ct.IsCancellationRequested)
                        {
                            while(buf.BufferedBytes>buf.BufferLength-bytes.Length)await Task.Delay(15,ct);
                            int n=await sound.Read(bytes);
                            if(n==0)break;
                            buf.AddSamples(bytes,0,n);
                        }

                    },ct);
                    while(!pump.IsCompleted && buf.BufferedBytes<48000)await Task.Delay(5,ct);
                    if(pump.IsFaulted)await pump;
                    try
                    {
                        player=new WaveOutEvent{DesiredLatency=120,NumberOfBuffers=3};
                        player.Init(buf);
                    }
                    catch(Exception){player?.Dispose();player=null;Error?.Invoke("Audio output unavailable. Playing muted.");}
                }
                ct.ThrowIfCancellationRequested();
                player?.Play();
                var watch=Stopwatch.StartNew();
                // WaveOut position advances in chunks on some drivers. Slew the
                // presentation clock toward it instead of moving deadlines in jumps.
                double skew=0;
                double Time()
                {
                    double wall=watch.Elapsed.TotalSeconds;
                    if(player?.PlaybackState==PlaybackState.Playing){
                        double audio=player.GetPosition()/192000d;
                        if(audio>0)skew+=Math.Clamp(audio-wall-skew,-.0015,.0015);
                    }
                    return wall+skew;
                }
                double last=0;
                for(int i=0;i<count;i++)
                {
                    if(i>0){
                        if(frames.Reader.Count==0)starved++;
                        pixels=await frames.Reader.ReadAsync(ct);
                    }
                    ct.ThrowIfCancellationRequested();
                    if(player!=null && pump?.IsFaulted==true)await pump;
                    double target=i/(double)p.Fps;
                    double delta=target-Time();
                    if(delta>.001)await Task.Delay(TimeSpan.FromSeconds(delta),ct);
                    ct.ThrowIfCancellationRequested();
                    double now=watch.Elapsed.TotalMilliseconds;
                    if(now/1000+skew-target>1/(double)p.Fps)late++;
                    if(delta< -2d/p.Fps&&i!=count-1&&i%6!=0){skipped++;continue;}
                    surface.WritePixels(new Int32Rect(0,0,w,h),pixels,4*w,0);
                    if(presented==0)startupMs=request.Elapsed.TotalMilliseconds;
                    else maxGapMs=Math.Max(maxGapMs,now-last);
                    last=now;presented++;
                    FrameReady?.Invoke(surface,start+i);
                }
                double tail=count/(double)p.Fps-Time();
                if(tail>.001)await Task.Delay(TimeSpan.FromSeconds(Math.Min(.25,tail)),ct);
            }

        }
        catch(Exception ex){ if(!ct.IsCancellationRequested)Error?.Invoke(ex.GetBaseException().Message); }
        finally
        {
            player?.Stop();player?.Dispose();
            worker.Cancel();
            await producer;
            if(sound!=null)
            {

                if(pending==source)source.Cancel();
                if(pump!=null)try{await pump;}catch(Exception){}
                sound.Dispose();
            }
            if(pending==source)
            {
                Stop();
                Ended?.Invoke();
            }
        }
    }
}
