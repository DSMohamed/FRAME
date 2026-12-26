// SPDX-License-Identifier: MPL-2.0
using OpenCvSharp;
using System.Runtime.InteropServices;
using static Frame.Format;
namespace Frame;

// Forward-only decoder with a bounded working set. FFmpeg handles source timing,
// pixel format and rotation metadata. Preview, playback and export share this compositor.
sealed class LayerReader : IDisposable
{
    readonly Process? process;
    readonly CancellationTokenRegistration cancel;
    readonly Task<string>? error;
    readonly byte[]? bytes;
    readonly Mat image;
    int cursor;
    public LayerReader(Project p,Clip c,int index,int w,int h,CancellationToken ct)
    {
        if(c.IsTitle){
            string file=System.Windows.Application.Current.Dispatcher.Invoke(()=>Media.TitleImage(c,w,h));
            image=Cv2.ImDecode(File.ReadAllBytes(file),ImreadModes.Unchanged);
            Require(!image.Empty()&&image.Channels()==4,"Title image failed to load.");
            return;
        }
        var a=p.Source(c.Media);
        double fit=Math.Min(w/(double)Math.Max(a.Width,1),h/(double)Math.Max(a.Height,1));
        // Preserve useful headroom for punch-ins, avoiding decoding a full 4K frame at preview size.
        fit=Math.Min(1,fit*(h<=540?1.2:1.55));
        int sw=Math.Max(1,(int)Math.Round(a.Width*fit)),sh=Math.Max(1,(int)Math.Round(a.Height*fit));
        Require(sw<=8192&&sh<=8192,"Source dimensions are too large.");
        bytes=new byte[checked(sw*sh*4)];
        image=Mat.FromPixelData(sh,sw,MatType.CV_8UC4,bytes);
        if(a.Still){
            var data=Media.Run(["-v","error","-nostdin","-threads","2","-protocol_whitelist","file","-i",a.Path,
                "-map","0:V:0","-vf",$"scale={sw}:{sh}","-frames:v","1","-pix_fmt","bgra","-f","rawvideo","pipe:1"],ct).GetAwaiter().GetResult();
            Require(data.Length==bytes.Length,"Still image decode failed.");Buffer.BlockCopy(data,0,bytes,0,data.Length);
            return;
        }
        cursor=index-1;
        double seek=c.In+index*c.Speed/p.Fps;
        int pre=Math.Min((int)Math.Floor(seek*p.Fps/c.Speed+.00001),(int)Math.Ceiling(8/c.Speed));
        seek=Math.Max(0,seek-pre*c.Speed/p.Fps);
        string filter=$"settb=AVTB,setpts=(PTS-STARTPTS)/{Num(c.Speed)},fps=fps={p.Fps}:start_time=0:round=near:eof_action=pass,"+
            $"scale={sw}:{sh}:flags=bicubic,tpad=stop_mode=clone:stop_duration=2,trim=start_frame={pre}";
        process=Media.Start(["-v","error","-nostdin","-protocol_whitelist","file","-threads","2","-ss",Num(seek),"-i",a.Path,
            "-map","0:V:0","-filter_threads","2","-vf",filter,"-pix_fmt","bgra","-threads","1","-f","rawvideo","pipe:1"]);
        cancel=ct.Register(()=>Media.Stop(process));
        error=process.StandardError.ReadToEndAsync();
    }
    public Mat Read(int index)
    {
        if(process==null)return image;
        Require(cursor<=index,"Video source requested out of order.");
        try
        {
            while(cursor<index)
            {
                process.StandardOutput.BaseStream.ReadExactly(bytes!);
                cursor++;
            }
        }
        catch(EndOfStreamException)
        {
            string reason=error!.GetAwaiter().GetResult().Trim();
            throw new IOException(reason==""?"No video frame at this position. Check the source length.":reason);
        }
        return image;
    }
    public void Dispose()
    {
        cancel.Dispose();
        if(process!=null){Media.Stop(process);process.Dispose();}
        image.Dispose();
    }
}

sealed class Compositor : IDisposable
{
    readonly int w,h;
    readonly Project doc;
    readonly CancellationToken ct;
    readonly Dictionary<string,LayerReader> streams=[];
    readonly HashSet<string> used=[];
    readonly Clip[][] channels;
    public readonly Mat Surface;
    NativeRenderer? native;
    readonly bool useGpu;
    static Compositor()=>Cv2.SetNumThreads(4);
    public Compositor(Project p,int size,CancellationToken token)
    {
        useGpu=Engine.Mode!="cpu"&&NativeRenderer.Available;
        ct=token;doc=p;(w,h)=p.Dimensions(size);
        Surface=new Mat(h,w,MatType.CV_8UC4);
        channels=p.Tracks.Reverse().Where(t=>t[0]!='A'&&!p.Muted.Contains(t)).Select(t=>p.Clips.Where(c=>c.Track==t).OrderBy(c=>c.Start).ToArray()).ToArray();
    }
    public void Dispose(){native?.Dispose();foreach(var r in streams.Values)r.Dispose();Surface.Dispose();}
    static int Find(Clip[] clips,int frame)
    {
        int i=0,j=clips.Length;
        while(i<j){int m=(i+j)/2;if(clips[m].Start<=frame)i=m+1;else j=m;}
        return i-1;
    }
    public void Render(int frame,byte[]? buffer=null)
    {
        ct.ThrowIfCancellationRequested();
        bool gpu=useGpu&&NativeRenderer.Available;
        try{RenderLayers(frame,gpu);}
        catch(Exception ex)when(gpu&&NativeRenderer.IsNativeError(ex)){
            // Readers can repeat their current frame. Discard any partial GPU result.
            NativeRenderer.Disable(ex);
            RenderLayers(frame,false);
        }
        foreach(var id in streams.Keys.Where(x=>!used.Contains(x)).ToArray())
        {streams[id].Dispose();streams.Remove(id);}
        if(buffer!=null)
        {
            Require(buffer.Length==w*h*4,"Incorrect output buffer.");
            Marshal.Copy(Surface.Data,buffer,0,buffer.Length);
        }
    }
    void RenderLayers(int frame,bool gpu)
    {
        used.Clear();
        bool first=true;
        if(!gpu)Surface.SetTo(new Scalar(0,0,0,255));
        foreach(var clips in channels)
        {
            int i=Find(clips,frame);
            if(i<0||clips[i].End<=frame)continue;
            var c=clips[i];int index=frame-c.Start;
            int length=Math.Min(c.TransitionFrames,c.Length);
            bool transition=c.Transition!="none" && index<length;
            string style=transition?c.Transition:"none";
            double t=transition?Motion.Curve(c.TransitionEase,length==1?1:index/(length-1d)):1;
            var prev=transition && i>0 && clips[i-1].End==c.Start ? clips[i-1]:null;
            var incoming=Prepare(c,index,style,t,false);
            var previous=prev==null?null:Prepare(prev,prev.Length+index,style,t,true);
            float alpha=(float)Opacity(c,index),old=prev==null?0:(float)Opacity(prev,prev.Length-1);
            if(gpu){
                native??=new NativeRenderer(w,h);
                using var fx=RequiresFilter(incoming)?Make(incoming):null;
                using var oldFx=previous!=null&&RequiresFilter(previous)?Make(previous):null;
                native.Draw(Describe(incoming,fx,alpha),previous==null?null:Describe(previous,oldFx,old),
                    Kind(style),(float)t,first);
            }else{
                using var current=Make(incoming);
                using var last=previous==null?null:Make(previous);
                Combine(Surface,current,last,style,(float)t,alpha,old);
            }
            first=false;
        }
        if(gpu&&!first){
            native!.Read(Surface);
            Interlocked.Increment(ref Engine.GpuFrames);
        }else{
            if(first)Surface.SetTo(new Scalar(0,0,0,255));
            Interlocked.Increment(ref Engine.CpuFrames);
        }
    }
    static double Opacity(Clip c,int f)
    {
        double alpha=Motion.At(c,"opacity",f);
        if(c.FadeIn>0)alpha*=Math.Clamp(f/(double)Math.Min(c.FadeIn,c.Length),0,1);
        if(c.FadeOut>0)alpha*=Math.Clamp((c.Length-f)/(double)Math.Min(c.FadeOut,c.Length),0,1);
        return alpha;
    }
    sealed record Slice(Clip Clip,int Frame,Mat Raw,double A,double B,double C,double D,double E,double F);
    Slice Prepare(Clip c,int index,string style,double t,bool outgoing)
    {
        int sourceIndex=Math.Min(index,c.Length-1);
        if(outgoing&&!c.IsTitle)
        {
            var a=doc.Source(c.Media);
            if(!a.Still)sourceIndex=Math.Min(index,Math.Max(c.Length-1,doc.Frames((a.Duration-c.In)/c.Speed)-1));
        }
        used.Add(c.Id);
        if(!streams.TryGetValue(c.Id,out var reader))streams[c.Id]=reader=new LayerReader(doc,c,sourceIndex,w,h,ct);
        var raw=reader.Read(sourceIndex);
        int f=Math.Min(index,c.Length-1);
        double V(string prop)=>Motion.At(c,prop,f);
        double scale=Math.Min((double)w/raw.Width,(double)h/raw.Height)*V("zoom");
        double x=(1+V("x"))*w/2,y=(1+V("y"))*h/2,angle=V("rotation");
        var shake=V("shake");
        x+=shake*w*(.032*Math.Sin(f*.961)+.017*Math.Cos(f*1.83));
        y+=shake*h*(.039*Math.Cos(f*1.243)+.019*Math.Sin(f*2.16));
        if(style is "slideLeft" or "slideRight")x+=(style=="slideLeft"?1:-1)*w*(outgoing?-t:1-t);
        if(style=="zoom")scale*=outgoing?1+.44*t:.6+.4*t;
        if(style=="spin"){angle+=outgoing?65*t:-65*(1-t);scale*=1+.6*Math.Sin(Math.PI*t);}
        double r=angle*Math.PI/180,xx=scale*Math.Cos(r),xy=-scale*Math.Sin(r);
        double ax=V("flipX")>=.5?-1:1,ay=V("flipY")>=.5?-1:1;
        double cx=(raw.Width-1)*.5,cy=(raw.Height-1)*.5;
        return new(c,f,raw,xx*ax,xy*ay,x-.5-xx*ax*cx-xy*ay*cy,
            -xy*ax,xx*ay,y-.5+xy*ax*cx-xx*ay*cy);
    }
    static bool RequiresFilter(Slice s)
    {
        double V(string prop)=>Motion.At(s.Clip,prop,s.Frame);
        return V("pixelate")>0||V("blur")>0||V("sharpen")>0||V("glow")>0||V("maskBlur")>0||V("grain")>0;
    }
    static NativeRenderer.Layer Describe(Slice s,Mat? filtered,float alpha)
    {
        // Spatial effects and seeded grain keep the reference implementation.
        if(filtered!=null)return new(filtered,1,0,0,0,1,0,alpha,0,1,1,0,0,0,0);
        float V(string prop)=>(float)Motion.At(s.Clip,prop,s.Frame);
        double det=s.A*s.E-s.B*s.D;
        return new(s.Raw,s.E/det,-s.B/det,(s.B*s.F-s.E*s.C)/det,
            -s.D/det,s.A/det,(s.D*s.C-s.A*s.F)/det,alpha,
            V("brightness"),V("contrast"),V("saturation"),V("warmth"),V("sepia"),V("invert"),V("vignette"));
    }
    Mat Make(Slice s)
    {
        var raw=s.Raw;
        int f=s.Frame;
        double V(string prop)=>Motion.At(s.Clip,prop,f);
        using var transform=new Mat(2,3,MatType.CV_64FC1);
        transform.Set(0,0,s.A);transform.Set(0,1,s.B);transform.Set(0,2,s.C);
        transform.Set(1,0,s.D);transform.Set(1,1,s.E);transform.Set(1,2,s.F);
        var result=new Mat();
        try
        {
            Cv2.WarpAffine(raw,result,transform,new Size(w,h),InterpolationFlags.Linear,BorderTypes.Constant,Scalar.All(0));
            double unit=Math.Min(w,h)/1080d;
            int block=(int)Math.Round(unit*V("pixelate"));
            if(block>=2)
            {
                using var mini=new Mat();
                Cv2.Resize(result,mini,new Size(Math.Max(1,w/block),Math.Max(1,h/block)),0,0,InterpolationFlags.Area);
                Cv2.Resize(mini,result,new Size(w,h),0,0,InterpolationFlags.Nearest);
            }
            double blur=unit*V("blur");
            if(blur>.02)Blur(result,blur);
            double sharpen=V("sharpen"),glow=V("glow");
            if(sharpen>0||glow>0)
            {
                using var diff=result.Clone();
                Blur(diff,Math.Max(.45,(glow>0?14:2.3)*unit));
                Cv2.AddWeighted(result,1+sharpen,diff,glow*.45-sharpen,0,result);
            }
            var reg=unit*V("maskBlur");
            if(reg>0)
            {
                int mw=Math.Clamp((int)Math.Round(w*V("maskW")),1,w),mh=Math.Clamp((int)Math.Round(h*V("maskH")),1,h);
                int mx=Math.Clamp((int)(w*V("maskX")-mw*.5),0,w-mw),my=Math.Clamp((int)(h*V("maskY")-mh*.5),0,h-mh);
                using var roi=new Mat(result,new Rect(mx,my,mw,mh));
                Blur(roi,reg);
            }
            Grade(result,V("brightness"),V("contrast"),V("saturation"),V("warmth"),V("sepia"),V("invert"),V("vignette"),V("grain"),f);
            return result;
        }
        catch{result.Dispose();throw;}
    }
    static void Blur(Mat image,double sigma)
    {
        if(sigma>5.25)
        {
            int down=Math.Max(2,(int)(sigma/3));
            using var small=new Mat();
            Cv2.Resize(image,small,new Size(Math.Max(1,image.Width/down),Math.Max(1,image.Height/down)),0,0,InterpolationFlags.Area);
            Cv2.GaussianBlur(small,small,new Size(0,0),sigma/down);
            Cv2.Resize(small,image,image.Size());
        }
        else Cv2.GaussianBlur(image,image,new Size(0,0),Math.Max(.12,sigma));
    }
    static byte Byte(float n)=>(byte)Math.Clamp((int)(n+.5f),0,255);
    static readonly ParallelOptions Threads=new(){MaxDegreeOfParallelism=5};
    static unsafe void Grade(Mat m,double bright,double contrast,double saturation,double warmth,double sepia,double invert,double vignette,double grain,int f)
    {
        if(bright==0&&contrast==1&&saturation==1&&warmth==0&&sepia==0&&invert==0&&vignette==0&&grain==0)return;
        int width=m.Width,height=m.Height;
        float light=(float)(bright*255+127.5*(1-contrast)),co=(float)contrast,sat=(float)saturation,heat=(float)warmth*48,
            sep=(float)sepia,inv=(float)invert,fade=(float)vignette,noise=(float)grain*62;
        Parallel.For(0,height,Threads,y=>{
            byte* ptr=(byte*)m.Ptr(y);
            float dy=2f*y/height-1;
            uint state=unchecked((uint)(y*1456781+f*37199+7));
            for(int x=0;x<width;x++,ptr+=4)
            {
                if(ptr[3]==0)continue;
                float b=ptr[0],g=ptr[1],r=ptr[2];
                float lum=.2126f*r+.7152f*g+.0722f*b;
                r=(lum+(r-lum)*sat)*co+light+heat;g=(lum+(g-lum)*sat)*co+light+heat*.21f;b=(lum+(b-lum)*sat)*co+light-heat;
                if(sep>0){
                    float tone=.299f*r+.587f*g+.114f*b;
                    r+=sep*(tone*1.13f+9-r);g+=sep*(tone*.99f+4-g);b+=sep*(tone*.78f-b);
                }
                float dx=2f*x/width-1;
                float factor=1-fade*Math.Clamp((dx*dx+dy*dy-.10f)*.78f,0,1);
                state=unchecked(state*1664525u+1013904223u);
                float offset=inv*255*factor+((state>>24)/255f-.5f)*noise;
                factor*=1-inv*2;
                ptr[0]=Byte(b*factor+offset);ptr[1]=Byte(g*factor+offset);ptr[2]=Byte(r*factor+offset);
            }
        });
    }
    static int Kind(string style)=>style switch {
        "wipeLeft"=>1,"wipeRight"=>2,"wipeUp"=>3,"wipeDown"=>4,"iris"=>5,"diamond"=>6,"blinds"=>7,
        "flash"=>8,"dipBlack"=>9,"slideLeft"=>10,"slideRight"=>11,_=>0};
    static unsafe void Combine(Mat bottom,Mat incoming,Mat? previous,string style,float t,float alpha,float old)
    {
        int width=bottom.Width,height=bottom.Height;
        int kind=Kind(style);
        if(style=="none"&&alpha==1&&previous==null&&Cv2.Mean(incoming).Val3==255){incoming.CopyTo(bottom);return;}
        Parallel.For(0,height,Threads,y=>{
            byte* dst=(byte*)bottom.Ptr(y);byte* src=(byte*)incoming.Ptr(y);
            byte* last=previous==null?null:(byte*)previous.Ptr(y);
            float v=(y+.5f)/height;
            for(int x=0;x<width;x++,dst+=4,src+=4)
            {
                float u=(x+.5f)/width;
                float k=kind switch {
                    1 or 10=>u>=1-t?1:0,2 or 11=>u<t?1:0,3=>v>=1-t?1:0,4=>v<t?1:0,
                    5=>(u-.5f)*(u-.5f)+(v-.5f)*(v-.5f)<t*t*.5f?1:0,
                    6=>Math.Abs(u-.5f)+Math.Abs(v-.5f)<t?1:0,
                    7=>(u*12)%1<t?1:0,8 or 9=>t<.5f?0:1,_=>t};
                float wash=kind is 8 or 9 ? 1-Math.Abs(2*t-1):0;
                float a=src[3]*(alpha/255f)*k*(1-wash);
                var prev=last==null?null:last+x*4;
                float b=prev==null?0:prev[3]*(old/255f)*(1-k)*(1-wash);
                float baseWeight=1-a-b-wash;
                if(a>=.99999f){*(uint*)dst=*(uint*)src;continue;}
                if(a+b+wash<=.00001f)continue;
                for(int i=0;i<3;i++)dst[i]=Byte(dst[i]*baseWeight+src[i]*a+(prev==null?0:prev[i]*b)+(kind==8?255*wash:0));
                dst[3]=255;
            }
        });
    }
    public static Task<byte[]> Png(Project p,int first,int height,CancellationToken ct)=>Task.Run(()=>{
        using var comp=new Compositor(p,height,ct);
        comp.Render(first);
        Cv2.ImEncode(".png",comp.Surface,out var image);
        return image;
    },ct);

    public static async Task Encode(Project p,int first,int count,int height,List<string> args,Action<string> progress,CancellationToken ct)
    {
        int at=args.IndexOf("-filter_complex"),index=args.Take(at).Count(s=>s=="-i");
        var (width,hh)=p.Dimensions(height);
        args.InsertRange(at,["-f","rawvideo","-pix_fmt","bgra","-s",$"{width}x{hh}","-r",p.Fps.ToString(),"-i","pipe:0","-map",$"{index}:v:0"]);
        using var proc=Media.Start(args,stdin:true);
        using var stop=ct.Register(()=>Media.Stop(proc));
        var errors=proc.StandardError.ReadToEndAsync();
        var output=proc.StandardOutput.ReadToEndAsync();
        try
        {
            await Task.Run(()=>{
                using var comp=new Compositor(p,height,ct);
                var data=new byte[width*hh*4];
                var stream=proc.StandardInput.BaseStream;
                for(int i=0;i<count;i++)
                {
                    comp.Render(first+i,data);
                    stream.Write(data);
                    if(i%5==0)progress("frame="+(i+1));
                }
                proc.StandardInput.Close();
            },ct);
            await proc.WaitForExitAsync(ct);await output;
            if(proc.ExitCode!=0)throw new IOException(await errors);
        }
        catch
        {
            Media.Stop(proc);ct.ThrowIfCancellationRequested();
            string msg=(await errors).Trim();
            if(!string.IsNullOrWhiteSpace(msg))throw new IOException(msg);
            throw;
        }
    }
}
