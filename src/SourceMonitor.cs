// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Frame.Format;
namespace Frame;

public partial class MainWindow
{
    readonly Playback sourcePlayer=new();
    Project? reel;
    int sourceHead,markIn,markOut;
    string videoTarget="",audioTarget="",routing="";
    bool updatingSource;
    readonly Image sourceImage=new(){Stretch=Stretch.Uniform};
    readonly TextBlock sourceTime=new(){FontFamily=new FontFamily("Consolas"),FontSize=12,HorizontalAlignment=HorizontalAlignment.Center};
    readonly Slider scrub=new(){IsSnapToTickEnabled=true,TickFrequency=1,IsMoveToPointEnabled=true,IsSelectionRangeEnabled=true};
    readonly Grid sourceRange=new(){Height=3,Margin=new Thickness(7,1,7,0)};
    Button? sourcePlay;
    Asset? LoadedAsset=>reel?.Assets[0];
    object? SourceInfo()=>reel==null?null:new{assetId=LoadedAsset!.Id,frame=sourceHead,durationFrames=reel.Duration,
        inFrame=markIn,outFrame=markOut,lengthFrames=markOut-markIn+1,mode=routing,videoTrack=videoTarget,audioTrack=audioTarget,playing=sourcePlayer.Playing};

    void InitSource()
    {
        ProgramScrub.ValueChanged+=(_,_)=>{
            if(updatingProgram)return;
            Seek((int)ProgramScrub.Value);TimelineView.Follow();
        };
        SourceFrame.SizeChanged+=(_,_)=>SourceClock();
        SourceFrame.PreviewMouseDown+=(_,_)=>ActivateMonitor(true);
        ProgramFrame.PreviewMouseDown+=(_,_)=>ActivateMonitor(false);
        TimelineView.PreviewMouseDown+=(_,_)=>ActivateMonitor(false);
        ShowSource.Click+=(_,_)=>ActivateMonitor(true);
        sourceRange.ColumnDefinitions.Add(new());
        sourceRange.ColumnDefinitions.Add(new());
        sourceRange.ColumnDefinitions.Add(new());
        var bar=new Border{Background=ColorOf("Accent"),CornerRadius=new CornerRadius(1)};
        Grid.SetColumn(bar,1);sourceRange.Children.Add(bar);
        sourceRange.ToolTip="Marked range · I to set In, O to set Out";
        sourcePlayer.FrameReady+=(image,f)=>{
            if(LoadedAsset?.Kind!="audio")sourceImage.Source=image;
            if(sourcePlayer.Playing){sourceHead=f;SourceClock();}
        };
        sourcePlayer.Ended+=SourceClock;
        sourcePlayer.Error+=s=>Status(s,true);
        scrub.ValueChanged+=(_,_)=>{if(!updatingSource&&reel!=null)SourceSeek((int)scrub.Value);};
    }
    void SourceClock()
    {
        if(reel==null)return;
        updatingSource=true;
        scrub.Maximum=reel.Duration-1;
        if(scrub.SelectionStart!=markIn||scrub.SelectionEnd!=markOut||sourceRange.Tag!=reel){
            scrub.SelectionStart=markIn;scrub.SelectionEnd=markOut;
            sourceRange.ColumnDefinitions[0].Width=new GridLength(markIn,GridUnitType.Star);
            sourceRange.ColumnDefinitions[1].Width=new GridLength(markOut-markIn+1,GridUnitType.Star);
            sourceRange.ColumnDefinitions[2].Width=new GridLength(reel.Duration-1-markOut,GridUnitType.Star);
            sourceRange.Tag=reel;
        }
        scrub.Value=sourceHead;updatingSource=false;
        string marks=$"IN {reel.TC(markIn)}   OUT {reel.TC(markOut)}";
        int length=markOut-markIn+1;
        sourceTime.ToolTip=marks;
        sourceTime.Text=SourceFrame.ActualWidth<392
            ?$"{reel.TC(sourceHead)}    /    {length}f selected"
            :$"{reel.TC(sourceHead)}   |   {marks}  ·  {length}f";
        if(sourcePlay!=null)sourcePlay.Content=sourcePlayer.Playing?"Pause":"Play";
    }
    void SourceSeek(int frame)
    {
        Require(reel!=null&&frame>=0&&frame<reel.Duration,"Frame outside the source.");
        sourceHead=frame;
        if(LoadedAsset!.Kind=="audio")sourcePlayer.Stop();
        else sourcePlayer.Seek(reel!,sourceHead);
        SourceClock();
    }
    void SourceClose()
    {
        sourcePlayer.Stop();reel=null;sourceImage.Source=null;sourceRange.Tag=null;
        sourceActive=false;LayoutMonitors();
    }
    void SourceOpen(Asset a)
    {
        if(playback.Playing)Pause();
        sourcePlayer.Stop();
        reel=FrameCache.Source(a,Doc.Fps,Doc.UseProxies);sourceActive=true;
        sourceImage.Source=null;
        markIn=0;markOut=reel.Duration-1;
        routing=a.Kind=="audio"?"audio":a.Audio?"both":"video";
        videoTarget=Doc.DefaultTrack('V');audioTarget=Doc.DefaultTrack('A');
        BuildSource();SourceSeek(0);
    }
    void RefreshSource()
    {
        if(LoadedAsset is not {} a)return;
        var current=Doc.Assets.Find(x=>x.Id==a.Id);
        if(current==null){SourceClose();return;}
        if(current.Path!=a.Path||current.Duration!=a.Duration){SourceOpen(current);return;}
        if(reel!.Fps!=Doc.Fps||reel.UseProxies!=Doc.UseProxies||current!=a){
            a=current;
            int old=reel.Fps;
            bool throughEnd=markOut==reel.Duration-1;
            reel=FrameCache.Source(a,Doc.Fps,Doc.UseProxies);
            int Remap(int f)=>Math.Clamp(Doc.ConvertFrame(f,old),0,reel.Duration-1);
            markIn=Remap(markIn);
            markOut=throughEnd?reel.Duration-1:Math.Clamp(Doc.ConvertFrame(markOut+1,old)-1,markIn,reel.Duration-1);
            SourceSeek(Remap(sourceHead));
        }
        if(!Doc.Tracks.Contains(videoTarget))videoTarget=Doc.DefaultTrack('V');
        if(!Doc.Tracks.Contains(audioTarget))audioTarget=Doc.DefaultTrack('A');
        BuildSource();
    }
    void BuildSource()
    {
        var a=LoadedAsset!;
        SourcePanel.Children.Clear();LayoutMonitors();
        var header=new DockPanel{Height=48,Margin=new Thickness(5,0,0,0)};
        void Add(UIElement element,Dock side=Dock.Bottom){
            DockPanel.SetDock(element,side);SourcePanel.Children.Add(element);
        }
        Button Small(string label,Action act,bool primary=false){
            var b=ActionButton(label,act,primary);
            b.Padding=new Thickness(5,2,5,2);b.FontSize=12;b.MinHeight=26;b.Height=28;b.Margin=new Thickness(2,3,2,3);
            return b;
        }
        var close=Small("×",SourceClose);close.ToolTip="Close Source  ·  Esc";
        DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
        var layout=Small(dual?"Solo":"Dual",()=>{dual=!dual;BuildSource();});
        layout.ToolTip="Toggle side-by-side monitors";
        DockPanel.SetDock(layout,Dock.Right);header.Children.Add(layout);
        if(!dual){
            var program=Small("Program",()=>ActivateMonitor(false));
            DockPanel.SetDock(program,Dock.Right);header.Children.Add(program);
        }
        header.Children.Add(new TextBlock{Text="Source   /   "+a.Name,ToolTip=a.Name,TextTrimming=TextTrimming.CharacterEllipsis,
            VerticalAlignment=VerticalAlignment.Center,FontSize=13,FontWeight=FontWeights.SemiBold});
        Add(header,Dock.Top);
        var patch=new StackPanel{Orientation=Orientation.Horizontal};
        Button Pick(string selected,IEnumerable<string> ids,Action<string> cb){
            var b=Options(selected,ids.Select(x=>(x,Pretty(x))),cb);
            b.FontSize=12;b.Padding=new Thickness(4,2,4,2);b.Margin=new Thickness(1,3,1,3);return b;
        }
        var mode=Pick(routing,a.Kind=="audio"?["audio"]:a.Audio?["both","video","audio"]:["video"],x=>{routing=x;BuildSource();});
        var v=Pick(videoTarget,Doc.Tracks.Where(x=>x[0]=='V'),x=>videoTarget=x);
        var sound=Pick(audioTarget,Doc.Tracks.Where(x=>x[0]=='A'),x=>audioTarget=x);
        v.IsEnabled=routing!="audio";sound.IsEnabled=routing!="video";
        v.ToolTip=Doc.TrackLabel(videoTarget);sound.ToolTip=Doc.TrackLabel(audioTarget);
        patch.Children.Add(mode);patch.Children.Add(v);patch.Children.Add(sound);
        patch.Children.Add(Small("Insert",()=>SourceEdit("insert",edit.Head),true));
        patch.Children.Add(Small("Overwrite",()=>SourceEdit("overwrite",edit.Head)));
        void FitBar(FrameworkElement element){
            if(element.Parent is Viewbox old)old.Child=null;
            Add(new Viewbox{Child=element,StretchDirection=StretchDirection.DownOnly});
        }
        FitBar(patch);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
        foreach(var item in new[]{("‹","prev"),("Play","toggle"),("›","next"),("In  I","markIn"),("Out  O","markOut"),("Clear","clear")})
        {
            var b=Small(item.Item1,()=>SourceAction(item.Item2));
            if(item.Item2=="toggle")sourcePlay=b;
            buttons.Children.Add(b);
        }
        FitBar(buttons);FitBar(sourceTime);Add(scrub);Add(sourceRange);
        if(sourceImage.Parent is Border parent)parent.Child=null;
        if(a.Kind=="audio"&&TimelineView.Thumbs.TryGetValue(a.Id,out var wave))sourceImage.Source=wave;
        Add(new Border{Background=Brushes.Black,Child=sourceImage});
        SourceClock();
    }
    void SourceAction(string action,int? frame=null)
    {
        Require(reel!=null,"Open an asset in Source first.");
        int f=frame??sourceHead;
        Require(f>=0&&f<reel!.Duration,"Frame outside the source.");
        if(action=="toggle")action=sourcePlayer.Playing?"pause":"play";
        switch(action){
            case "prev":SourceSeek(Math.Max(0,f-1));break;
            case "next":SourceSeek(Math.Min(reel!.Duration-1,f+1));break;
            case "seek":SourceSeek(frame??throw new ArgumentException("Specify frame."));break;
            case "play":
                ActivateMonitor(true);sourceHead=f==reel!.Duration-1?0:f;
                sourcePlayer.Play(reel,sourceHead,muted);break;
            case "pause":sourcePlayer.Stop();break;
            case "markIn":Require(f<=markOut,"In must be at or before Out.");markIn=f;break;
            case "markOut":Require(f>=markIn,"Out must be at or after In.");markOut=f;break;
            case "clear":markIn=0;markOut=reel!.Duration-1;break;
            default:throw new ArgumentException("Unknown source action.");
        }
        SourceClock();
    }
    string[] SourceEdit(string op,int at)
    {
        var a=LoadedAsset??throw new InvalidOperationException("Open an asset first.");
        var p=Doc.Clone();
        int length=markOut-markIn+1;
        string[] rows=routing=="both"?[videoTarget,audioTarget]:routing=="video"?[videoTarget]:[audioTarget];
        p.RangeEdit(rows,op,at,length);
        var clips=rows.Select(t=>p.Insert(a.Id,t,at,markIn/(double)p.Fps,length)).ToArray();
        if(routing=="both")p.LinkClips("link",clips[0].Id,clips[1].Id,null);
        if(routing=="video")clips[0].VideoOnly=true;
        edit.Commit("Source · "+op,p,clips[0].Id);
        sourcePlayer.Stop();SourceClock();Seek(at+length);TimelineView.Follow();
        return clips.Select(c=>c.Id).ToArray();
    }
    object SourceCommand(JsonElement o)
    {
        var op=Get(o,"action");
        string[] ids=[];
        if(op=="open")SourceOpen(Doc.Source(Get(o,"assetId")));
        else if(op=="close")SourceClose();
        else if(op!="status"){
            var a=LoadedAsset??throw new InvalidOperationException("Open an asset first.");
            Require(Opt(o,"assetId") is not {} id||id==a.Id,"The open source changed.");
            if(op is "patch" or "insert" or "overwrite"){
                string v=Opt(o,"videoTrack")??videoTarget,s=Opt(o,"audioTrack")??audioTarget,m=Opt(o,"mode")??routing;
                int i=Int(o,"inFrame")??markIn,j=Int(o,"outFrame")??markOut;
                Require(i>=0&&i<=j&&j<reel!.Duration,"Use an inclusive range inside the source.");
                Require(Doc.Tracks.Contains(v)&&v[0]=='V'&&Doc.Tracks.Contains(s)&&s[0]=='A',"Invalid source patch tracks.");
                Require(m is "both" or "video" or "audio" && (m=="audio"||a.Kind!="audio")&&(m=="video"||a.Audio),"Unavailable source stream.");
                var old=(markIn,markOut,videoTarget,audioTarget,routing);
                (markIn,markOut,videoTarget,audioTarget,routing)=(i,j,v,s,m);
                try{if(op!="patch")ids=SourceEdit(op,Int(o,"startFrame")??edit.Head);}
                catch{(markIn,markOut,videoTarget,audioTarget,routing)=old;throw;}
                BuildSource();
            }else SourceAction(op,Int(o,"frame"));
        }
        return Mcp.Text(new{edit.Revision,source=SourceInfo(),clipIds=ids,playhead=edit.Head});
    }
    bool SourceKey(Key key)
    {
        string? action=key switch{Key.I=>"markIn",Key.O=>"markOut",Key.Left=>"prev",Key.Right=>"next",Key.Space=>"toggle",_=>null};
        if(action!=null)Try(()=>SourceAction(action));
        else if(key is Key.OemComma or Key.OemPeriod)Try(()=>SourceEdit(key==Key.OemComma?"insert":"overwrite",edit.Head));
        else if(key==Key.Escape)SourceClose();
        else return false;
        return true;
    }
}
