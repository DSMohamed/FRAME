// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using static Frame.Format;
namespace Frame;

public partial class MainWindow
{
    static JsonElement Args(object value)=>JsonSerializer.SerializeToElement(value,Json);
    void AddDialog(UIElement item)=>DialogContent.Children.Add(item);
    void Finish(Action command)
    {
        command();DismissClick(null,null);
    }
    async void RunMedia(Func<Task> command)
    {
        DismissClick(null,null);
        try{await command();}catch(Exception e){Status(e.Message,true);}
    }
    void RefreshLibraryBar()
    {
        if(currentBin is not (null or "loose" or "offline")&&!Doc.Bins.Any(b=>b.Id==currentBin))currentBin=null;
        string filter=currentBin switch{null=>"All media","loose"=>"Unfiled","offline"=>"Offline",_=>Doc.BinLabel(Doc.Bins.First(b=>b.Id==currentBin))};
        BinCaption.Text=(proxyState=="running"?"Creating proxy":search!=""?"Find · "+search:filter)+"   ▾";
        LibraryButton.ToolTip=filter+"   /   Bins, search, relink and proxy preferences";
        AssembleButton.Content=Doc.EditingNest==null?"Sequences":"Sequences ↑";
        AssembleButton.Foreground=ColorOf(Doc.EditingNest==null?"Ink":"Accent");
        string stamp=string.Join("|",Doc.Assets.Select(a=>a.Id+"="+a.Path));
        if(stamp!=thumbnailStamp){
            thumbnailStamp=stamp;TimelineView.Thumbs.Clear();thumbnailJobs.Clear();
        }
    }
    string thumbnailStamp="";
    void LibraryClick(object? sender,RoutedEventArgs? e)
    {
        Dialog("Media bins");
        var query=Field("Find by filename",search);
        void Show(string? id){currentBin=id;search=query.Text.Trim();RenderBin();DismissClick(null,null);}
        var filters=new UniformGridPanel(3);
        void Filter(string label,string? id)=>filters.Children.Add(ActionButton(label,()=>Show(id),currentBin==id));
        Filter("All",null);Filter("Unfiled","loose");Filter("Offline","offline");AddDialog(filters);
        foreach(var b in Doc.Bins.OrderBy(Doc.BinLabel)){
            var row=new DockPanel();
            var manage=ActionButton("Edit",()=>ManageBin(b));DockPanel.SetDock(manage,Dock.Right);
            row.Children.Add(manage);
            var open=ActionButton($"{Doc.BinLabel(b)}    ·    {Doc.Assets.Count(a=>Doc.BinPath(a.BinId).Any(x=>x.Id==b.Id))}",()=>Show(b.Id),b.Id==currentBin);
            open.Margin=new Thickness(0,5,6,3);row.Children.Add(open);AddDialog(row);
        }
        AddDialog(ActionButton("+   New bin",()=>ManageBin(null)));
        AddDialog(Label("Right-click media to move it, replace a file or prepare a proxy. New imports use the selected bin."));
        var recurse=new CheckBox{Content="Include subfolders when relinking",Foreground=ColorOf("Ink")};
        AddDialog(recurse);
        AddDialog(ActionButton("Relink offline media in a folder…",()=>{
            var picker=new OpenFolderDialog{Title="Match missing filenames"};
            if(picker.ShowDialog(this)==true)RunMedia(()=>RelinkCommand(Args(new{action="folder",path=picker.FolderName,recursive=recurse.IsChecked==true})));
        }));
        AddDialog(ActionButton(Doc.UseProxies?"Proxy previews on   ·   Switch to originals":"Original previews   ·   Enable proxies",
            ()=>RunMedia(()=>ProxyCommand(Args(new{action="enable",enabled=!Doc.UseProxies})))));
        if(proxyBusy)AddDialog(ActionButton($"Cancel proxy   ·   {proxyProgress:P0}",()=>proxyStop?.Cancel()));
        if(CanRetryProxy){
            AddDialog(Label(proxyError));
            AddDialog(ActionButton($"Retry {proxyQueue.Length} proxies · {proxyEdge}px",()=>RunMedia(()=>ProxyCommand(Args(new{action="retry"})))));
        }
        var pending=Doc.Assets.Where(a=>VisibleAsset(a)&&a.Kind=="video"&&a.Online&&!a.ProxyReady).Take(256).Select(a=>a.Id).ToArray();
        if(!proxyBusy&&pending.Length>0)AddDialog(ActionButton($"Generate missing proxies · {pending.Length} visible · 960",()=>
            RunMedia(()=>ProxyCommand(Args(new{action="generate",assetIds=pending})))));
        Submit("Apply filter",()=>{search=query.Text.Trim();RenderBin();});
    }
    void ManageBin(MediaBin? b)
    {
        Dialog(b==null?"New media bin":"Edit bin");
        var name=Field("Bin name",b?.Name??"");
        string parent=b==null?Doc.Bins.Find(x=>x.Id==currentBin)?.Id??"":b.ParentId??"";
        AddDialog(Label("Parent bin"));
        AddDialog(Options(parent,Doc.Bins.Where(x=>b==null||!Doc.BinPath(x.Id).Contains(b)).Select(x=>(x.Id,Doc.BinLabel(x))).Prepend(("","Top level")),x=>parent=x));
        if(b!=null)AddDialog(ActionButton("Move bin and contents",()=>Finish(()=>BinCommand(Args(new{action="reparent",binId=b.Id,parentId=parent==""?null:parent})))));
        Submit(b==null?"Create bin":"Rename",()=>{
            BinCommand(Args(new{action=b==null?"create":"rename",binId=b?.Id,name=name.Text,parentId=parent==""?null:parent}));
            currentBin=b?.Id??Doc.Bins.Last().Id;search="";RenderBin();
        });
        if(b!=null)AddDialog(ActionButton("Delete bin   ·   Keep media",()=>Finish(()=>BinCommand(Args(new{action="delete",binId=b.Id})))));
        name.Focus();name.SelectAll();
    }
    void AssetDialog(Asset a)
    {
        Dialog("Manage media");
        AddDialog(Label(a.Name,true));
        AddDialog(Label((a.Online?"Original   /   ":"Offline   /   ")+a.Path));
        string id=a.BinId??"";
        AddDialog(Options(id,Doc.Bins.Select(b=>(b.Id,Doc.BinLabel(b))).Prepend(("","Unfiled")),x=>id=x));
        AddDialog(ActionButton("Move to bin",()=>Finish(()=>BinCommand(Args(new{action="move",binId=id==""?null:id,assetIds=new[]{a.Id}})))));
        void Pick(bool proxy){
            var picker=new OpenFileDialog{Title=proxy?"Attach proxy":"Relink original"};
            if(picker.ShowDialog(this)!=true)return;
            var args=Args(new{action=proxy?"attach":"replace",assetId=a.Id,path=picker.FileName});
            RunMedia(()=>proxy?ProxyCommand(args):RelinkCommand(args));
        }
        AddDialog(ActionButton("Relink original…",()=>Pick(false)));
        if(a.Kind=="video"){
            AddDialog(Label(a.ProxyPath==null?"No proxy attached":(a.ProxyReady?"Ready   /   ":"Unavailable   /   ")+a.ProxyPath));
            if(a.Online&&!proxyBusy){
                var row=new UniformGridPanel(3);
                foreach(int size in new[]{640,960,1280})row.Children.Add(ActionButton($"Proxy {size}",()=>
                    RunMedia(()=>ProxyCommand(Args(new{action="generate",assetId=a.Id,maxEdge=size})))));
                AddDialog(row);
            }
            AddDialog(ActionButton("Attach proxy…",()=>Pick(true)));
            if(a.ProxyPath!=null)AddDialog(ActionButton("Detach proxy",()=>RunMedia(()=>ProxyCommand(Args(new{action="detach",assetId=a.Id})))));
        }
        var remove=ActionButton("Remove from project",()=>Finish(()=>edit.Change("Removed media",p=>p.Assets.Remove(a))));
        remove.IsEnabled=!Doc.References(a.Id);AddDialog(remove);
    }
    void AssembleClick(object? sender,RoutedEventArgs? e)
    {
        Dialog("Sequences");
        if(Doc.EditingNest is {} current){
            AddDialog(Label(string.Join(" / ",Doc.NestPath.Append(current).Select(id=>Doc.Nest(id).Name))));
            AddDialog(ActionButton("←  Parent timeline",()=>Finish(()=>NestCommand(Args(new{action="close"}))),true));
        }
        AddDialog(Label("Combine timeline clips into a reusable child, or cut between synced cameras from your media bin."));
        AddDialog(ActionButton("Nest timeline clips…",CreateNestDialog,true));
        AddDialog(ActionButton("Create multicam…",CreateCameraDialog));
        foreach(var n in Doc.Nests)AddDialog(ActionButton($"▣   {n.Name}    ·    {Doc.TC(n.Length)}",()=>ManageNest(n)));
        AddDialog(Label("Select a multicam clip and use 1–8 to cut at the playhead. The master audio stays continuous."));
    }
    string TrackPicker(char type,Action<string> pick)
    {
        string t=Doc.DefaultTrack(type);
        AddDialog(Options(t,Doc.Tracks.Where(x=>x[0]==type).Select(x=>(x,Doc.TrackLabel(x))),pick));
        return t;
    }
    void CreateNestDialog()
    {
        Dialog("Nest clips");
        var name=Field("Child sequence name","Sequence "+(Doc.Nests.Count+1));
        AddDialog(Label("Container track   ·   Linked partners follow automatically."));
        string? track=null;track=TrackPicker('V',x=>track=x);
        var checks=Doc.Clips.OrderBy(c=>c.Start).Select(c=>
            (c.Id,Box:new CheckBox{Content=$"{c.Track}    {Doc.TC(c.Start)}    {Doc.Label(c)}",Foreground=ColorOf("Ink"),
                IsChecked=c.Id==edit.Selected,Margin=new Thickness(2,5,2,5)})).ToList();
        var list=new StackPanel();
        foreach(var item in checks)list.Children.Add(item.Box);
        AddDialog(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=217});
        AddDialog(ActionButton("Select all clips",()=>checks.ForEach(x=>x.Box.IsChecked=true)));
        Submit("Nest selection",()=>NestCommand(Args(new{action="create",name=name.Text,track,clipIds=checks.Where(x=>x.Box.IsChecked==true).Select(x=>x.Id)})));
    }
    void ManageNest(ChildSequence n)
    {
        Dialog("Nested sequence");
        var name=Field("Name",n.Name);
        AddDialog(ActionButton("Rename",()=>Finish(()=>NestCommand(Args(new{action="rename",nestId=n.Id,name=name.Text})))));
        var duration=Field("Child duration in frames",n.Length.ToString());
        AddDialog(ActionButton("Resize child",()=>Finish(()=>NestCommand(Args(new{action="resize",nestId=n.Id,lengthFrames=int.Parse(duration.Text)})))));
        AddDialog(ActionButton("Open timeline",()=>Finish(()=>NestCommand(Args(new{action="open",nestId=n.Id}))),true));
        string? track=null;track=TrackPicker('V',x=>track=x);
        AddDialog(ActionButton("Place at playhead",()=>Finish(()=>NestCommand(Args(new{action="place",nestId=n.Id,track,startFrame=edit.Head})))));
        AddDialog(ActionButton("Remove unused sequence",()=>Finish(()=>NestCommand(Args(new{action="remove",nestId=n.Id})))));
    }
    void NestInspector(Clip c)
    {
        var n=Doc.Nest(c.NestId!);
        Inspector.Children.Add(Label(n.Name,true));
        Inspector.Children.Add(Label($"{n.Clips.Count} clips    ·    {Doc.TC(c.Length)}    /    {c.Track}"));
        Inspector.Children.Add(ActionButton("Open child timeline",()=>NestCommand(Args(new{action="open",nestId=n.Id})),true));
        Inspector.Children.Add(ActionButton("Manage sequence…",()=>ManageNest(n)));
        Inspector.Children.Add(ActionButton("Unpack this instance",()=>NestCommand(Args(new{action="unpack",clipId=c.Id}))));
        Inspector.Children.Add(Label("Move, split or trim this instance. Edit effects and audio inside the child. Use Sequences → Parent to return."));
    }
    void CreateCameraDialog()
    {
        Dialog("Create multicam");
        DialogPanel.Width=525;
        AddDialog(Label("Pick 2–8 videos in import order. Enter frames to skip at each camera’s sync point. The shortest remaining camera sets the duration."));
        var list=new StackPanel();
        var rows=new List<(Asset Video,CheckBox Pick,TextBox Offset)>();
        foreach(var a in Doc.Assets.Where(x=>x.Kind=="video")){
            var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
            var offset=new TextBox{Text="0",Padding=new Thickness(4),Width=65,ToolTip="Source offset in frames"};
            var pick=new CheckBox{Content=a.Name,Foreground=ColorOf("Ink"),VerticalAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(offset,Dock.Right);row.Children.Add(offset);row.Children.Add(pick);
            rows.Add((a,pick,offset));list.Children.Add(row);
        }
        AddDialog(new ScrollViewer{Content=list,MaxHeight=150,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var match=Label("Use shared camera audio or set the offsets manually.");
        async void Sync(){
            int revision=edit.Revision;
            var picks=rows.Where(x=>x.Pick.IsChecked==true).ToArray();
            match.Text="Comparing camera audio…";
            try{
                var result=await CameraSync.Match(Doc,picks.Select(x=>x.Video.Id).ToArray(),lifetime.Token);
                Require(edit.Revision==revision&&picks.SequenceEqual(rows.Where(x=>x.Pick.IsChecked==true)),"Selection changed. Sync again.");
                for(int i=0;i<picks.Length;i++)picks[i].Offset.Text=result.Angles[i].OffsetFrames.ToString();
                match.Text=$"Offsets ready   ·   Lowest correlation {result.Scores.Min():P0}   ·   Review before creating";
            }catch(Exception ex){match.Text=ex.Message;}
        }
        AddDialog(ActionButton("Sync checked cameras by audio",Sync));
        async void Drift(){
            int revision=edit.Revision;
            Camera[] Picks()=>rows.Where(r=>r.Pick.IsChecked==true).Select(r=>new Camera(r.Video.Id,int.Parse(r.Offset.Text))).ToArray();
            try{
                var cameras=Picks();
                match.Text="Checking shared sound at the start and end…";
                var result=await CameraSync.Drift(Doc,cameras,lifetime.Token);
                Require(revision==edit.Revision&&cameras.SequenceEqual(Picks()),"Cameras changed. Check drift again.");
                match.Text="Change in delay vs camera 1   ·   "+string.Join("   /   ",result.Select((r,i)=>$"Cam {i+2}   {r.ChangeMs:+0;-0;0} ms"));
            }catch(Exception ex){match.Text=ex.Message;}
        }
        AddDialog(ActionButton("Check drift over 20+ seconds",Drift));
        AddDialog(match);
        var mic=Field("Master audio   ·   Camera number or 0 for silent","0");
        AddDialog(Label("Video and continuous audio destinations"));
        string? track=null,audio=null;
        track=TrackPicker('V',x=>track=x);audio=TrackPicker('A',x=>audio=x);
        Submit("Create at playhead",()=>{
            var cams=rows.Where(x=>x.Pick.IsChecked==true).Select(x=>new Camera(x.Video.Id,int.Parse(x.Offset.Text))).ToArray();
            var p=Doc.Clone();var c=p.MakeCameras(cams,1,edit.Head,null,track,int.Parse(mic.Text),audio);
            edit.Commit("Created multicam",p,c.Id);
        });
    }
    void CutCamera(Clip clip,int angle)
    {
        bool resume=playback.Playing;
        var p=Doc.Clone();
        var next=p.SwitchCamera(p.Find(clip.Id),angle,edit.Head,true);
        edit.Commit("Cut to camera "+angle,p,next.Id);
        if(resume)Play();
    }
    async void CameraGrid(Clip clip,bool live=false,int? start=null)
    {
        int at=start??Math.Clamp(edit.Head,clip.Start,clip.End-1);
        Dialog("Multicam   /   "+Doc.TC(at));
        gridFrame=at;gridClip=clip;gridRevision=edit.Revision;gridCount=gridSkipped=gridCuts=0;gridError="";
        gridState=live?"starting":"still";
        using var session=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        gridStop=session;
        var ct=session.Token;
        DialogPanel.Width=Math.Min(860,ActualWidth-70);
        var grid=AnglePanel(clip.Angles.Length);
        var whole=new CheckBox{Content="Replace the whole segment",Foreground=ColorOf("Ink"),Margin=new Thickness(0,8,0,8)};
        var note=Label("Click a camera or press 1–8 to cut. The highlighted camera is on air.");
        AddDialog(note);AddDialog(grid);
        AddDialog(ActionButton(live?"Pause on displayed frame":"▶   Play live grid",()=>CameraGrid(gridClip??clip,!live,gridFrame),true));
        if(!live){
            AddDialog(whole);
            AddDialog(ActionButton("Flatten to current camera",()=>RunMedia(()=>CameraCommand(Args(new{action="flatten",clipId=clip.Id})))));
        }
        var snapshot=Doc;
        var tiles=new List<Image>();
        try{
            for(int i=0;i<clip.Angles.Length;i++){
                int angle=i+1;
                var a=snapshot.Source(clip.Angles[i].AssetId);
                var image=new Image{Height=125,Stretch=Stretch.Uniform};
                tiles.Add(image);
                var stack=new StackPanel();stack.Children.Add(image);
                stack.Children.Add(new TextBlock{Text=$"{angle}    {a.Name}",TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(4)});
                var button=ActionButton("",()=>{
                    Require(gridRevision==edit.Revision,"Reopen the grid after edits.");
                    if(whole.IsChecked==true)RunMedia(()=>CameraCommand(Args(new{action="switch",clipId=clip.Id,angle})));
                    else GridCut(angle);
                });
                void Highlight(){
                    bool selected=a.Id==gridClip?.Media;
                    button.Background=ColorOf(selected?"Base":"Surface");
                    button.Foreground=ColorOf(selected?"Accent":"Ink");
                    button.BorderThickness=new Thickness(selected?2:1);
                    button.BorderBrush=ColorOf(selected?"Accent":"Line");
                    if(selected&&gridCuts>0)Monitor.Source=image.Source;
                }
                highlightAngle+=Highlight;
                Highlight();
                button.Content=stack;button.Height=168;button.Padding=new Thickness(4);button.Margin=new Thickness(3);
                grid.Children.Add(button);
                if(live)continue;
                try{image.Source=Media.Bitmap(await AngleImage(snapshot,clip,i,at));}
                catch(Exception ex){button.ToolTip=ex.Message;}
                if(ct.IsCancellationRequested)return;
            }
            if(live){
                await RunGrid(snapshot,clip,at,tiles,ct);
                if(!ct.IsCancellationRequested)note.Text="End of segment. Pause to inspect the last displayed frame.";
            }
        }catch(Exception ex){
            if(!ct.IsCancellationRequested){gridState="error";note.Text=gridError=ex.Message;Pause();}
        }finally{if(gridStop==session)gridStop=null;}
    }
}
