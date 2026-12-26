// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Controls;
using static Frame.Format;
namespace Frame;

public partial class MainWindow
{
    CancellationTokenSource? warmStop;
    string warmState="idle",warmError="";
    int warmed,requested;
    object EngineStatus()=>new{edit.Revision,renderer=Engine.Info(Doc),playback=playback.Stats(),
        sourcePlayback=sourcePlayer.Stats(),warm=new{state=warmState,error=warmError,frames=warmed,total=requested}};

    void StopWarm()
    {
        warmStop?.Cancel();warmStop=null;
        if(warmState=="running")warmState="cancelled";
    }
    void ResetWarm()
    {
        StopWarm();warmState="idle";warmError="";warmed=requested=0;
    }
    void StartWarm(int start,int count)
    {
        Require(!rendering,"Wait for the export before warming the cache.");
        Require(start>=0&&start<Doc.Duration&&count>=1&&count<=240&&count<=Doc.Duration-start,
            "Choose 1–240 frames inside the sequence.");
        var (w,h)=Doc.Dimensions(360);
        Require((long)w*h*4*count<=FrameCache.LimitMB*1048576L,"Increase the cache or choose a shorter range.");
        StopWarm();Pause();
        warmStop=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        warmState="running";warmError="";warmed=0;requested=count;
        _=Warm(Doc,start,count,warmStop);
    }
    async Task Warm(Project snapshot,int start,int count,CancellationTokenSource source)
    {
        try{
            var token=source.Token;
            var progress=new Progress<int>(n=>{
                if(warmStop!=source)return;
                warmed=n;
                Status($"Caching playback  ·  {n} / {count} frames");
            });
            await Task.Run(async ()=>{
                int n=0;
                await foreach(var pixels in VideoFrames.Read(snapshot,start,count,token))
                    ((IProgress<int>)progress).Report(++n);
            },token);
            if(warmStop==source){
                warmed=count;warmState="complete";Status($"Cached {count} playback frames");
            }
        }
        catch(Exception ex){
            if(warmStop==source){
                warmState=source.IsCancellationRequested?"cancelled":"error";
                if(warmState=="error"){warmError=ex.Message;Status(warmError,true);}
            }
        }
        finally{if(warmStop==source)warmStop=null;source.Dispose();}
    }
    void ConfigureEngine(string mode,int limit,int ahead)
    {
        Require(mode is "cpu" or "auto" or "gpu","Use auto, gpu or cpu.");
        Require(mode!="gpu"||NativeRenderer.Available,NativeRenderer.Error??"Direct3D 11 unavailable.");
        Require(limit is >=0 and <=1024&&ahead is >=1 and <=24,"Use 0–1024 MiB and 1–24 read-ahead frames.");
        Require(!rendering&&!tracking,"Wait for rendering or tracking to finish.");
        Pause();sourcePlayer.Stop();SourceClock();ResetWarm();
        Engine.Mode=mode;Engine.ReadAhead=ahead;
        FrameCache.Clear(limit);
        playback.Seek(Doc,edit.Head,true);
        Status($"Motion renderer  ·  {Engine.Backend.ToUpperInvariant()}    /    {limit} MiB cache");
    }
    object EngineCommand(JsonElement o)
    {
        switch(Get(o,"action")){
            case "status":break;
            case "configure":
                ConfigureEngine(Opt(o,"mode")??Engine.Mode,Int(o,"cacheMB")??FrameCache.LimitMB,Int(o,"readAhead")??Engine.ReadAhead);
                break;
            case "clear":ResetWarm();FrameCache.Clear();break;
            case "warm":
                int start=Int(o,"startFrame")??edit.Head;
                StartWarm(start,Int(o,"lengthFrames")??Math.Min(2*Doc.Fps,Doc.Duration-start));break;
            case "cancel":StopWarm();break;
            default:throw new ArgumentException("Unknown engine action.");
        }
        return Mcp.Text(EngineStatus());
    }
    void EngineClick(object? sender,RoutedEventArgs? e)
    {
        Dialog("Playback engine");
        var mode=Engine.Mode;
        var choices=new List<(string,string)>{("auto","Automatic"),("cpu","CPU · OpenCV")};
        if(NativeRenderer.Available)choices.Add(("gpu","GPU · Direct3D 11"));
        if(mode=="gpu"&&!NativeRenderer.Available)mode="auto";
        DialogContent.Children.Add(Label(NativeRenderer.Error??NativeRenderer.Adapter??"CPU",true));
        DialogContent.Children.Add(Label("Motion layers use this renderer. Basic timelines use FFmpeg. Export encoding is a separate choice."));
        DialogContent.Children.Add(Options(mode,choices,x=>mode=x));
        var limit=Field("Frame cache in MiB  ·  0 turns it off",FrameCache.LimitMB.ToString());
        var ahead=Field("Read ahead  ·  1–24 frames",Engine.ReadAhead.ToString());
        var stats=Label(FrameCache.Summary()+"\n"+playback.Summary());
        DialogContent.Children.Add(stats);
        var row=new UniformGridPanel(2);
        row.Children.Add(ActionButton("Clear cache",()=>{
            ResetWarm();FrameCache.Clear();stats.Text=FrameCache.Summary()+"\n"+playback.Summary();
        }));
        var warm=ActionButton(warmStop!=null?"Cancel caching":"Cache next 2 s",()=>{
            if(warmStop!=null)StopWarm();
            else StartWarm(edit.Head,Math.Min(2*Doc.Fps,Doc.Duration-edit.Head));
            DismissClick(null,null);
        });
        var (w,h)=Doc.Dimensions(360);
        long need=(long)w*h*4*Math.Min(2*Doc.Fps,Doc.Duration-edit.Head);
        warm.IsEnabled=warmStop!=null||(need>0&&need<=FrameCache.LimitMB*1048576L);
        row.Children.Add(warm);DialogContent.Children.Add(row);
        Submit("Apply settings and clear cache",()=>ConfigureEngine(mode,int.Parse(limit.Text),int.Parse(ahead.Text)));
    }
}
