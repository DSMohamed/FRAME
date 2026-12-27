// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Controls;
using static Frame.Format;
namespace Frame;

public partial class Project
{
    // Integral rates with a whole number of 48 kHz samples per frame.
    public static readonly int[] Rates=[24,25,30,48,50,60];
    public static readonly int[] Sizes=[720,1080,2160];
    public int Fps {get;set;}=30;
    public int ShortEdge {get;set;}=1080;
    [JsonIgnore] public int MaxFrame=>86400*Fps;
    [JsonIgnore] public int SamplesPerFrame=>48000/Fps;
    public int Frames(double seconds)=>checked((int)Math.Round(seconds*Fps,MidpointRounding.AwayFromZero));
    public string Sec(int frame)=>Num(frame/(double)Fps);
    public string TC(int f)=>$"{f/Fps/3600:00}:{f/Fps/60%60:00}:{f/Fps%60:00}:{f%Fps:00}";
    public string Short(int f)=>$"{f/Fps/60:00}:{f/Fps%60:00}";
    public int ConvertFrame(int frame,int from)=>checked((int)Math.Round(frame*(double)Fps/from,MidpointRounding.AwayFromZero));
    public static string NearestRatio(Asset a)=>Ratios.MinBy(r=>{
        var (w,h)=new Project{Ratio=r}.Dimensions(1080);
        return Math.Abs(Math.Log(Math.Max(1,a.Width)*(double)h/(Math.Max(1,a.Height)*w)));
    })!;

    // Only invoked on a private clone. Round shared boundaries once so adjacent
    // cuts and linked partners stay aligned. Source in-points remain in seconds.
    public void Configure(int rate,int size,string ratio)
    {
        Require(Rates.Contains(rate)&&Sizes.Contains(size)&&Ratios.Contains(ratio),"Unsupported sequence settings.");
        ShortEdge=size;Ratio=ratio;
        if(rate==Fps)return;
        int old=Fps;
        Fps=rate;
        int Map(int n)=>ConvertFrame(n,old);
        List<Cue> RetimeMarkers(List<Cue> markers){
            var moved=markers.Select(m=>m with {Frame=Map(m.Frame)}).ToList();
            Require(moved.DistinctBy(m=>m.Frame).Count()==moved.Count,"Two markers would share a frame. Move one first.");
            return moved;
        }
        Markers=RetimeMarkers(Markers);
        Nests=Nests.Select(n=>n with {Length=Map(n.Length),Markers=RetimeMarkers(n.Markers)}).ToList();
        foreach(var c in Clips.Concat(Parent??[]).Concat(Nests.SelectMany(n=>n.Clips)))
        {
            if(c.NestId!=null)c.In=Frames(c.In)/(double)Fps;
            if(c.Angles.Length!=0)c.Angles=c.Angles.Select(a=>a with {OffsetFrames=Map(a.OffsetFrames)}).ToArray();
            int start=Map(c.Start),length=Map(c.End)-start;
            Require(length>0,"A clip would be shorter than one frame. Lengthen it first.");
            c.Keys=c.Keys.Select(k=>{
                int f=Map(c.Start+k.Frame)-start;
                if(k.Frame>=0&&k.Frame<c.Length)f=Math.Clamp(f,0,length-1);
                return k with {Frame=f};
            }).ToArray();
            Require(c.Keys.DistinctBy(k=>(k.Property,k.Frame)).Count()==c.Keys.Length,
                "Two keyframes would merge. Space them apart or choose a higher frame rate.");
            c.Start=start;c.Length=length;
            c.FadeIn=c.FadeIn==0?0:Math.Max(1,Map(c.FadeIn));
            c.FadeOut=c.FadeOut==0?0:Math.Max(1,Map(c.FadeOut));
            if(c.Transition!="none"){
                c.TransitionFrames=Math.Max(1,Map(c.TransitionFrames));
                Require(c.TransitionFrames<=300,"Shorten transitions to fit the 300-frame limit.");
            }
        }
    }
}

public partial class MainWindow
{
    object SequenceInfo()
    {
        var (width,height)=Doc.Dimensions(Doc.ShortEdge);
        return new{Doc.Fps,Doc.Ratio,Doc.ShortEdge,width,height,Doc.SamplesPerFrame,
            timecode=Doc.TC(edit.Head),durationSeconds=Doc.Duration/(double)Doc.Fps,
            rates=Project.Rates,sizes=Project.Sizes,ratios=Project.Ratios};
    }
    static (int Rate,int Size,string Ratio) MatchSettings(Asset a)
    {
        Require(a.Kind=="video"&&a.SourceFps>0,"Choose video with a known frame rate.");
        return (Project.Rates.MinBy(f=>Math.Abs(f-a.SourceFps)),
            Project.Sizes.MinBy(s=>Math.Abs(s-Math.Min(a.Width,a.Height))),Project.NearestRatio(a));
    }
    void ApplySettings(int fps,int size,string ratio)
    {
        if((fps,size,ratio)==(Doc.Fps,Doc.ShortEdge,Doc.Ratio))return;
        edit.Change($"Sequence   ·   {ratio}   /   {fps} fps",p=>p.Configure(fps,size,ratio));
    }
    async Task<object> SequenceCommand(JsonElement o)
    {
        switch(Get(o,"action")){
            case "status":break;
            case "set":
                ApplySettings(Int(o,"fps")??Doc.Fps,Int(o,"shortEdge")??Doc.ShortEdge,Opt(o,"ratio")??Doc.Ratio);
                break;
            case "match":
                var a=Doc.Source(Get(o,"assetId"));
                int rev=edit.Revision;
                var match=MatchSettings(a.SourceFps>0?a:await Media.Probe(a.Path,lifetime.Token));
                Require(edit.Revision==rev&&!Curtain.IsVisible&&!closing,"The editor changed during format detection. Try again.");
                ApplySettings(match.Rate,match.Size,match.Ratio);
                break;
            default:throw new ArgumentException("Unknown sequence action.");
        }
        return Mcp.Text(new{edit.Revision,sequence=SequenceInfo()});
    }
    void RatioClick(object? s,RoutedEventArgs? e)
    {
        Dialog("Sequence settings");
        int fps=Doc.Fps,size=Doc.ShortEdge;
        string ratio=Doc.Ratio;
        var summary=Label("",true);
        DialogContent.Children.Add(summary);
        List<Action> redraw=[];
        void Paint(){
            var (w,h)=new Project{Ratio=ratio}.Dimensions(size);
            summary.Text=$"{w} × {h}    /    {fps} fps    /    Stereo 48 kHz";
            foreach(var draw in redraw)draw();
        }
        void Row<T>(string label,T[] values,Func<T> get,Action<T> set)
        {
            var title=Label(label);title.Margin=new Thickness(0,14,0,2);DialogContent.Children.Add(title);
            var row=new UniformGridPanel(values.Length);
            foreach(var v in values){
                var b=ActionButton(v!.ToString()!,()=>{set(v);Paint();});
                b.Padding=new Thickness(3);b.Margin=new Thickness(0,3,5,4);
                redraw.Add(()=>{bool active=Equals(get(),v);b.Foreground=ColorOf(active?"Accent":"Dim");b.BorderBrush=ColorOf(active?"Accent":"Line");});
                row.Children.Add(b);
            }
            DialogContent.Children.Add(row);
        }
        Row("Frame rate",Project.Rates,()=>fps,x=>fps=x);
        Row("Aspect ratio",Project.Ratios,()=>ratio,x=>ratio=x);
        Row("Short edge in pixels   ·   Default export size",Project.Sizes,()=>size,x=>size=x);
        if(LoadedAsset is {Kind:"video"} asset){
            var match=new Button{Content="Match Source   ·   nearest preset",Style=(Style)FindResource("Quiet"),Margin=new Thickness(0,5,0,3)};
            match.ToolTip=asset.Name;
            match.Click+=async (_,_)=>{
                match.IsEnabled=false;
                try{
                    var a=asset.SourceFps>0?asset:await Media.Probe(asset.Path,lifetime.Token);
                    (fps,size,ratio)=MatchSettings(a);Paint();
                    match.Content=$"Source   ·   {a.Width} × {a.Height}   /   {a.SourceFps:0.###} fps";
                }catch(Exception ex){match.Content=ex.Message;}
                finally{match.IsEnabled=true;}
            };
            DialogContent.Children.Add(match);
        }
        Paint();
        var note=Label("Changing frame rate rounds cuts, markers and animation to the nearest frame. Undo restores the original timing.");
        note.Margin=new Thickness(0,12,0,9);DialogContent.Children.Add(note);
        Submit("Apply settings",()=>ApplySettings(fps,size,ratio));
    }
}
