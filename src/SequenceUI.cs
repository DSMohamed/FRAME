// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Controls;
using static Frame.Format;
namespace Frame;

public partial class MainWindow
{
    object TracksCommand(JsonElement o)
    {
        string op=Get(o,"action"),t=Opt(o,"track")??"";
        if(op!="list")edit.Change("Tracks · "+op,p=>t=p.ManageTrack(op,t,Opt(o,"kind"),Opt(o,"name"),Flag(o,"enabled")));
        return Mcp.Text(new{edit.Revision,track=t,Doc.Tracks,Doc.TrackNames,Doc.SyncLocks,Doc.Muted});
    }
    object LinkCommand(JsonElement o)
    {
        string id=Get(o,"clipId"),op=Get(o,"action");
        var p=Doc.Clone();
        var mate=p.LinkClips(op,id,Opt(o,"otherClipId"),Opt(o,"audioTrack"));
        edit.Commit("A/V · "+op,p,id);
        return Mcp.Text(new{edit.Revision,clipId=id,otherClipId=mate.Id,mate.Link});
    }
    void TracksClick(object s,RoutedEventArgs e)
    {
        Dialog("Sequence tracks");
        var host=new StackPanel();
        var adds=new UniformGridPanel(2);
        foreach(string kind in new[]{"video","audio"})
            adds.Children.Add(ActionButton("+  "+Pretty(kind),()=>{
                string id="";
                edit.Change("Added "+kind,p=>id=p.ManageTrack("add","",kind));
                Show(id);
            }));
        DialogContent.Children.Add(adds);
        DialogContent.Children.Add(Label("Higher video tracks cover lower ones. Sync locks follow inserts and ripple edits, including cuts through a clip."));
        DialogContent.Children.Add(host);
        void Show(string track)
        {
            host.Children.Clear();
            host.Children.Add(Options(track,Doc.Tracks.Select(t=>(t,Doc.TrackLabel(t))),Show));
            var name=new TextBox{Text=Doc.TrackNames.GetValueOrDefault(track,""),MaxLength=40,Padding=new Thickness(7),Margin=new Thickness(0,7,0,0)};
            host.Children.Add(name);
            var actions=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
            host.Children.Add(actions);
            void ButtonFor(string label,string op,bool? enabled=null,bool available=true)
            {
                var b=ActionButton(label,()=>{
                    edit.Change("Tracks · "+op,p=>p.ManageTrack(op,track,name:name.Text,enabled:enabled));
                    Show(op=="remove"?Doc.DefaultTrack('V'):track);
                });
                b.IsEnabled=available;
                actions.Children.Add(b);
            }
            bool sync=Doc.SyncLocks.Contains(track),off=Doc.Muted.Contains(track);
            var peers=Doc.Tracks.Where(t=>t[0]==track[0]).ToArray();
            ButtonFor("Rename","rename");
            ButtonFor("Remove empty","remove",available:peers.Length>1&&!Doc.Clips.Any(c=>c.Track==track));
            ButtonFor("Move up","up",available:peers.First()!=track);
            ButtonFor("Move down","down",available:peers.Last()!=track);
            ButtonFor(sync?"Sync lock  ·  On":"Sync lock  ·  Off","sync",!sync);
            ButtonFor(off?"Enable track":"Disable track","mute",!off);
        }
        Show(edit.Active?.Track??Doc.DefaultTrack('V'));
        Submit("Done",()=>{});
    }
    void LinkControls(Clip c)
    {
        if(c.IsTitle)return;
        if(Doc.Partner(c) is {} mate){
            Inspector.Children.Add(ActionButton("Unlink from "+mate.Track,()=>edit.Change("Unlinked A/V",p=>p.LinkClips("unlink",c.Id,null,null))));
            return;
        }
        if(c.Track[0]=='V'&&!c.VideoOnly&&Doc.Source(c.Media).Audio)
            Inspector.Children.Add(ActionButton("Separate audio…",()=>{
                Dialog("Separate and link audio");
                var t=Doc.DefaultTrack('A');
                DialogContent.Children.Add(Label("Choose an audio track with room for the entire clip."));
                DialogContent.Children.Add(Options(t,Doc.Tracks.Where(x=>x[0]=='A').Select(x=>(x,Doc.TrackLabel(x))),x=>t=x));
                Submit("Separate",()=>edit.Change("Separated audio",p=>p.LinkClips("separate",c.Id,null,t)));
            }));
        var choices=Doc.Clips.Where(x=>!x.IsTitle&&x.NestId==null&&x.Track[0]!=c.Track[0]&&x.Link==null&&x.Start==c.Start&&x.Length==c.Length).ToArray();
        if(choices.Length==0)return;
        Inspector.Children.Add(ActionButton("Link aligned A/V…",()=>{
            Dialog("Link video and audio");
            string other=choices[0].Id;
            DialogContent.Children.Add(Label("The audio track supplies the sound, including after unlinking."));
            DialogContent.Children.Add(Options(other,choices.Select(x=>(x.Id,x.Track+" · "+Doc.Label(x))),x=>other=x));
            Submit("Link",()=>edit.Change("Linked A/V",p=>p.LinkClips("link",c.Id,other,null)));
        }));
    }
}
