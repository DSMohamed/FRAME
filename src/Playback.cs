using System.Windows;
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
            await Task.Run(()=>{
                compositor??=new Compositor(project,360,ct);
                compositor.Render(frame++,buffer);
            },ct);
            return buffer.Length;
        }
        if(current==null || current.Left==0)
        {
            current?.Dispose();current=next;next=null;
            if(current==null&&queue.Count==0)return 0;
            current??=Open();
        }
        if(next==null&&queue.Count>0&&current.Left<=bytesPerFrame*30L)next=Open();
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

public class Playback
{
    public event Action<BitmapSource,int>? FrameReady;
    public event Action<string>? Error;
    public event Action? Ended;
    CancellationTokenSource? pending;
    public bool Playing {get;private set;}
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
            if(!immediate)await Task.Delay(65,token);
            var bytes=await Media.Preview(p,Math.Clamp(frame,0,p.Duration-1),540,token);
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
        WaveOutEvent? player=null;
        Decoder? sound=null;
        Task? pump=null;

        try
        {
            int count=p.Duration-start;
            var (w,h)=p.Dimensions(360);
            var surface=new WriteableBitmap(w,h,96,96,PixelFormats.Bgra32,null);
            var pixels=new byte[w*h*4];
            using var video=new Decoder(p,start,true,pixels.Length,ct);
            {
                await video.Read(pixels);
                if(!muted && p.Clips.Any(c=>c.End>start && !c.VideoOnly && c.Media!=null && p.Source(c.Media).Audio && (c.Gain>0||c.Keys.Any(k=>k.Property=="gain")) && !p.Muted.Contains(c.Track)))
                {
                    sound=new Decoder(p,start,false,6400,ct);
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
                double Time()
                {
                    if(player==null || player.PlaybackState!=PlaybackState.Playing)return watch.Elapsed.TotalSeconds;
                    double seconds=player.GetPosition()/192000d;
                    return seconds>0 || watch.Elapsed.TotalSeconds<.35 ? seconds : watch.Elapsed.TotalSeconds;
                }
                for(int i=0;i<count;i++)
                {
                    if(i>0)await video.Read(pixels);
                    ct.ThrowIfCancellationRequested();
                    if(player!=null && pump?.IsFaulted==true)await pump;
                    double target=i/30d;
                    double delta=target-Time();
                    if(delta>0.001)await Task.Delay(TimeSpan.FromSeconds(delta),ct);
                    if(delta<-.067 && i!=count-1 && i%6!=0)continue;
                    surface.WritePixels(new Int32Rect(0,0,w,h),pixels,4*w,0);
                    FrameReady?.Invoke(surface,start+i);
                }
                double tail=count/30d-Time();
                if(tail>.001)await Task.Delay(TimeSpan.FromSeconds(Math.Min(.25,tail)),ct);
            }

        }
        catch(Exception ex){ if(!ct.IsCancellationRequested)Error?.Invoke(ex.Message); }
        finally
        {
            player?.Stop();player?.Dispose();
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
