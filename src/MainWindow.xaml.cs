// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using static Frame.Format;

namespace Frame;

public partial class MainWindow : Window
{
    readonly Editor edit=new();
    readonly Playback playback=new();
    readonly CancellationTokenSource lifetime=new();
    readonly SemaphoreSlim thumbnailWorkers=new(2);
    readonly HashSet<string> thumbnailJobs=[];
    readonly string[] command;
    bool muted,busy,adjusting,closing;
    string? lastSelection;
    static string Previous=>Path.Combine(Storage.Root,"last.txt");
    Project Doc=>edit.Doc;
    Brush ColorOf(string key)=>(Brush)FindResource(key);
    public MainWindow(string[] args)
    {
        command=args;
        InitializeComponent();
        var area=SystemParameters.WorkArea;
        Width=Math.Min(1690,Math.Max(MinWidth,area.Width*.91));Height=Math.Min(1050,Math.Max(MinHeight,area.Height*.9));
        TimelineView.Editor=edit;InitSource();
        TimelineView.SelectClip+=Select;
        TimelineView.Seek+=Seek;
        TimelineView.Feedback+=s=>Status(s);
        TimelineView.InsertMedia+=(id,track,at)=>Try(()=>Append(id,track,at));
        TimelineView.RangeChanged+=Range;
        ProgramFrame.SizeChanged+=(_,_)=>{
            double width=ProgramFrame.ActualWidth;
            var show=width>610;
            ProgramClock.Visibility=DualFooter.Visibility!=Visibility.Visible&&width>325?Visibility.Visible:Visibility.Collapsed;
            RateLabel.Visibility=width>301?Visibility.Visible:Visibility.Collapsed;
            MutePreview.Visibility=width>250?Visibility.Visible:Visibility.Collapsed;
            TimeTotal.Visibility=show?Visibility.Visible:Visibility.Collapsed;
            ToStart.Visibility=ToEnd.Visibility=width>470?Visibility.Visible:Visibility.Collapsed;
        };
        playback.FrameReady+=(image,f)=>{
            Monitor.Source=image;
            if(playback.Playing){edit.Head=f;Clock(true);}
        };
        playback.Error+=s=>Status(s,true);
        playback.Ended+=()=>{
            PlayIcon.Kind="play"; if(edit.Head>=Doc.Duration-1){edit.Head=Doc.Duration;Clock(true);}
        };
        edit.Changed+=Refresh;
        Loaded+=LoadedEditor;
        Closing+=async (_,e)=>{
            if(closing){e.Cancel=rendering||analyzing||tracking||proxyBusy;return;}
            if(exportTask!=null&&!exportTask.IsCompleted && MessageBox.Show(this,"Cancel the current export and exit?","FRAME",MessageBoxButton.YesNo)!=MessageBoxResult.Yes){e.Cancel=true;return;}
            if(!CanReplace()){e.Cancel=true;return;}
            closing=true;
            bool wait=rendering||analyzing||tracking||proxyBusy;
            if(wait){e.Cancel=true;IsEnabled=false;}
            exportStop?.Cancel();
            StopWarm();lifetime.Cancel();playback.Stop();sourcePlayer.Stop();
            try{File.Delete(Storage.Recovery);}catch{}
            if(wait)
            {
                await Task.Yield();
                try{await Task.WhenAll(exportTask??Task.CompletedTask,speechTask??Task.CompletedTask,trackTask??Task.CompletedTask,proxyTask??Task.CompletedTask);}catch{}
                Close();
            }
        };
    }
    void LoadedEditor(object sender,RoutedEventArgs e)
    {
        Loaded-=LoadedEditor;
        string? requested=command.FirstOrDefault(s=>s.EndsWith(".frame",StringComparison.OrdinalIgnoreCase));
        try
        {
            if(File.Exists(Storage.Recovery))
            {
                var p=Project.Load(Storage.Recovery);
                edit.Open(p,null,true);
                Status("Recovered unsaved edits. Use Save as to keep this project.");
            }
            else if(requested!=null)OpenFile(Path.GetFullPath(requested));
            else if(File.Exists(Previous)&&File.Exists(File.ReadAllText(Previous)))OpenFile(File.ReadAllText(Previous));
            else if(File.Exists(Storage.Showcase))OpenShowcase();
            else if(File.Exists(Storage.Demo))OpenDemo();
            else edit.Open(new Project());
        }
        catch(Exception ex)
        {
            if(File.Exists(Storage.Recovery))try{File.Move(Storage.Recovery,Path.Combine(Storage.Projects,"Recovery-"+Id()+".frame"));}catch{}
            edit.Open(new Project());Status(ex.Message,true);
        }
        TimelineView.Fit();
        _=Task.Run(()=>Bridge.Listen(msg=>Dispatcher.InvokeAsync(()=>Handle(msg)).Task.Unwrap(),lifetime.Token));
#if DEBUG
        if(command.Contains("--ui-test"))_ = TestWindow();
#endif
    }
    void OpenDemo()
    {
        inspectorTab=0;
        edit.Open(Project.Load(Storage.Demo));
        Select(Doc.Clips.FirstOrDefault()?.Id);
        TimelineView.Fit();
        Status("Afterglow  ·  Editable example     /     Ctrl+N to start a new project");
    }
    void OpenShowcase()
    {
        inspectorTab=1;motionProperty="zoom";
        edit.Open(Project.Load(Storage.Showcase));
        Select(Doc.Clips.First(c=>c.Track=="V1"&&c.Start==0).Id);
        TimelineView.Fit();Status("Adrift  ·  Motion example     /     Space to play     ·     K for curves     ·     Ctrl+N to start fresh");
    }
    void OpenFile(string file)
    {
        if(file.Equals(Storage.Showcase,StringComparison.OrdinalIgnoreCase)){OpenShowcase();return;}
        if(file.Equals(Storage.Demo,StringComparison.OrdinalIgnoreCase)){OpenDemo();return;}
        edit.Open(Project.Load(file),file);
        Atomic(Previous,file);
        TimelineView.Fit();
    }
    void Status(string s,bool error=false)
    {
        Notice.Text=s.ReplaceLineEndings("  ");Notice.ToolTip=s;
        Notice.Foreground=ColorOf(error?"Accent":"Dim");
    }
    void Try(Action action)
    {
        try{action();}catch(Exception ex){Status(ex.Message,true);}
    }
    void Refresh(string label)
    {
        Pause();
        if(gridClip!=null)DismissClick(null,null);
        ResetWarm();
        if(label.StartsWith("Opened ")){proxyStop?.Cancel();SourceClose();FrameCache.Clear();currentBin=null;search="";}
        RefreshSource();TimelineView.MinHeight=29+34*Doc.Tracks.Length;
        ProjectLabel.Text=(Doc.EditingNest is {} child?"▣  "+Doc.Nest(child).Name:Doc.Name)+(edit.Dirty?"  •":"");
        Title=Doc.Name+"  —  FRAME";
        RateLabel.Text=$"{Doc.Fps} fps";
        RatioButton.Content=Doc.Ratio+"  ▾";
        UndoButton.IsEnabled=edit.CanUndo; RedoButton.IsEnabled=edit.CanRedo;
        var n=Doc.Clips.Count;
        ClipCount.Text=$"{n} clip{(n==1?"":"s")}    ·    {Doc.Dimensions(Doc.ShortEdge).Width} × {Doc.Dimensions(Doc.ShortEdge).Height}";
        TimeTotal.Text=" / "+Doc.TC(Doc.Duration);
        EmptyMonitor.Visibility=n==0?Visibility.Visible:Visibility.Collapsed;
        if(n==0)Monitor.Source=null;
        RenderBin();
        Select(edit.Selected);
        if(TimelineView.Fitted)TimelineView.Fit();else TimelineView.UpdateRange();
        Clock(false);
        playback.Seek(Doc,edit.Head,true);
        Status(Doc.Assets.Any(a=>!a.Online)?label+"   ·   Offline media — open Bins to relink":label);
        try
        {
            if(edit.Dirty)Atomic(Storage.Recovery,Doc.Serialize());
            else File.Delete(Storage.Recovery);
        }
        catch(Exception ex){Status("Autosave unavailable: "+ex.Message,true);}
    }
    void Select(string? id)
    {
        edit.Selected=id;
        bool selected=edit.Active!=null;
        CutButton.IsEnabled=CloneButton.IsEnabled=TrashButton.IsEnabled=ResetButton.IsEnabled=selected;
        TimelineView.InvalidateVisual();
        BuildInspector();
        if(lastSelection!=id)InspectorScroll.ScrollToTop();
        lastSelection=id;
    }
    void Clock(bool follow)
    {
        updateCurve?.Invoke();
        TimeNow.Text=Doc.TC(edit.Head);
        updatingProgram=true;
        ProgramScrub.Maximum=Doc.Duration;ProgramScrub.Value=edit.Head;
        updatingProgram=false;
        if(follow)TimelineView.Follow();else TimelineView.InvalidateVisual();
    }
    void Seek(int frame)
    {
        ActivateMonitor(false);Pause();
        edit.Head=Math.Clamp(frame,0,Doc.Duration);
        Clock(false);playback.Seek(Doc,edit.Head);
    }
    void Pause()
    {
        playback.Stop();
        if(PlayIcon.Kind!="play")PlayIcon.Kind="play";
    }
    void Play()
    {
        if(Doc.Duration==0){Status("Add clips before playing.");return;}
        if(edit.Head>=Doc.Duration)edit.Head=0;
        StopWarm();ActivateMonitor(false);PlayIcon.Kind="pause";playback.Play(Doc,edit.Head,muted);
    }
    void PlayClick(object? s,RoutedEventArgs? e){if(playback.Playing)Pause();else Play();}
    void TogglePreview(object s,MouseButtonEventArgs e){if(e.ClickCount==2)FullClick(null,null);else PlayClick(null,null);}
    void NextClick(object? s,RoutedEventArgs? e){Seek(edit.Head+1);TimelineView.Follow();}
    void PrevClick(object? s,RoutedEventArgs? e){Seek(edit.Head-1);TimelineView.Follow();}
    void StartClick(object? s,RoutedEventArgs? e){Seek(0);TimelineView.Follow();}
    void EndClick(object? s,RoutedEventArgs? e){Seek(Doc.Duration);TimelineView.Follow();}
    void MuteClick(object? s,RoutedEventArgs? e){muted=!muted;MuteIcon.Kind=muted?"mute":"audio";if(playback.Playing)Play();else if(sourcePlayer.Playing)SourceAction("play");}
    WindowState oldState;
    void FullClick(object? s,RoutedEventArgs? e)
    {
        if(Cinema.Visibility==Visibility.Visible){Cinema.Visibility=Visibility.Collapsed;WindowState=oldState;}
        else {ActivateMonitor(false);Cinema.Visibility=Visibility.Visible;oldState=WindowState;WindowState=WindowState.Maximized;}
    }
    void Range()
    {
        if(HScroll==null)return;
        adjusting=true;
        HScroll.Maximum=TimelineView.MaxScroll;HScroll.ViewportSize=TimelineView.Page;
        HScroll.Value=TimelineView.Offset;
        double low=Math.Max(.00008,TimelineView.Page*.5/Math.Max(15*Doc.Fps,Doc.Duration));
        ZoomSlider.Value=Math.Clamp(Math.Log(TimelineView.Unit/low)/Math.Log(32/low),0,1);
        adjusting=false;
    }
    void ZoomChanged(object s,RoutedPropertyChangedEventArgs<double> e)
    {
        if(adjusting||TimelineView==null)return;
        double low=Math.Max(.00008,TimelineView.Page*.5/Math.Max(15*Doc.Fps,Doc.Duration));
        TimelineView.Zoom(low*Math.Pow(32/low,e.NewValue));
    }
    void Scrolled(object s,RoutedPropertyChangedEventArgs<double> e)
    {
        if(adjusting||TimelineView==null)return;
        TimelineView.Offset=e.NewValue;TimelineView.InvalidateVisual();
    }
    void FitClick(object? s,RoutedEventArgs? e)=>TimelineView.Fit();
    void ZoomOutClick(object? s,RoutedEventArgs? e)=>TimelineView.Zoom(TimelineView.Unit/1.4);
    void ZoomInClick(object? s,RoutedEventArgs? e)=>TimelineView.Zoom(TimelineView.Unit*1.4);
    void SnapClick(object? s,RoutedEventArgs? e)
    {
        TimelineView.Snap=!TimelineView.Snap;
        SnapButton.Foreground=ColorOf(TimelineView.Snap?"Accent":"Dim");
        SnapButton.Background=TimelineView.Snap?new SolidColorBrush(Color.FromRgb(57,42,41)):Brushes.Transparent;
    }
    void DragBar(object s,MouseButtonEventArgs e)
    {
        if(e.ClickCount==2)MaxClick(null,null);else if(e.LeftButton==MouseButtonState.Pressed)DragMove();
    }
    void MinClick(object s,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
    void MaxClick(object? s,RoutedEventArgs? e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
    void CloseClick(object s,RoutedEventArgs e)=>Close();
    bool CanReplace()
    {
        if(!edit.Dirty)return true;
        Pause();
        var choice=MessageBox.Show(this,"Save changes to "+Doc.Name+"?","FRAME",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
        return choice==MessageBoxResult.No||choice==MessageBoxResult.Yes&&Save(false);
    }
    void NewClick(object? s,RoutedEventArgs? e)
    {
        if(!CanReplace())return;
        edit.Open(new Project());TimelineView.Fit();
        Try(()=>File.Delete(Previous));
        Status("Import media with Ctrl+I, then drag a file to a track.");
    }
    void OpenClick(object? s,RoutedEventArgs? e)
    {
        Pause();
        var dlg=new OpenFileDialog{Filter="FRAME project|*.frame",InitialDirectory=Storage.Projects};
        if(dlg.ShowDialog(this)==true && CanReplace())Try(()=>OpenFile(dlg.FileName));
    }
    bool Save(bool saveAs)
    {
        try
        {
            var file=edit.FileName;
            if(saveAs||file==null)
            {
                var dlg=new SaveFileDialog{Filter="FRAME project|*.frame",FileName=SafeName(Doc.Name),InitialDirectory=Storage.Projects,DefaultExt=".frame"};
                if(dlg.ShowDialog(this)!=true)return false;
                file=dlg.FileName;
            }
            Require(!file.Equals(Storage.Demo,StringComparison.OrdinalIgnoreCase) && !file.Equals(Storage.Showcase,StringComparison.OrdinalIgnoreCase),"Save your own copy of the starter project.");
            edit.Save(file,true);
            Atomic(Previous,file);return true;
        }
        catch(Exception ex){Status(ex.Message,true);return false;}
    }
    void SaveClick(object? s,RoutedEventArgs? e)=>Save(false);
    void SaveAsClick(object? s,RoutedEventArgs? e)=>Save(true);
    static string SafeName(string name)
    {
        string s=string.Join("_",name.Split(Path.GetInvalidFileNameChars())).Trim(' ','.');
        return string.IsNullOrEmpty(s)?"Project":s;
    }
    async void ImportClick(object? s,RoutedEventArgs? e)
    {
        Pause();
        var d=new OpenFileDialog{Multiselect=true,Filter="Media|"+string.Join(";",Media.Extensions.Select(x=>"*"+x))};
        if(d.ShowDialog(this)==true)await ImportLocal(d.FileNames);
    }
    async void FilesDropped(object s,DragEventArgs e)
    {
        if(!e.Data.GetDataPresent(DataFormats.FileDrop) || Curtain.IsVisible)return;
        var paths=(string[])e.Data.GetData(DataFormats.FileDrop);
        if(paths.Length==1 && Path.GetExtension(paths[0]).Equals(".frame",StringComparison.OrdinalIgnoreCase))
        {
            if(CanReplace())Try(()=>OpenFile(paths[0]));
        }
        else await ImportLocal(paths);
    }
    async Task ImportLocal(string[] files)
    {
        try{await Import(files,false);}
        catch(Exception ex){Status(ex.Message,true);}
    }
    async Task<Asset[]> Import(string[] files,bool append)
    {
        Require(files.Length is >=1 and <=100,"Import 1–100 files at a time.");
        Require(!busy,"Another import is running.");
        Pause();busy=true;
        try
        {
            int rev=edit.Revision;
            var p=Doc.Clone();
            var found=new List<Asset>();
            foreach(string path in files.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                Status($"Reading {Path.GetFileName(path)}…");
                var a=p.Assets.FirstOrDefault(x=>x.Path.Equals(path,StringComparison.OrdinalIgnoreCase));
                if(a==null){a=(await Media.Probe(path,lifetime.Token)) with {BinId=p.Bins.FirstOrDefault(b=>b.Id==currentBin)?.Id};p.Assets.Add(a);}
                found.Add(a);
                if(append)p.Insert(a.Id);
            }
            Require(edit.Revision==rev,"Project changed while importing. Retry the import.");
            if(p.Assets.Count!=Doc.Assets.Count||append)edit.Commit($"Imported {found.Count} file(s)    ·    Drag to a track or click + to append",p);
            else Status("These files are already in the media bin.");
            return found.ToArray();
        }
        finally{busy=false;}
    }
    void Append(string id,string? track=null,int? frame=null)
    {
        var p=Doc.Clone();
        var c=p.Insert(id,track,frame);
        edit.Commit("Added "+p.Label(c),p,c.Id);Seek(c.Start);TimelineView.Follow();
    }
    async Task LoadThumb(Asset asset,bool wave=false,double seconds=0)
    {
        string key=Timeline.ThumbKey(asset,wave,seconds);
        if(!thumbnailJobs.Add(key))return;
        bool success=false;
        try
        {
            await thumbnailWorkers.WaitAsync(lifetime.Token);
            BitmapSource image;
            try {
                if(!Doc.Assets.Contains(asset))return;
                image=await Media.Thumbnail(asset,lifetime.Token,wave,seconds);
            }
            finally{thumbnailWorkers.Release();}
            if(Doc.Assets.Contains(asset))
            {
                TimelineView.Thumbs[key]=image;
                success=true;
                if(key==asset.Id){RenderBin();if(asset==LoadedAsset&&asset.Kind=="audio")sourceImage.Source=image;}
                TimelineView.InvalidateVisual();
            }
        }
        catch(Exception){ /* Media remains usable without a thumbnail. */ }
        finally{if(!success)thumbnailJobs.Remove(key);}
    }
    void RenderBin()
    {
        RefreshLibraryBar();
        AssetCount.Text=Doc.Assets.Count.ToString();
        EmptyBin.Visibility=Doc.Assets.Count==0?Visibility.Visible:Visibility.Collapsed;
        Bin.Children.Clear();
        foreach(var key in TimelineView.Thumbs.Keys.ToArray())
            if(!Doc.Assets.Any(a=>key.Split(':')[0]==a.Id))
            {TimelineView.Thumbs.Remove(key);thumbnailJobs.Remove(key);}
        foreach(var a in Doc.Assets.Where(VisibleAsset))
        {
            var g=new Grid{Margin=new Thickness(7,7,6,7)};
            g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(Math.Clamp(Width*.054,66,95))});
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(31)});
            var thumb=new Border{Height=49,CornerRadius=new CornerRadius(5),Background=ColorOf("Base")};
            if(TimelineView.Thumbs.TryGetValue(a.Id,out var b))
                thumb.Background=new ImageBrush(b){Stretch=a.Kind=="audio"?Stretch.Fill:Stretch.UniformToFill};
            else{thumb.Child=new Icon{Kind=a.Kind=="audio"?"audio":"media"};if(a.Online)_=LoadThumb(a);}
            if(a.Online&&a.Audio && a.Kind=="video")_=LoadThumb(a,true);
            g.Children.Add(thumb);
            var meta=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,3,0)};
            Grid.SetColumn(meta,1);g.Children.Add(meta);
            meta.Children.Add(new TextBlock{Text=a.Name,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=12});
            string info=!a.Online?"Offline":a.ProxyReady?(Doc.UseProxies?"Proxy":"Original"):a.Kind=="audio"?"Audio":a.Height+"p";
            meta.Children.Add(new TextBlock{Text=!a.Online?(Doc.UseProxies&&a.ProxyReady?"Offline  ·  Proxy":"Offline  ·  Relink…"):a.Still?"Image  ·  "+a.Width+"×"+a.Height:Doc.Short(Doc.Frames(a.Duration))+"  ·  "+info,
                Style=(Style)FindResource("Small"),Margin=new Thickness(0,4,0,0),TextTrimming=TextTrimming.CharacterEllipsis});
            var add=new Button{Content=new Icon{Kind="new",Width=15},Padding=new Thickness(5),VerticalAlignment=VerticalAlignment.Center,ToolTip="Append to timeline"};
            add.Click+=(_,_)=>Try(()=>Append(a.Id));
            Grid.SetColumn(add,2);g.Children.Add(add);
            var card=new Border{Child=g,Background=Brushes.Transparent,CornerRadius=new CornerRadius(7),Margin=new Thickness(0,0,0,4),ToolTip=a.Path+"\nDouble-click for Source  ·  + to append  ·  Drag onto a track  ·  Right-click for bins, relink and proxies",Cursor=Cursors.Hand};
            card.MouseEnter+=(_,_)=>card.Background=ColorOf("Line");card.MouseLeave+=(_,_)=>card.Background=Brushes.Transparent;
            Point? origin=null;
            card.MouseLeftButtonDown+=(_,e)=>{
                if(e.ClickCount==2)Try(()=>SourceOpen(a));
                else origin=e.GetPosition(card);
            };
            card.MouseMove+=(_,e)=>{
                if(e.LeftButton==MouseButtonState.Released){origin=null;return;}
                if(origin!=null && (e.GetPosition(card)-origin.Value).Length>5)
                {
                    origin=null;DragDrop.DoDragDrop(card,new DataObject("frameAsset",a.Id),DragDropEffects.Copy);
                }
            };
            card.MouseRightButtonUp+=(_,_)=>AssetDialog(a);
            Bin.Children.Add(card);
        }
        if(Bin.Children.Count==0&&Doc.Assets.Count>0){
            Bin.Children.Add(Label("No matching media in this view."));
            Bin.Children.Add(ActionButton("Show all media",()=>{currentBin=null;search="";RenderBin();}));
        }
        if(Doc.Clips.Count<=60 && TimelineView.Thumbs.Count<180)
            foreach(var clip in Doc.Clips.Where(c=>c.Media!=null && c.Track.StartsWith('V') && c.In>0))
            {
                var src=Doc.Source(clip.Media);
                if(src.Online&&src.Kind=="video")_=LoadThumb(src,false,clip.In);
            }
    }
    void CutClick(object? s,RoutedEventArgs? e)=>Try(()=>{
        var p=Doc.Clone();
        var right=p.Split(edit.Selected!,edit.Head);
        edit.Commit("Split clip",p,right.Id);
    });
    void CloneClick(object? s,RoutedEventArgs? e)=>Try(()=>{
        var c=Doc.Find(edit.Selected);
        var p=Doc.Clone();var next=p.Duplicate(c);edit.Commit("Duplicated clip",p,next.Id);Seek(next.Start);TimelineView.Follow();
    });
    void DeleteClick(object? s,RoutedEventArgs? e)=>Try(()=>{
        bool ripple=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        edit.Change(ripple?"Ripple delete":"Removed clip",p=>p.Delete(edit.Selected!,ripple));
    });
    void UndoClick(object? s,RoutedEventArgs? e)=>Try(()=>edit.History(false));
    void RedoClick(object? s,RoutedEventArgs? e)=>Try(()=>edit.History(true));
    void OnKey(object s,KeyEventArgs e)
    {
        bool ctrl=Keyboard.Modifiers.HasFlag(ModifierKeys.Control),shift=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if(!ctrl&&e.Key==Key.Tab&&reel!=null&&!Curtain.IsVisible&&!Cinema.IsVisible&&Keyboard.FocusedElement is not TextBox)
        {ActivateMonitor(!sourceActive);e.Handled=true;return;}
        if(!ctrl&&!Curtain.IsVisible&&!Cinema.IsVisible&&Keyboard.FocusedElement is not TextBox&&reel!=null&&(sourceActive||e.Key is Key.Escape or Key.OemComma or Key.OemPeriod)&&SourceKey(e.Key)){e.Handled=true;return;}
        if(e.Key==Key.Escape)
        {
            if(Curtain.IsVisible)DismissClick(null,null);
            else if(Cinema.IsVisible)FullClick(null,null);
            else TimelineView.Focus();
            e.Handled=true;return;
        }
        if(gridClip!=null&&!ctrl&&e.Key is >=Key.D1 and <=Key.D8){
            e.Handled=true;Try(()=>GridCut((int)e.Key-(int)Key.D0+1));return;
        }
        if(Curtain.IsVisible||Keyboard.FocusedElement is TextBox)return;
        if(Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))return;
        e.Handled=true;
        if(!ctrl&&e.Key is >=Key.D1 and <=Key.D8&&edit.Active is {Angles.Length:>0} camera){
            Try(()=>CutCamera(camera,(int)e.Key-(int)Key.D0+1));return;
        }
        switch(e.Key)
        {
            case Key.N when ctrl:NewClick(null,null);break;
            case Key.I when ctrl:ImportClick(null,null);break;
            case Key.O when ctrl:OpenClick(null,null);break;
            case Key.S when ctrl:Save(shift);break;
            case Key.E when ctrl:ExportClick(null,null);break;
            case Key.D when ctrl:CloneClick(null,null);break;
            case Key.Y when ctrl:case Key.Z when ctrl&&shift:RedoClick(null,null);break;
            case Key.Z when ctrl:UndoClick(null,null);break;
            case Key.J when ctrl:PrecisionClick(null,null);break;
            case Key.Up:case Key.Down:JumpEdit(e.Key==Key.Down,shift);break;
            case Key.M when ctrl:Try(()=>Precision("marker",null,Doc.DefaultTrack('V'),edit.Head,0,null,0,"Marker"));break;
            case Key.Space:PlayClick(null,null);break;
            case Key.Home:StartClick(null,null);break;
            case Key.End:EndClick(null,null);break;
            case Key.Left:case Key.Right:Seek(edit.Head+(e.Key==Key.Left?-1:1)*(shift?Doc.Fps:1));TimelineView.Follow();break;
            case Key.Delete:case Key.Back:DeleteClick(null,null);break;
            case Key.S:CutClick(null,null);break;
            case Key.F:FullClick(null,null);break;
            case Key.M:MuteClick(null,null);break;
            case Key.N:SnapClick(null,null);break;
            case Key.T:TextClick(null,null);break;
            case Key.K:if(edit.Active!=null){inspectorTab=1;BuildInspector();InspectorScroll.ScrollToTop();}break;
            case Key.Add:case Key.OemPlus:ZoomInClick(null,null);break;
            case Key.Subtract:case Key.OemMinus:ZoomOutClick(null,null);break;
            case Key.Oem5:FitClick(null,null);break;
            case Key.F1:HelpClick(null,null);break;
            default:e.Handled=false;break;
        }
    }
}
