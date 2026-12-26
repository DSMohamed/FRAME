using System.Windows;
using System.Windows.Controls;
using static Frame.Format;
namespace Frame;
public record Cue(int Frame,string Label);
public partial class MainWindow
{
    internal static readonly string[] Actions=["marker","unmark","roll","slip","slide","ripple","stretch","insert","overwrite","lift","extract"];
    void Precision(string op,string? id,string track,int at,int n,string? asset,double source,string label)
    {
        var p=Doc.Clone();
        Require(Actions.Contains(op)&&Project.Tracks.Contains(track)&&at is >=0 and <=2592000 && n is >=-2592000 and <=2592000,"Invalid operation, track or frame range.");
        Clip[] Row()=>p.Clips.Where(t=>t.Track==track).OrderBy(t=>t.Start).ToArray();
        void Cut(int f)
        {
            var t=Row().FirstOrDefault(x=>x.Start<f&&x.End>f);
            if(t!=null)p.Split(t.Id,f);
        }
        void Shift(int f,int amount){foreach(var t in Row().Where(x=>x.Start>=f))t.Start+=amount;}
        void Left(Clip t,int f)
        {
            Require(t.Media==null||p.Source(t.Media).Still||t.In+(f-t.Start)*t.Speed/30>=-.000001,"Not enough source footage before this clip.");
            t.TrimLeft(f);
        }
        if(op is "marker" or "unmark"){
            p.Markers.RemoveAll(m=>m.Frame==at);
            if(op=="marker")p.Markers.Add(new(at,label));
        }
        else if(op is "insert" or "overwrite" or "lift" or "extract"){
            Require(n>0&&at+n<=2592000,"Enter a positive frame count.");
            Cut(at);
            if(op=="insert")Shift(at,n);
            else{
                Cut(at+n);
                p.Clips.RemoveAll(x=>x.Track==track&&x.Start>=at&&x.Start<at+n);
                if(op=="extract")Shift(at+n,-n);
            }
            if(op is "insert" or "overwrite")id=p.Insert(asset!,track,at,source,n).Id;
        }else{
            var c=p.Find(id);track=c.Track;at=c.Start;
            var before=Row().FirstOrDefault(x=>x.End==c.Start);
            var after=Row().FirstOrDefault(x=>x.Start==c.End);
            if(op=="slip"){
                Require(c.Media!=null&&!p.Source(c.Media).Still,"Select moving footage or audio.");
                c.In=Math.Round(c.In+n/30d,8);
            }else if(op=="stretch"){
                Require(c.Media!=null&&!p.Source(c.Media).Still&&n>0,"Enter a positive new duration for audio or video.");
                c.Speed*=c.Length/(double)n;c.Length=n;
            }else if(op=="ripple"){
                Shift(c.End,n);c.Length+=n;
            }else{
                Require(after!=null,"Requires an adjacent clip on the right.");
                Left(after!,c.End+n);
                if(op=="roll")c.Length+=n;
                else{
                    Require(before!=null,"Slide requires adjacent clips on both sides.");
                    before!.Length+=n;c.Start+=n;at=c.Start;
                }
            }
        }
        edit.Commit("Precision edit · "+op,p,id);
        Seek(at);TimelineView.Follow();
    }
    object PrecisionCommand(JsonElement o)
    {
        string op=Get(o,"action");
        Precision(op,Opt(o,"clipId")??edit.Selected,Opt(o,"track")??edit.Active?.Track??"V1",Int(o,"startFrame")??edit.Head,
            Int(o,"frames")??0,Opt(o,"assetId"),NumVal(o,"sourceSeconds")??0,Opt(o,"label")??"Marker");
        return Mcp.Text(new{edit.Revision,edit.Selected,Doc.Markers,duration=Doc.Duration});
    }
    void PrecisionClick(object? sender,RoutedEventArgs? e)
    {
        Dialog("Precision edit");
        string op="marker",track=edit.Active?.Track??"V1",asset=Doc.Assets.FirstOrDefault()?.Id??"";
        var hint=Label("");
        Action refresh=()=>{};var picker=Options(op,Actions.Select(a=>(a,Pretty(a))),x=>{op=x;refresh();});
        DialogContent.Children.Add(picker);DialogContent.Children.Add(hint);
        var position=Field("Timeline frame",edit.Head.ToString());
        var amount=Field("Frames","15");
        var name=Field("Marker name","Marker");
        var lane=Options(track,Project.Tracks.Select(a=>(a,"Track   "+a)),x=>track=x);
        DialogContent.Children.Add(lane);
        Button? media=asset==""?null:Options(asset,Doc.Assets.Select(a=>(a.Id,a.Name)),x=>asset=x);
        if(media!=null)DialogContent.Children.Add(media);
        var from=Field("Source in-point in seconds","0");
        void Show(FrameworkElement b,bool yes)=>b.Visibility=yes?Visibility.Visible:Visibility.Collapsed;
        void FieldVisible(TextBox b,bool yes){Show(b,yes);Show((FrameworkElement)DialogContent.Children[DialogContent.Children.IndexOf(b)-1],yes);}
        void Configure(){
            bool add=op is "insert" or "overwrite",range=add||op is "lift" or "extract",mark=op is "marker" or "unmark";
            FieldVisible(position,range||mark);FieldVisible(amount,!mark);FieldVisible(name,op=="marker");FieldVisible(from,add);
            Show(lane,range);if(media!=null)Show(media,add);
            hint.Text=mark?"Markers stay at fixed timeline times.":range?"Affects only the chosen track. Enter a positive duration.":op=="stretch"?"Set the selected clip’s new duration. Leave room for longer clips.":"Enter a signed frame offset for the selected clip. Roll and ripple adjust the right cut.";
        }
        refresh=Configure;Configure();
        Submit("Apply",()=>Precision(op,edit.Selected,track,position.IsVisible?int.Parse(position.Text):edit.Head,
            amount.IsVisible?int.Parse(amount.Text):0,asset,from.IsVisible?double.Parse(from.Text):0,name.Text));
    }
    void JumpEdit(bool next,bool marker)
    {
        IEnumerable<int> anchors=marker?Doc.Markers.Select(m=>m.Frame):Doc.Clips.SelectMany(c=>new[]{c.Start,c.End});
        Seek(next?anchors.Where(x=>x>edit.Head).DefaultIfEmpty(Doc.Duration).Min():anchors.Where(x=>x<edit.Head).DefaultIfEmpty(0).Max());
        TimelineView.Follow();
    }
}
