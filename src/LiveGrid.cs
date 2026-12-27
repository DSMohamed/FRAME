// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Frame.Format;

namespace Frame;

public partial class MainWindow
{
    const int TileWidth=240,TileHeight=136,GridRate=12;
    static int GridColumns(int count)=>count switch{3 or 5 or 6=>3,7 or 8=>4,_=>2};
    static UniformGridPanel AnglePanel(int count)
    {
        int columns=GridColumns(count);
        return new UniformGridPanel(columns){Rows=(count+columns-1)/columns};
    }
    CancellationTokenSource? gridStop;
    Clip? gridClip;
    int gridFrame,gridCount,gridRevision;
    bool cuttingLive;
    int gridCuts,gridSkipped;
    Action? highlightAngle;
    string gridState="closed",gridError="";
    BitmapSource? gridImage;
    object GridInfo()=>new{state=gridState,error=gridError,clipId=gridClip?.Id,frame=gridFrame,
        presented=gridCount,skipped=gridSkipped,cuts=gridCuts,
        angle=gridClip==null?0:Array.FindIndex(gridClip.Angles,a=>a.AssetId==gridClip.Media)+1,
        revision=gridClip==null?edit.Revision:gridRevision,rate=GridRate};
    void CloseGrid()
    {
        if(gridClip==null)return;
        bool refresh=gridCuts>0;
        highlightAngle=null;
        gridStop?.Cancel();
        gridStop=null;gridClip=null;gridImage=null;gridState="closed";gridError="";
        Pause();
        if(refresh&&!closing)playback.Seek(Doc,edit.Head,true);
    }
    object ReadGrid()
    {
        Require(gridImage!=null,"Wait for the first live grid frame.");
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(gridImage!));
        using var data=new MemoryStream();
        encoder.Save(data);
        return new{content=new object[]{
            new{type="text",text=JsonSerializer.Serialize(GridInfo(),Json)},
            new{type="image",mimeType="image/png",data=Convert.ToBase64String(data.ToArray())}}};
    }
    Clip GridCut(int angle,int? at=null)
    {
        var c=gridClip??throw new ArgumentException("Open a camera grid first.");
        Require(gridRevision==edit.Revision,"Sequence changed. Reopen the grid.");
        Require(gridState is "playing" or "still" or "ended","Wait for a displayed camera frame.");
        bool continuous=gridState=="playing"&&playback.Playing&&(!at.HasValue||at==gridFrame);
        var p=Doc.Clone();
        int frame=at??gridFrame;
        var next=p.SwitchCamera(p.Find(c.Id),angle,frame,true);
        if(!continuous){
            p.Validate();
            DismissClick(null,null);
            edit.Head=frame;
        }
        // Only picture changes. Preserve the Program audio clock and the angle decoder.
        cuttingLive=continuous;
        try{edit.Commit("Cut to camera "+angle,p,next.Id);}
        finally{cuttingLive=false;}
        if(continuous){
            gridClip=next;gridRevision=edit.Revision;gridCuts++;
            highlightAngle?.Invoke();
        }
        return next;
    }
    // One bounded raw stream for all angles. Program playback owns the clock and audio.
    static List<string> GridArgs(Project p,Clip clip,int start)
    {
        var args=new List<string>{"-v","error","-nostdin","-filter_complex_threads","2"};
        var filters=new List<string>();
        for(int i=0;i<clip.Angles.Length;i++){
            var cam=clip.Angles[i];
            var a=p.Source(cam.AssetId);
            string path=p.UseProxies&&a.ProxyReady?a.ProxyPath!:a.Path;
            Require(File.Exists(path),"Missing camera · "+a.Name);
            double seek=p.CameraTime(clip,cam)+(start-clip.Start)*clip.Speed/p.Fps;
            args.AddRange(["-protocol_whitelist","file","-threads","2","-ss",Num(Math.Max(0,seek)),"-i",path]);
            filters.Add($"[{i}:V:0]setpts=(PTS-STARTPTS)/{Num(clip.Speed)},fps={GridRate}:round=up,"+
                $"scale={TileWidth}:{TileHeight}:force_original_aspect_ratio=decrease:force_divisible_by=2:reset_sar=1,"+
                $"pad={TileWidth}:{TileHeight}:(ow-iw)/2:(oh-ih)/2:black,setsar=1,format=bgra,tpad=stop_mode=clone:stop_duration=1[v{i}]");
        }
        int count=clip.Angles.Length;
        int columns=GridColumns(count);
        string layout=string.Join("|",Enumerable.Range(0,count).Select(i=>$"{i%columns*TileWidth}_{i/columns*TileHeight}"));
        filters.Add(string.Concat(Enumerable.Range(0,count).Select(i=>$"[v{i}]"))+$"xstack=inputs={count}:layout={layout}:fill=black:shortest=1[grid]");
        args.AddRange(["-filter_complex",string.Join(";",filters),"-map","[grid]","-an","-pix_fmt","bgra","-threads","1","-f","rawvideo","pipe:1"]);
        return args;
    }
    async Task RunGrid(Project p,Clip c,int start,List<Image> tiles,CancellationToken ct)
    {
        int columns=GridColumns(c.Angles.Length);
        int w=columns*TileWidth,h=((tiles.Count+columns-1)/columns)*TileHeight;
        var pixels=new byte[w*h*4];
        using var decoder=Media.Start(GridArgs(p,c,start));
        using var stop=ct.Register(()=>Media.Stop(decoder));
        var errors=decoder.StandardError.ReadToEndAsync();
        try{
            for(int i=0;;i++){
                int frame=start+(int)((long)i*p.Fps/GridRate);
                if(frame>=c.End)break;
                try{await decoder.StandardOutput.BaseStream.ReadExactlyAsync(pixels,ct);}
                catch(EndOfStreamException){throw new IOException("Camera decode ended early. "+(await errors).Trim());}
                ct.ThrowIfCancellationRequested();
                if(i==0){edit.Head=start;Clock(true);Play();gridState="playing";}
                while(playback.Playing&&edit.Head<frame)await Task.Delay(8,ct);
                ct.ThrowIfCancellationRequested();
                if(!playback.Playing||edit.Head>=c.End)break;
                if(i>0&&frame+p.Fps/GridRate<edit.Head){gridSkipped++;continue;}
                var image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);
                image.Freeze();
                for(int j=0;j<tiles.Count;j++)
                    tiles[j].Source=new CroppedBitmap(image,new Int32Rect(j%columns*TileWidth,j/columns*TileHeight,TileWidth,TileHeight));
                gridImage=image;gridFrame=frame;gridCount++;
                if(gridCuts>0&&gridClip!=null)
                    Monitor.Source=tiles[Array.FindIndex(gridClip.Angles,a=>a.AssetId==gridClip.Media)].Source;
                DialogTitle.Text="Live cameras   /   "+p.TC(frame);
            }
            while(playback.Playing&&edit.Head<c.End-1)await Task.Delay(8,ct);
            ct.ThrowIfCancellationRequested();
            gridState="ended";
        }finally{
            Media.Stop(decoder);
            if(!ct.IsCancellationRequested)Pause();
        }
    }
}
