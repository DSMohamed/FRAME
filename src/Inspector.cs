// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using static Frame.Format;
namespace Frame;

public partial class MainWindow
{
    TextBlock Label(string txt,bool bold=false)=>new()
    {
        Text=txt,Foreground=ColorOf(bold?"Ink":"Dim"),FontSize=bold?13:12,
        FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,
        TextWrapping=TextWrapping.Wrap
    };
    Button ActionButton(string label,Action action,bool primary=false)
    {
        var b=new Button{Content=label,Style=(Style)FindResource(primary?"Primary":"Quiet"),Margin=new Thickness(0,5,0,3)};
        b.Click+=(_,_)=>Try(action);
        return b;
    }
    void Section(string title)
    {
        Inspector.Children.Add(new Border{Background=ColorOf("Line"),Height=1,Margin=new Thickness(0,13,0,10)});
        var text=Label(title,true);text.Margin=new Thickness(0,0,0,6);Inspector.Children.Add(text);
    }
    void SetClip(Clip clip,Action<Clip> change)
    {
        try
        {
            if(clip!=edit.Active)return;
            edit.Change("Adjusted "+Doc.Label(clip),p=>{var c=p.Find(clip.Id);change(c);p.Match(c,clip);});
        }
        catch(Exception ex){Status(ex.Message,true);BuildInspector();}
    }
    void BuildInspector()
    {
        updateCurve=null;
        Inspector.Children.Clear();
        if(edit.Active is not {} c)
        {
            Inspector.Children.Add(Label(Doc.Name,true));
            Inspector.Children.Add(Label("Select a clip to adjust its settings."));
            Section("Canvas");
            Inspector.Children.Add(ActionButton("Aspect ratio     "+Doc.Ratio,()=>RatioClick(null,null)));
            Inspector.Children.Add(ActionButton("Add a title",()=>TextClick(null,null)));
            Section("Project");
            Inspector.Children.Add(Label($"Duration     {TC(Doc.Duration)}\nMedia          {Doc.Assets.Count} files\nPlayback     30 fps"));
            return;
        }
        if(c.Track.StartsWith('A')&&inspectorTab>1)inspectorTab=0;
        var tabs=new Grid{Margin=new Thickness(-4,-5,-4,10)};
        var headings=new[]{"Clip","Motion","Effects","Transitions"};
        for(int index=0;index<(c.Track.StartsWith('A')?2:4);index++)
        {
            int i=index;
            tabs.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(new[]{6,8,8,12}[i],GridUnitType.Star)});
            var tab=ActionButton(headings[i],()=>{inspectorTab=i;BuildInspector();InspectorScroll.ScrollToTop();});
            tab.ToolTip=new[]{"Clip settings","Keyframes and easing","Color looks and effects","Incoming transitions"}[i];
            tab.Margin=new Thickness(1,0,1,0);tab.FontSize=12;tab.Padding=new Thickness(2,3,2,3);
            tab.Foreground=ColorOf(i==inspectorTab?"Accent":"Dim");tab.BorderBrush=ColorOf(i==inspectorTab?"Accent":"Line");
            Grid.SetColumn(tab,i);tabs.Children.Add(tab);
        }
        Inspector.Children.Add(tabs);
        var name=Label(Doc.Label(c),true);
        name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=Doc.Label(c);
        Inspector.Children.Add(name);
        var meta=Label($"{c.Track}    ·    {TC(c.Start)}   –   {TC(c.End)}");meta.Margin=new Thickness(0,4,0,0);Inspector.Children.Add(meta);
        if(inspectorTab==0)LinkControls(c);
        void Number(string key,double val,double low,double high,double tick,Action<Clip,double> update,string suffix="")
        {
            var grid=new Grid{Margin=new Thickness(0,4,0,4)};
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(71)});
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(64)});
            string Display(double v)=>v.ToString("0.##")+suffix;
            var input=new TextBox{Text=Display(val),HorizontalContentAlignment=HorizontalAlignment.Center,FontFamily=new FontFamily("Consolas"),FontSize=12,
                Padding=new Thickness(2,4,2,4),Margin=new Thickness(7,0,0,0),ToolTip=$"{low} – {high}. Type a value and press Enter."};
            var slider=new Slider{Minimum=low,Maximum=high,Value=Math.Clamp(val,low,high),TickFrequency=tick,
                IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center};
            Grid.SetColumn(input,2);Grid.SetColumn(slider,1);
            grid.Children.Add(Label(key));grid.Children.Add(slider);grid.Children.Add(input);
            bool applied=false;
            void Commit()
            {
                if(applied)return;
                var raw=input.Text.Replace(suffix.Length>0?suffix:"\u0001","").Trim().Replace(',','.');
                if(!double.TryParse(raw,CultureInfo.InvariantCulture,out var n)||!double.IsFinite(n)||n<low||n>high)
                {input.Text=Display(val);Status($"Enter {low} to {high} for {key}.",true);return;}
                if(Math.Abs(n-val)<.0001 || input.Text==Display(val))return;
                applied=true;SetClip(c, (item)=>update(item,n));
            }
            slider.ValueChanged+=(_,_)=>input.Text=Display(slider.Value);
            slider.PreviewMouseLeftButtonUp+=(_,_)=>Dispatcher.BeginInvoke(new Action(Commit),DispatcherPriority.Input);
            slider.LostMouseCapture+=(_,_)=>{if(!Mouse.LeftButton.Equals(MouseButtonState.Pressed))Dispatcher.BeginInvoke(new Action(Commit));};
            input.GotKeyboardFocus+=(_,_)=>{input.Text=val.ToString("0.##");input.SelectAll();};
            input.LostKeyboardFocus+=(_,_)=>{if(input.IsLoaded)Commit();};
            input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Commit();TimelineView.Focus();e.Handled=true;}};
            Inspector.Children.Add(grid);
        }
        if(inspectorTab==1){BuildMotion(c);return;}
        if(inspectorTab==2){BuildEffects(c,Number);return;}
        if(inspectorTab==3){BuildTransitions(c);return;}
        if(c.Keys.Length>0)
        {
            var keyed=ActionButton($"◆   {c.Keys.Length} keyframes   ·   Edit motion",()=>{inspectorTab=1;BuildInspector();InspectorScroll.ScrollToTop();});
            keyed.Foreground=ColorOf("Accent");Inspector.Children.Add(keyed);
        }
        if(c.IsTitle)
        {
            Section("Typography");
            var text=new TextBox{Text=c.Text,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MaxLength=500,Height=62,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            Inspector.Children.Add(text);
            Inspector.Children.Add(ActionButton("Apply text",()=>SetClip(c,t=>t.Text=text.Text)));
            var styleRow=new UniformGridPanel(2);
            styleRow.Children.Add(ActionButton(c.Serif?"Georgia":"Segoe Bold",()=>SetClip(c,t=>t.Serif=!t.Serif)));
            styleRow.Children.Add(ActionButton(c.Backdrop?"Box on":"Box off",()=>SetClip(c,t=>t.Backdrop=!t.Backdrop)));
            Inspector.Children.Add(styleRow);
            var colors=new UniformGridPanel(6){Margin=new Thickness(0,4,0,4)};
            foreach(string hex in new[]{"#FFFFFF","#FFF5DC","#FFCE51","#FF8054","#7EE8CB","#15171E"})
            {
                var chip=ActionButton("",()=>SetClip(c,t=>t.Color=hex));
                chip.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));chip.BorderThickness=new Thickness(c.Color==hex?2:0);
                chip.BorderBrush=ColorOf("Accent");chip.Margin=new Thickness(2);chip.MinWidth=10;chip.MinHeight=23;
                colors.Children.Add(chip);
            }
            Inspector.Children.Add(colors);
            Number("Size",c.Size,12,260,1,(t,n)=>t.Size=(int)n);
        }
        if(!c.Track.StartsWith('A'))
        {
            Section("Transform");
            if(!c.IsTitle)Number("Scale",c.Zoom*100,10,400,1,(t,n)=>t.Zoom=n/100,"%");
            Number("Position X",c.X*100,-100,100,1,(t,n)=>t.X=n/100);
            Number("Position Y",c.Y*100,-100,100,1,(t,n)=>t.Y=n/100);
            Number("Opacity",c.Opacity*100,0,100,1,(t,n)=>t.Opacity=n/100,"%");
        }
        if(!c.VideoOnly && c.Media!=null && Doc.Source(c.Media).Audio)
        {
            Section("Audio");
            Number("Volume",c.Gain*100,0,300,1,(t,n)=>t.Gain=n/100,"%");
        }
        if(c.Track.StartsWith('V'))
        {
            Section("Color");
            Number("Brightness",c.Brightness*100,-50,50,1,(t,n)=>t.Brightness=n/100);
            Number("Saturation",c.Saturation*100,0,300,1,(t,n)=>t.Saturation=n/100,"%");
        }
        Section("Timing");
        if(!c.IsTitle && !Doc.Source(c.Media).Still)
        {
            Number("Speed",c.Speed,.25,4,.05,(t,n)=>{t.Length=Math.Max(1,(int)Math.Round(t.Length*t.Speed/n));t.Speed=n;},"×");
        }
        Number("Fade in",c.FadeIn/30d,0,Math.Min(60,c.Length/30d),.1,(t,n)=>t.FadeIn=Frames(n),"s");
        Number("Fade out",c.FadeOut/30d,0,Math.Min(60,c.Length/30d),.1,(t,n)=>t.FadeOut=Frames(n),"s");
        Inspector.Children.Add(ActionButton("Edit in-point and duration",()=>Timing(c)));
    }
    sealed class UniformGridPanel : System.Windows.Controls.Primitives.UniformGrid
    {
        public UniformGridPanel(int n){Columns=n;Rows=1;}
    }
    void Timing(Clip c)
    {
        Dialog("Clip timing");
        var start=Field("Timeline start  ·  seconds",Sec(c.Start));
        var duration=Field("Duration  ·  seconds",Sec(c.Length));
        TextBox? source=c.IsTitle||Doc.Source(c.Media).Still?null:Field("Source in-point  ·  seconds",Num(c.In));
        Submit("Apply timing",()=>{
            var p=Doc.Clone();var t=p.Find(c.Id);
            t.Start=Frames(double.Parse(start.Text));t.Length=Frames(double.Parse(duration.Text));
            if(source!=null)t.In=double.Parse(source.Text);
            p.Match(t,c);edit.Commit("Changed clip timing",p);Seek(t.Start);
        });
    }
    void ResetClick(object? s,RoutedEventArgs? e)
    {
        if(edit.Active is not {} c)return;
        SetClip(c,t=>{
            ResetEffects(t);
            if(t.IsTitle){t.Backdrop=t.Serif=false;t.Color="#FFFFFF";t.Size=72;}
        });
    }
    void Dialog(string title)
    {
        DialogPanel.Width=434;
        if(sourcePlayer.Playing)SourceAction("pause");
        Pause();
        Curtain.Visibility=Visibility.Visible;
        DialogTitle.Text=title;DialogContent.Children.Clear();
    }
    TextBox Field(string name,string value,bool multi=false)
    {
        DialogContent.Children.Add(Label(name));
        var box=new TextBox{Text=value,Margin=new Thickness(0,5,0,13),Padding=new Thickness(9,7,9,7),AcceptsReturn=multi,
            TextWrapping=multi?TextWrapping.Wrap:TextWrapping.NoWrap,Height=multi?80:34,VerticalScrollBarVisibility=multi?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden};
        DialogContent.Children.Add(box);
        return box;
    }
    void Submit(string label,Action action)
    {
        var reason=Label("");reason.Foreground=ColorOf("Accent");reason.Visibility=Visibility.Collapsed;reason.MaxHeight=65;
        DialogContent.Children.Add(reason);
        var ok=ActionButton(label,()=>{
            try{action();DismissClick(null,null);}
            catch(Exception ex){reason.Visibility=Visibility.Visible;reason.Text=ex.Message;}
        },true);
        ok.IsDefault=true;DialogContent.Children.Add(ok);
    }
    void DismissClick(object? s,RoutedEventArgs? e)
    {
        Curtain.Visibility=Visibility.Collapsed;TimelineView.Focus();
    }
    void TextClick(object? s,RoutedEventArgs? e)
    {
        Dialog("Add title");
        var box=Field("Title text","Your title",true);
        var duration=Field("Duration  ·  seconds","3");
        DialogContent.Children.Add(Label("Starts at the playhead on the title track. You can drag or trim it afterwards."));
        Submit("Add to timeline",()=>{
            var p=Doc.Clone();var c=p.Title(box.Text,edit.Head,Frames(double.Parse(duration.Text)));
            edit.Commit("Added title",p,c.Id);
        });
        box.Focus();box.SelectAll();
    }
    void RenameClick(object s,RoutedEventArgs e)
    {
        Dialog("Rename project");var box=Field("Project name",Doc.Name);
        Submit("Rename",()=>edit.Change("Project renamed",p=>p.Name=box.Text.Trim()));
        box.Focus();box.SelectAll();
    }
    void RatioClick(object? s,RoutedEventArgs? e)
    {
        Dialog("Canvas aspect ratio");
        foreach(var ratio in Project.Ratios)
        {
            var (w,h)=new Project{Ratio=ratio}.Dimensions(1080);
            DialogContent.Children.Add(ActionButton($"{ratio}     ·     {w} × {h}",()=>{
                edit.Change("Canvas set to "+ratio,p=>p.Ratio=ratio);DismissClick(null,null);
            },Doc.Ratio==ratio));
        }
    }
    void HelpClick(object? s,RoutedEventArgs? e)
    {
        Dialog("FRAME   /   Shortcuts");
        DialogContent.Children.Add(new TextBlock{Text="Ctrl+N / O / S     New / Open / Save\nCtrl+Shift+S       Save a copy\nCtrl+I / E         Import / Export\nCtrl+Z / Y         Undo / Redo\nSpace              Play or pause\n← / →              Step one frame\nShift+← / →        Step one second\nHome / End         Jump to start / end\nS / T              Split / Add title\nDel / Shift+Del    Delete / Ripple on track\nCtrl+D             Duplicate\nF / M              Fullscreen / Mute preview\nN / Alt+drag       Snap / Ignore snapping\nCtrl+wheel / \\     Zoom / Fit timeline",
            FontFamily=new FontFamily("Consolas"),FontSize=14,LineHeight=21,Margin=new Thickness(0,0,0,14)});
        DialogContent.Children.Add(Label("Double-click media for Source. Mark I/O, then comma to insert or period to overwrite. Esc returns to Program. Click + to append or drag onto a track. Tracks manages rows. Click Sync to include a row in ripple edits. Drag clip edges to trim. Click a track icon to hide and silence it. Project files reference your original media."));
        DialogContent.Children.Add(ActionButton("Licenses and source",LicenseDialog));
        if(File.Exists(Storage.Showcase))DialogContent.Children.Add(ActionButton("Adrift   ·   motion and tracking",()=>{DismissClick(null,null);if(CanReplace())OpenShowcase();}));
        DialogContent.Children.Add(ActionButton("Afterglow   ·   basic timeline",()=>{DismissClick(null,null);if(CanReplace())OpenDemo();}));
        DialogContent.Children.Add(ActionButton("Done",()=>DismissClick(null,null),true));
    }
    CancellationTokenSource? exportStop;
    Task? exportTask;
    string exportState="idle",exportPath="",exportError="";
    double progressValue;
    bool rendering=>exportTask!=null&&!exportTask.IsCompleted;
    object ExportState()=>new{state=exportState,path=exportPath,progress=progressValue,error=exportError};
    void ExportClick(object? s,RoutedEventArgs? e)
    {
        if(rendering)
        {
            Dialog("Rendering video");
            DialogContent.Children.Add(Label(exportPath));
            DialogContent.Children.Add(ActionButton("Cancel export",()=>{exportStop?.Cancel();DismissClick(null,null);}));
            DialogContent.Children.Add(ActionButton("Keep rendering",()=>DismissClick(null,null),true));
            return;
        }
        if(Doc.Duration==0){Status("Add at least one clip before exporting.");return;}
        Dialog("Export video");
        DialogContent.Children.Add(Label(Doc.Name+"    ·    "+TC(Doc.Duration)+"    ·    "+Doc.Ratio+"    ·    30 fps",true));
        DialogContent.Children.Add(Label("MP4   /   H.264 video   /   Stereo AAC at 48 kHz"));
        int height=1080;bool gpu=true;
        void Group(string text,string[] options,int chosen,Action<int> set)
        {
            var header=Label(text);header.Margin=new Thickness(0,17,0,3);DialogContent.Children.Add(header);
            var row=new UniformGridPanel(options.Length);DialogContent.Children.Add(row);
            void Paint(int i)
            {
                int j=0;
                foreach(Button b in row.Children){b.Foreground=ColorOf(j==i?"Accent":"Dim");b.BorderBrush=ColorOf(j++==i?"Accent":"Line");}
            }
            for(int i=0;i<options.Length;i++)
            {
                int idx=i;
                var b=ActionButton(options[i],()=>{set(idx);Paint(idx);});
                b.Margin=new Thickness(0,4,5,5);row.Children.Add(b);
            }
            Paint(chosen);
        }
        int[] sizes=[720,1080,2160];
        Group("Resolution",sizes.Select(v=>{var (w,h)=Doc.Dimensions(v);return $"{w} × {h}";}).ToArray(),1,i=>height=sizes[i]);
        Group("Encoder",["NVIDIA NVENC","CPU · x264"],0,i=>gpu=i==0);
        var output=ActionButton("Choose location and export",()=>{
            var picker=new SaveFileDialog{Filter="H.264 video|*.mp4",FileName=SafeName(Doc.Name),InitialDirectory=Storage.Exports,DefaultExt=".mp4"};
            if(picker.ShowDialog(this)!=true)return;
            DismissClick(null,null);
            BeginExport(picker.FileName,height,gpu,true);
        },true);
        output.Margin=new Thickness(0,22,0,0);DialogContent.Children.Add(output);
    }
    void BeginExport(string file,int height,bool gpu,bool overwrite)
    {
        Require(!rendering,"An export is already running.");
        Require(Doc.Duration>0,"Add clips to the timeline first.");
        Pause();
        StopWarm();
        exportStop?.Dispose(); exportStop=new();
        exportState="rendering";exportPath=file;exportError="";progressValue=0;
        ExportLabel.Text="0%  ·  Cancel";
        Status("Rendering "+file);
        exportTask=Render(Doc.Clone(),file,height,gpu,overwrite,exportStop.Token);
    }
    async Task Render(Project snapshot,string file,int height,bool gpu,bool overwrite,CancellationToken ct)
    {
        try
        {
            await Task.Run(FrameCache.PrepareExport,ct);
            await Media.Export(snapshot,file,height,gpu,overwrite,n=>{progressValue=n;ExportLabel.Text=$"{n:P0}  ·  Cancel";},ct);
            exportState="complete";Status("Exported   "+file);
        }
        catch(Exception ex)
        {
            if(ct.IsCancellationRequested){exportState="cancelled";Status("Export cancelled.");}
            else {exportState="error";exportError=ex.Message;Status("Export failed. "+ex.Message,true);}
        }
        finally
        {
            ExportLabel.Text="Export";
            if(DialogTitle.Text=="Rendering video")DismissClick(null,null);
        }
    }
}
