// SPDX-License-Identifier: MPL-2.0
using OpenCvSharp;
using static Frame.Format;
namespace Frame;

public record SelectionBox(double Left,double Top,double Width,double Height);
public record TrackPoint(int Frame,double X,double Y,double Width,double Height,double Score);
record TrackingRun(Project Project,Clip Clip,SelectionBox Box,int Start,int Count,int Revision);

static class ObjectTracker
{
    public static Project Isolate(Project project,Clip clip)
    {
        Require(clip.Track.StartsWith('V')&&project.Source(clip.Media).Kind=="video","Select a video on a video track.");
        return new Project{Fps=project.Fps,Tracks=project.Tracks,Ratio=project.Ratio,Assets=[project.Source(clip.Media)],Clips=[clip with {Transition="none"}]};
    }
    public static List<TrackPoint> Analyze(TrackingRun run,Action<int> report,CancellationToken ct)
    {
        var box=run.Box;
        using var comp=new Compositor(Isolate(run.Project,run.Clip),360,ct);
        int w=comp.Surface.Width,h=comp.Surface.Height;
        Require(box.Left>=0 && box.Top>=0 && box.Width*w>=9 && box.Height*h>=9 &&
            box.Left+box.Width<=1.00001 && box.Top+box.Height<=1.00001 && box.Width*box.Height<=.48,
            "Draw a box at least 9 pixels wide and high and smaller than half the preview.");
        int bw=(int)Math.Round(box.Width*w),bh=(int)Math.Round(box.Height*h);
        int left=Math.Clamp((int)Math.Round(box.Left*w),0,w-bw),top=Math.Clamp((int)Math.Round(box.Top*h),0,h-bh);
        using var frame=new Mat();
        comp.Render(run.Start);
        Cv2.CvtColor(comp.Surface,frame,ColorConversionCodes.BGRA2BGR);
        using var region=new Mat(frame,new Rect(left,top,bw,bh));
        using var anchor=region.Clone();
        using var template=anchor.Clone();
        Cv2.MeanStdDev(template,out var mean,out var sigma);
        bool flat=sigma.Val0+sigma.Val1+sigma.Val2<10;
        Require(!flat||mean.Val0+mean.Val1+mean.Val2>25,"Choose a feature with texture or an edge, away from black bars.");
        var mode=flat?TemplateMatchModes.SqDiffNormed:TemplateMatchModes.CCoeffNormed;
        double x=left+bw/2d,y=top+bh/2d,vx=0,vy=0;
        List<TrackPoint> result=[new(run.Start,x/w,y/h,bw/(double)w,bh/(double)h,1)];
        int tw=bw,th=bh;
        for(int i=1;i<run.Count;i++)
        {
            ct.ThrowIfCancellationRequested();
            comp.Render(run.Start+i);Cv2.CvtColor(comp.Surface,frame,ColorConversionCodes.BGRA2BGR);
            int radius=Math.Clamp((int)(Math.Max(tw,th)*.48+Math.Max(Math.Abs(vx),Math.Abs(vy))),25,96);
            int sx=Math.Clamp((int)(x+vx-tw*.5)-radius,0,w-1),sy=Math.Clamp((int)(y+vy-th*.5)-radius,0,h-1);
            int ex=Math.Clamp((int)(x+vx+tw*.5)+radius,sx+1,w),ey=Math.Clamp((int)(y+vy+th*.5)+radius,sy+1,h);
            using var search=new Mat(frame,new Rect(sx,sy,ex-sx,ey-sy));
            double best=-2;
            Rect chosen=default;
            using var scores=new Mat();
            using var resized=new Mat();
            foreach(double scale in new[]{1d,.945,1.055})
            {
                int rw=(int)Math.Round(tw*scale);
                int rh=(int)Math.Round((double)bh*rw/bw);
                if(rw<8||rh<8||rw>search.Width||rh>search.Height||rw<bw*.55||rw>bw*1.85)continue;
                Cv2.Resize(template,resized,new Size(rw,rh));
                Cv2.MatchTemplate(search,resized,scores,mode);
                Cv2.MinMaxLoc(scores,out double min,out double max,out Point minPt,out Point maxPt);
                var pt=flat?minPt:maxPt;
                double score=(flat?1-min:max)-(scale==1?0:.016);
                if(score>best)
                {
                    best=score;chosen=new Rect(sx+pt.X,sy+pt.Y,rw,rh);
                }
            }
            if(best<(flat?.84:.49))break;
            tw=chosen.Width;th=chosen.Height;
            double nextX=chosen.X+tw/2d,nextY=chosen.Y+th/2d;
            vx=.65*(nextX-x)+.35*vx;vy=.65*(nextY-y)+.35*vy;x=nextX;y=nextY;
            if(!flat&&best>.78)
            {
                using var current=new Mat(frame,chosen);
                Cv2.Resize(current,resized,anchor.Size());
                Cv2.AddWeighted(template,.83,resized,.17,0,template);
                Cv2.AddWeighted(template,.96,anchor,.04,0,template);
            }
            result.Add(new(run.Start+i,x/w,y/h,(double)tw/w,(double)th/h,Math.Round(best,4)));
            if(i%3==0)report(i+1);
        }
        return result;
    }
    // Keep endpoints and directional changes. Interpolation error stays below a preview pixel.
    public static IEnumerable<TrackPoint> Simplify(List<TrackPoint> path)
    {
        var keep=new SortedSet<int>{0,path.Count-1};
        Stack<(int a,int b)> todo=new();todo.Push((0,path.Count-1));
        while(todo.Count>0)
        {
            var (a,b)=todo.Pop();
            int pivot=-1;double worst=.0015;
            for(int i=a+1;i<b;i++)
            {
                double u=(i-a)/(double)(b-a);
                double Error(double x,double left,double right)=>Math.Abs(x-left-(right-left)*u);
                var p=path[i];var l=path[a];var r=path[b];
                double diff=Math.Max(Math.Max(Error(p.X,l.X,r.X),Error(p.Y,l.Y,r.Y)),Math.Max(Error(p.Width,l.Width,r.Width),Error(p.Height,l.Height,r.Height)));
                if(diff>worst){worst=diff;pivot=i;}
            }
            if(pivot>=0){keep.Add(pivot);todo.Push((a,pivot));todo.Push((pivot,b));}
        }
        return keep.Select(i=>path[i]);
    }
}

public partial class MainWindow
{
    CancellationTokenSource? trackStop;
    Task? trackTask;
    bool tracking=>trackTask!=null&&!trackTask.IsCompleted;
    string trackState="idle",trackNote="",trackResultId="";
    List<TrackPoint> trackPath=[];
    TrackingRun? trackingRun;
    int pointsRead;
    object TrackingInfo(bool path)=>new{state=trackState,message=trackNote,processed=pointsRead,total=trackingRun?.Count??0,
        revision=edit.Revision,sourceRevision=trackingRun?.Revision,appliedClipId=trackResultId,points=path?trackPath:null};
    void StartTrack(Clip c,SelectionBox box,int first,int count,string mode,string? target,string text,double dx,double dy,double strength)
    {
        Require(!tracking,"Tracking is already running.");
        ObjectTracker.Isolate(Doc,c);
        Require(first>=c.Start && count>=2 && count<=1800 && first<=c.End-count,"Track between 2 and 1800 frames within the selected video.");
        Require(mode is "analyze" or "label" or "blur" or "follow","Invalid tracking mode.");
        Require(dx is >=-1 and <=1 && dy is >=-1 and <=1 && strength is >=1 and <=80,"Tracking offsets or blur strength outside range.");
        if(mode=="follow")
        {
            var overlay=Doc.Find(target);
            Require(overlay.Id!=c.Id && overlay.Track[0]!='A' && overlay.Start<=first && overlay.End>=first+count,
                "Choose a separate title or video overlay spanning the entire tracking range.");
        }
        if(mode=="label")Require(!Doc.Clips.Any(t=>t.IsTitle&&t.Start<first+count&&t.End>first),"Move overlapping titles or choose a shorter range.");
        Pause();
        trackStop?.Dispose();trackStop=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        trackingRun=new TrackingRun(Doc,c,box,first,count,edit.Revision);
        pointsRead=0;trackState="running";trackPath=[];trackNote="";trackResultId="";
        TrackingButton.Content="Tracking…";Status("Tracking the selected region. Keep the timeline unchanged.");
        trackTask=TrackAsync(trackingRun,mode,target,text,dx,dy,strength,trackStop.Token);
    }
    async Task TrackAsync(TrackingRun run,string mode,string? target,string text,double dx,double dy,double strength,CancellationToken ct)
    {
        try
        {
            IProgress<int> report=new Progress<int>(value=>{
                if(trackingRun==run&&trackState=="running"){pointsRead=value;TrackingButton.Content=$"Track {100*value/run.Count}%";}
            });
            var path=await Task.Run(()=>ObjectTracker.Analyze(run,report.Report,ct),ct);
            ct.ThrowIfCancellationRequested();
            Require(edit.Revision==run.Revision,"Timeline changed. Run tracking again.");
            trackPath=path;pointsRead=path.Count;
            Require(path.Count>1,"Target lost immediately. Choose a box with distinctive edges.");
            bool lost=path.Count<run.Count;
            trackState=lost?"partial":"complete";
            trackNote=lost?$"Lost the target at frame {path[^1].Frame+1}. Tracked {path.Count} frames.":$"Tracked {path.Count} frames.";
            if(mode!="analyze")ApplyTrack(mode,target,text,dx,dy,strength);
            Status(trackNote,lost);
        }
        catch(Exception ex)
        {
            trackState=ct.IsCancellationRequested?"cancelled":"error";
            trackNote=ct.IsCancellationRequested?"Tracking cancelled.":ex.Message;
            Status(trackNote,true);
        }
        finally{TrackingButton.Content="Track";}
    }
    void ApplyTrack(string mode,string? target,string text,double dx,double dy,double strength)
    {
        var run=trackingRun??throw new InvalidOperationException("Start a tracking job first.");
        Require(run.Revision==edit.Revision && trackPath.Count>1 && trackState is "complete" or "partial","No valid tracking path for this revision.");
        Require(mode is "blur" or "label" or "follow","Use blur, label or follow.");
        Require(dx is >=-1 and <=1 && dy is >=-1 and <=1 && strength is >=1 and <=80,"Invalid offset or blur amount.");
        var p=Doc.Clone();
        Clip c;
        if(mode=="label"){
            c=p.Title(text,run.Start,trackPath.Count);c.Backdrop=true;c.Size=52;
        }
        else if(mode=="blur")c=p.Find(run.Clip.Id);
        else {
            c=p.Find(target);
            Require(c.Id!=run.Clip.Id && c.Track[0]!='A' && c.Start<=run.Start && c.End>trackPath[^1].Frame,"Target must be a separate title or video layer covering the motion.");
        }
        string[] props=mode=="blur"?["maskX","maskY","maskW","maskH","maskBlur"]:["x","y"];
        int start=run.Start-c.Start,end=trackPath[^1].Frame-c.Start;
        var keys=c.Keys.Where(k=>!props.Contains(k.Property)||k.Frame<start||k.Frame>end).ToList();
        foreach(var v in ObjectTracker.Simplify(trackPath))
        {
            int frame=v.Frame-c.Start;
            if(mode=="blur"){
                keys.Add(new("maskX",frame,v.X,"linear"));keys.Add(new("maskY",frame,v.Y,"linear"));
                keys.Add(new("maskW",frame,Math.Min(1,v.Width*1.13),"linear"));keys.Add(new("maskH",frame,Math.Min(1,v.Height*1.13),"linear"));
            }else{
                keys.Add(new("x",frame,Math.Clamp((v.X-.5)*2+dx,-1,1),"linear"));
                keys.Add(new("y",frame,Math.Clamp((v.Y-.5)*2+dy,-1,1),"linear"));
            }
        }
        c.Keys=keys.OrderBy(k=>k.Frame).ToArray();
        if(mode=="blur"){
            if(start>0)Motion.Put(c,new("maskBlur",start-1,0,"hold"));
            Motion.Put(c,new("maskBlur",start,strength,"hold"));
            if(end+1<c.Length)Motion.Put(c,new("maskBlur",end+1,0,"hold"));
        }
        edit.Commit($"Tracked {trackPath.Count} frames",p,c.Id);trackResultId=c.Id;
        Seek(run.Start);TimelineView.Follow();
    }
}
