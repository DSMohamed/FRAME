// SPDX-License-Identifier: MPL-2.0
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Frame.Format;

namespace Frame;

public static class Storage
{
    public static string Root => Path.Combine(AppContext.BaseDirectory, "Studio");
    public static string Cache => Path.Combine(Root,"Cache");
    public static string Projects => Path.Combine(Root,"Projects");
    public static string Exports => Path.Combine(Root,"Exports");
    public static string Recovery => Path.Combine(Root,"Recovery.frame");
    public static string Demo => Path.Combine(AppContext.BaseDirectory,"Example","Afterglow.frame");
    public static string Showcase => Path.Combine(AppContext.BaseDirectory,"Example","Adrift.frame");
    public static void Init()
    {
        foreach(var d in new[]{Cache,Projects,Exports}) Directory.CreateDirectory(d);
        foreach(var f in Directory.EnumerateFiles(Cache,"frame-*.png"))
            try{if(File.GetLastWriteTimeUtc(f)<DateTime.UtcNow.AddDays(-2))File.Delete(f);}catch(IOException){}
    }
}

public static class Media
{
    public static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        {".mp4",".mov",".mkv",".webm",".avi",".m4v",".mpeg",".mpg",".mts",".m2ts",".wav",".flac",".mp3",".ogg",".m4a",".aac",".opus",".png",".jpg",".jpeg",".bmp",".webp"};
    public static bool ImageFile(string file) => Path.GetExtension(file).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp";
    public static string Tool(string name)=>name switch {
        "ffmpeg" or "ffprobe"=>Path.Combine(Licensing.FFmpegRoot,name+".exe"),
        "whisper-cli"=>Path.Combine(AppContext.BaseDirectory,"MediaTools","whisper-cli.exe"),
        _=>throw new ArgumentException("Unknown media tool.")
    };
    public static Process Start(List<string> args,string name="ffmpeg",bool stdin=false)
    {
        var psi = new ProcessStartInfo(Tool(name)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,
            RedirectStandardError=true,RedirectStandardInput=stdin,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=Storage.Cache};
        // Volume envelopes on several clips can exceed the Windows command length.
        int graph=args.IndexOf("-filter_complex");
        string? filterFile=null;
        if(graph>=0 && args.Sum(s=>s.Length+3)>23000){
            filterFile=Path.Combine(Storage.Cache,"graph-"+Id()+".txt");
            File.WriteAllText(filterFile,args[graph+1]);
            args[graph]="-/filter_complex";args[graph+1]=filterFile;
        }
        foreach(var arg in args)psi.ArgumentList.Add(arg);
        void Release(){if(filterFile!=null)try{File.Delete(filterFile);}catch(IOException){}}
        try{
            var process=Process.Start(psi)??throw new IOException("Couldn't start "+name);
            if(filterFile!=null){process.Exited+=(_,_)=>Release();process.EnableRaisingEvents=true;}
            return process;
        }
        catch{Release();throw;}
    }
    public static void Stop(Process p)
    {
        try { if(!p.HasExited)p.Kill(); }catch(Exception){}
    }
    public static async Task<byte[]> Run(List<string> args,CancellationToken ct=default,string name="ffmpeg",Action<string>? progress=null)
    {
        ct.ThrowIfCancellationRequested();
        using var proc=Start(args,name);
        using var stop=ct.Register(()=>Stop(proc));
        var errors=proc.StandardError.ReadToEndAsync();
        using var memory=new MemoryStream();
        if(progress!=null)
        {
            while(await proc.StandardOutput.ReadLineAsync(ct) is {} line)progress(line);
        }
        else await proc.StandardOutput.BaseStream.CopyToAsync(memory,ct);
        await proc.WaitForExitAsync(ct);
        var err=await errors;
        ct.ThrowIfCancellationRequested();
        if(proc.ExitCode!=0) throw new IOException(string.IsNullOrWhiteSpace(err)?name+" exited unexpectedly.":err.Trim()[..Math.Min(err.Trim().Length,780)]);
        return memory.ToArray();
    }
    public static async Task<Asset> Probe(string file,CancellationToken ct=default)
    {
        file=Local(file);
        Project.CheckPath(file);
        var bytes=await Run(["-v","error","-protocol_whitelist","file","-show_entries","format=duration:stream=codec_type,width,height,avg_frame_rate,duration:stream_disposition=attached_pic:stream_tags=rotate:stream_side_data=rotation","-of","json",file],ct,"ffprobe");
        using var json=JsonDocument.Parse(bytes);
        int w=0,h=0;
        bool audio=false;
        double d=0,rate=0;
        static double Duration(JsonElement el)=>el.TryGetProperty("duration",out var dur)&&double.TryParse(dur.ToString(), CultureInfo.InvariantCulture,out var sec) ? sec:0;
        foreach(var stream in json.RootElement.GetProperty("streams").EnumerateArray())
        {
            string? type=stream.GetProperty("codec_type").GetString();
            if(type=="audio")audio=true;
            if(type=="video" && w==0 && stream.GetProperty("disposition").GetProperty("attached_pic").GetInt32()==0)
            {
                if(stream.TryGetProperty("avg_frame_rate",out var avg) && avg.GetString()?.Split('/') is [var n,var den]
                    && int.TryParse(n,out int top) && int.TryParse(den,out int bottom) && top>0 && bottom>0)
                    rate=(double)top/bottom;
                w=stream.GetProperty("width").GetInt32();h=stream.GetProperty("height").GetInt32();
                if(stream.TryGetProperty("side_data_list",out var list) && list.EnumerateArray().Any(x=>x.TryGetProperty("rotation",out var r) && Math.Abs(r.GetInt32())%180==90)) (w,h)=(h,w);
            }
            d=Math.Max(d,Duration(stream));
        }
        if(json.RootElement.TryGetProperty("format",out var fmt) && Duration(fmt)>0)d=Duration(fmt);
        Require(audio||w>0, "No video or audio in this file.");
        var kind=w==0?"audio":ImageFile(file)?"image":"video";
        Require(kind=="image" || d>0, "Could not read the media duration.");
        return new Asset{Path=file, Kind=kind, SourceFps=kind=="video"?rate:0, Width=w, Height=h, Audio=audio, Duration=kind=="image"?0:d};
    }
    public static BitmapSource Bitmap(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        var b=new BitmapImage();
        b.BeginInit(); b.StreamSource=ms; b.CacheOption=BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze();
        return b;
    }
    public static async Task<BitmapSource> Thumbnail(Asset a,CancellationToken ct,bool waveform=false,double seek=0)
    {
        List<string> args=["-v","error","-nostdin","-protocol_whitelist","file","-threads","2"];
        if(a.Kind=="video" && !waveform && seek>0)args.AddRange(["-ss",Num(seek)]);
        args.AddRange(["-i",a.Path]);
        if(waveform || a.Kind=="audio")
            args.AddRange(["-filter_complex","[0:a:0]aformat=channel_layouts=mono,aresample=4000,showwavespic=s=1800x64:colors=0x91e4cf:scale=sqrt:draw=full[wave]","-map","[wave]"]);
        else args.AddRange(["-vf","scale=288:162:force_original_aspect_ratio=increase,crop=288:162"]);
        args.AddRange(["-frames:v","1","-c:v","png","-f","image2pipe","pipe:1"]);
        return Bitmap(await Run(args,ct));
    }
    internal static string TitleImage(Clip c,int w,int h)
    {
        string key=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{c.Text,c.Size,c.Serif,c.Backdrop,c.Color,w,h}))));
        string file=Path.Combine(Storage.Cache,"frame-"+key+".png");
        if(File.Exists(file))return file;
        var ui=System.Windows.Application.Current.Dispatcher;
        if(!ui.CheckAccess())return ui.Invoke(()=>TitleImage(c,w,h));
        var vis=new DrawingVisual();
        using(var dc=vis.RenderOpen())
        {
            double size=c.Size*Math.Min(w,h)/1080.0;
            var face=new Typeface(new FontFamily(c.Serif?"Georgia":"Segoe UI"),FontStyles.Normal,c.Serif?FontWeights.Normal:FontWeights.Bold,FontStretches.Normal);
            var fill=new SolidColorBrush((Color)ColorConverter.ConvertFromString(c.Color));
            var text=new FormattedText(c.Text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,face,size,fill,1.0) {
                MaxTextWidth=w*.93, MaxTextHeight=h*.98, TextAlignment=TextAlignment.Center, Trimming=TextTrimming.CharacterEllipsis
            };
            double y=(h-text.Height)/2;
            if(c.Backdrop)
            {
                var pad=size*.32;
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(190,10,10,14)),null,new Rect((w-text.Width)/2-pad,y-pad*.45,text.Width+pad*2,text.Height+pad*.9),pad*.48,pad*.48);
            }
            var pos=new Point((w-text.MaxTextWidth)/2,y);
            var geometry=text.BuildGeometry(pos);
            dc.PushTransform(new TranslateTransform(0,Math.Max(1,size*.024)));
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(75,0,0,0)),null,geometry);
            dc.Pop();
            dc.DrawText(text,pos);
        }
        var frame=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        frame.Render(vis);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(frame));
        string temp=file+Id();
        try
        {
            using(var f=File.Create(temp))encoder.Save(f);
            if(!File.Exists(file))File.Move(temp,file);
        }
        finally{ if(File.Exists(temp))File.Delete(temp); }
        return file;
    }
    // One graph builder serves paused frames, live playback, and full-quality exports.
    public static List<string> Graph(Project doc,int first,int count,int height,bool video,bool audio)
    {
        var (w,h)=doc.Dimensions(height);
        var args=new List<string>{"-hide_banner","-v","error","-nostdin","-filter_complex_threads","3"};
        var filters=new List<string>();
        int fps=doc.Fps;
        long samples=doc.SamplesPerFrame;
        string duration=doc.Sec(count);
        if(video)filters.Add($"color=c=black:s={w}x{h}:r={fps},trim=end_frame={count},format=yuv420p[v0]");
        if(audio)filters.Add($"anullsrc=r=48000:cl=stereo,atrim=end_sample={count*samples}[a0]");
        int input=0,v=0,a=0;
        foreach(var c in doc.Clips.Where(x=>x.Start<first+count && x.End>first && !doc.Muted.Contains(x.Track))
            .OrderByDescending(x=>Array.IndexOf(doc.Tracks,x.Track)).ThenBy(x=>x.Start))
        {
            var source=c.IsTitle?null:doc.Source(c.Media);
            bool visual=video && !c.Track.StartsWith('A');
            bool sound=audio && !c.VideoOnly && source?.Audio==true && (c.Gain>0||c.Keys.Any(k=>k.Property=="gain"));
            if(!visual && !sound)continue;
            int offset=Math.Max(0,first-c.Start);
            int start=Math.Max(0,c.Start-first);
            int len=Math.Min(c.Length-offset,count-start);
            string path=source?.Path ?? TitleImage(c,w,h);
            bool still=c.IsTitle||source!.Still;
            args.AddRange(["-threads","2","-protocol_whitelist","file"]);
            int preroll=0;
            if(!still) {
                var seek=c.In+offset*c.Speed/fps;
                // The last stretched frame may lie past the final source timestamp.
                // Decode some preceding frames so fps/tpad can hold it through EOF.
                if(visual && seek>0 && (offset>0 || seek+.5>=source!.Duration))
                {
                    preroll=Math.Min((int)Math.Floor(seek*fps/c.Speed+.00001),(int)Math.Ceiling(6/c.Speed));
                    seek=Math.Max(0,seek-preroll*c.Speed/fps);
                }
                if(seek>0)args.AddRange(["-ss",Num(seek)]);
                args.AddRange(["-t",Num((preroll+len)*c.Speed/fps+.2)]);
            }
            args.AddRange(["-i",path]);
            int fi=Math.Min(c.Length,c.FadeIn),fo=Math.Min(c.Length,c.FadeOut);
            if(visual)
            {
                int boxW=Math.Max(2,(int)Math.Round(w*c.Zoom/2)*2),boxH=Math.Max(2,(int)Math.Round(h*c.Zoom/2)*2);
                string chain=$"[{input}:V:0]setpts=(PTS-STARTPTS)/{Num(c.Speed)},";
                chain+=$"scale={boxW}:{boxH}:force_original_aspect_ratio=decrease:force_divisible_by=2:reset_sar=1:flags=bicubic,setsar=1,";
                if(!still)chain+=$"fps={fps}:start_time=0:round=near,";
                else chain+=$"settb=1/{fps},setpts=N,fps={fps},";
                chain+=$"tpad=stop_mode=clone:stop_duration={Num((preroll+len)/(double)fps+.2)},trim=start_frame={preroll}:end_frame={preroll+len},settb=1/{fps},setpts=N+{offset},";
                if(c.Saturation!=1||c.Brightness!=0)chain+=$"eq=brightness={Num(c.Brightness)}:saturation={Num(c.Saturation)},";
                chain+="format=yuva420p,";
                if(c.Opacity!=1)chain+=$"colorchannelmixer=aa={Num(c.Opacity)},";
                if(fi>0)chain+=$"fade=t=in:st=0:d={doc.Sec(fi)}:alpha=1,";
                if(fo>0)chain+=$"fade=t=out:st={doc.Sec(c.Length-fo)}:d={doc.Sec(fo)}:alpha=1,";
                chain+=$"setpts=N+{start}[layer{v}]";
                filters.Add(chain);
                int dx=(int)Math.Round(c.X*w/2),dy=(int)Math.Round(c.Y*h/2);
                filters.Add($"[v{v}][layer{v}]overlay=x=(W-w)/2+({dx}):y=(H-h)/2+({dy}):eof_action=pass:repeatlast=0:enable='between(n,{start},{start+len-1})'[v{v+1}]");
                v++;
            }
            if(sound)
            {
                string chain=$"[{input}:a:0]aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo,asetpts=PTS-STARTPTS,";
                if(preroll>0)chain+=$"atrim=start_sample={(int)Math.Round(preroll*c.Speed*samples)},asetpts=PTS-STARTPTS,";
                if(c.Speed<.5)chain+=$"atempo=0.5,atempo={Num(c.Speed*2)},";
                else if(c.Speed>2)chain+=$"atempo=2,atempo={Num(c.Speed/2)},";
                else if(c.Speed!=1)chain+=$"atempo={Num(c.Speed)},";
                chain+=$"atrim=end_sample={len*samples},{Motion.Volume(c,offset,fps)},asetpts=PTS-STARTPTS+{doc.Sec(offset)}/TB,";
                if(fi>0)chain+=$"afade=t=in:st=0:d={doc.Sec(fi)},";
                if(fo>0)chain+=$"afade=t=out:st={doc.Sec(c.Length-fo)}:d={doc.Sec(fo)},";
                chain+=$"asetpts=PTS-STARTPTS,adelay=delays={start*samples}S:all=1[a{++a}]";
                filters.Add(chain);
            }
            input++;
        }
        if(audio)
        {
            var inputs=string.Concat(Enumerable.Range(0,a+1).Select(i=>$"[a{i}]"));
            filters.Add($"{inputs}amix=inputs={a+1}:duration=first:normalize=0,alimiter=limit=0.97:level=0:latency=1,atrim=end_sample={count*samples}[mix]");
        }
        string graph=string.Join(";",filters);
        args.AddRange(["-filter_complex",graph]);
        if(video)args.AddRange(["-map",$"[v{v}]"]);
        if(audio)args.AddRange(["-map","[mix]"]);
        args.AddRange(["-t",duration]);
        return args;
    }
    public static Task<byte[]> Preview(Project p,int frame,int height,CancellationToken ct,int delay=0)
        =>FrameCache.Preview(p,frame,height,ct,delay);
    internal static async Task<byte[]> RenderPreview(Project p,int frame,int height,CancellationToken ct)
    {
        if(Motion.Active(p))return await Compositor.Png(p,frame,height,ct);
        var args=Graph(p,frame,1,height,true,false);
        args.AddRange(["-frames:v","1","-c:v","png","-f","image2pipe","pipe:1"]);
        var bytes=await Run(args,ct);
        Require(bytes.Length>0,"No preview frame returned.");
        return bytes;
    }

    // Bound simultaneous decoders. A long montage should cost the same RAM as a short one.
    public static List<(int Start,int Count)> Parts(Project p,int start)
    {
        var result=new List<(int,int)>();
        var ordered=p.Clips.Where(c=>c.End>start&&!p.Muted.Contains(c.Track)).OrderBy(c=>c.Start).ToArray();
        int skip=0;
        while(start<p.Duration)
        {
            while(skip<ordered.Length && ordered[skip].End<=start)skip++;
            int end=p.Duration;
            int seen=0;
            for(int i=skip;i<ordered.Length;i++)
            {
                var c=ordered[i];
                if(c.End<=start)continue;
                // All layers active at the boundary must stay in the same segment.
                if(++seen>10&&c.Start>start){end=c.Start;break;}
            }
            Require(end>start,"Invalid timeline segment.");
            result.Add((start,end-start));
            start=end;
        }
        return result;
    }

    public static async Task Export(Project p,string path,int height,bool gpu,bool overwrite,Action<double> progress,CancellationToken ct)
    {
        Require(p.Duration>0,"Place a clip on the timeline first.");
        Require(height is 720 or 1080 or 2160, "Use 720, 1080 or 2160.");
        Require(Path.GetExtension(Local(path)).Equals(".mp4",StringComparison.OrdinalIgnoreCase),"Output must be MP4.");
        Require(!p.Assets.Any(x=>x.Path.Equals(path,StringComparison.OrdinalIgnoreCase)||string.Equals(x.ProxyPath,path,StringComparison.OrdinalIgnoreCase)), "Choose a name different from the source.");
        Require(overwrite||!File.Exists(path),"File already exists. Choose another name.");
        string tmp=Path.Combine(Path.GetDirectoryName(path)!,".frame-"+Id()+".mp4");
        var parts=Parts(p,0);
        string dir=Path.Combine(Storage.Cache,"segments-"+Id());
        var created=new List<string>();
        try
        {
            bool split=parts.Count>1;
            if(split)Directory.CreateDirectory(dir);
            var list=new StringBuilder("ffconcat version 1.0\n");
            foreach(var (first,count) in parts)
            {
                ct.ThrowIfCancellationRequested();
                bool animated=Motion.Active(p);
                var args=Graph(p,first,count,height,!animated,true);
                if(gpu)args.AddRange(["-c:v","h264_nvenc","-preset","p4","-rc","vbr","-cq","19","-b:v","0"]);
                else args.AddRange(["-c:v","libx264","-threads","6","-preset","veryfast","-crf","18"]);
                args.AddRange(["-pix_fmt","yuv420p","-ar","48000","-progress","pipe:1","-nostats"]);
                if(split)
                {
                    var name=$"part{first}.mov";
                    var file=Path.Combine(dir,name);
                    list.Append($"file {name}\nduration {p.Sec(count)}\n");
                    created.Add(file);
                    args.AddRange(["-bf","0","-video_track_timescale","120000","-c:a","pcm_s16le",file]);
                }
                else args.AddRange(["-c:a","aac","-b:a","192k","-movflags","+faststart",tmp]);
                void Update(string line){
                    if(line.StartsWith("frame=")&&int.TryParse(line[6..],out int n))progress(Math.Clamp((double)(first+n)/p.Duration,0,.999));
                }
                if(animated){
                    IProgress<string> report=new Progress<string>(Update);
                    await Compositor.Encode(p,first,count,height,args,report.Report,ct);
                }
                else await Run(args,ct,progress:Update);
            }
            if(split)
            {
                var manifest=Path.Combine(dir,"segments.ffconcat");created.Add(manifest);
                await File.WriteAllTextAsync(manifest,list.ToString(),ct);
                await Run(["-v","error","-nostdin","-protocol_whitelist","file","-f","concat","-safe","1","-i",manifest,
                    "-c:v","copy","-c:a","aac","-b:a","192k","-movflags","+faststart",tmp],ct);
            }
            ct.ThrowIfCancellationRequested();
            File.Move(tmp,path,overwrite);
            progress(1);
        }
        finally
        {
            if(File.Exists(tmp))File.Delete(tmp);
            foreach(var f in created)if(File.Exists(f))File.Delete(f);
            if(Directory.Exists(dir))Directory.Delete(dir);
        }
    }
}
