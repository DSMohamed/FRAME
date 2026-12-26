// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using static Frame.Format;
namespace Frame;

public partial class MainWindow
{
    int inspectorTab;
    string motionProperty="zoom",defaultEase="smooth";
    Action? updateCurve;
    static string Pretty(string name)=>name switch{
        "easeIn"=>"Ease in","easeOut"=>"Ease out","bezier"=>"Cubic Bézier","wipeLeft"=>"Wipe left","wipeRight"=>"Wipe right",
        "wipeDown"=>"Wipe down","wipeUp"=>"Wipe up","slideLeft"=>"Slide left","slideRight"=>"Slide right","dipBlack"=>"Dip to black",
        _=>char.ToUpperInvariant(name[0])+name[1..]
    };
    Button SmallAction(string name,Action action,bool accent=false)
    {
        var b=ActionButton(name,action);b.Padding=new Thickness(2,2,2,2);b.Margin=new Thickness(2,4,2,1);b.FontSize=12;
        if(accent){b.Foreground=ColorOf("Accent");b.BorderBrush=ColorOf("Accent");}
        return b;
    }
    void BuildMotion(Clip c)
    {
        bool audio=c.Track.StartsWith('A');
        bool hasAudio=!c.VideoOnly&&c.Media!=null&&Doc.Source(c.Media).Audio;
        var available=Motion.Parameters.Where(p=>p.Name=="gain"?hasAudio:!audio).ToArray();
        if(!available.Any(x=>x.Name==motionProperty))motionProperty=available[0].Name;
        string prop=motionProperty;
        var spec=Motion.Spec(prop);
        int LocalFrame()=>Math.Clamp(edit.Head-c.Start,0,c.Length-1);
        KeyPoint? Current()=>c.Keys.FirstOrDefault(k=>k.Property==prop&&k.Frame==LocalFrame());
        var keys=c.Keys.Where(k=>k.Property==prop&&k.Frame>=0&&k.Frame<c.Length).OrderBy(k=>k.Frame).ToArray();
        var choose=Options(prop,available.Select(p=>(p.Name,p.Label+(c.Keys.Any(k=>k.Property==p.Name)?"    ◆":""))),
            id=>{motionProperty=id;BuildInspector();});
        choose.Margin=new Thickness(0,10,0,1);
        Inspector.Children.Add(choose);
        void Go(int f){Seek(c.Start+Math.Clamp(f,0,c.Length-1));TimelineView.Follow();}
        var chart=new CurveEditor(c,spec,Go,(old,k)=>{
            Pause();
            SetClip(c,x=>{Motion.Clear(x,prop,old.Frame);Motion.Put(x,k);});
            Go(k.Frame);
        });
        Inspector.Children.Add(chart);
        var transport=new DockPanel{Margin=new Thickness(0,0,0,5)};
        var position=Label("");position.Foreground=ColorOf("Accent");position.FontFamily=new FontFamily("Consolas");
        transport.Children.Add(position);
        var keyCount=Label(keys.Length+" keys");keyCount.HorizontalAlignment=HorizontalAlignment.Right;
        transport.Children.Add(keyCount);Inspector.Children.Add(transport);
        var nav=new UniformGridPanel(4);
        nav.Children.Add(SmallAction("|‹",()=>Go(0)));
        nav.Children.Add(SmallAction("‹  ◆",()=>Go(keys.Where(k=>k.Frame<LocalFrame()).LastOrDefault()?.Frame??0)));
        nav.Children.Add(SmallAction("◆  ›",()=>Go(keys.FirstOrDefault(k=>k.Frame>LocalFrame())?.Frame??(c.Length-1))));
        nav.Children.Add(SmallAction("›|",()=>Go(c.Length-1)));Inspector.Children.Add(nav);
        var row=new DockPanel{Margin=new Thickness(0,10,0,0)};
        var input=new TextBox{Width=69,FontFamily=new FontFamily("Consolas"),TextAlignment=TextAlignment.Center,Margin=new Thickness(7,0,0,0)};
        var slider=new Slider{Minimum=spec.Min,Maximum=spec.Max,TickFrequency=spec.Step,IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(input,Dock.Right);row.Children.Add(input);row.Children.Add(slider);Inspector.Children.Add(row);
        string easing=Current()?.Ease??defaultEase;
        var easeButton=Options(easing,Motion.Easings.Select(x=>(x,Pretty(x))),name=>{
            easing=defaultEase=name;
            if(Current() is {} k)SetClip(c,z=>Motion.Put(z,k with {Ease=name}));
            else if(name=="bezier")EditBezier(c,new KeyPoint(prop,LocalFrame(),Motion.At(c,prop,LocalFrame()),name));
        });
        var actionRow=new UniformGridPanel(2);
        void Add()
        {
            double val=double.Parse(input.Text.Trim().Replace(',','.'));
            Pause();int f=LocalFrame();
            var key=Current()??new KeyPoint(prop,f,val,easing);
            SetClip(c,k=>Motion.Put(k,key with {Value=val,Ease=easing}));
            Go(f);
        }
        var add=SmallAction("◆  Add key",Add,true);
        var remove=SmallAction("Delete key",()=>SetClip(c,z=>Motion.Clear(z,prop,LocalFrame())));
        actionRow.Children.Add(add);actionRow.Children.Add(remove);Inspector.Children.Add(actionRow);
        var header=Label("Outgoing easing");header.Margin=new Thickness(0,12,0,0);Inspector.Children.Add(header);
        Inspector.Children.Add(easeButton);
        var bez=SmallAction("Edit Bézier handles",()=>EditBezier(c,Current()??new KeyPoint(prop,LocalFrame(),Motion.At(c,prop,LocalFrame()),"bezier")));
        Inspector.Children.Add(bez);
        if(c.Keys.Any(k=>k.Property==prop))Inspector.Children.Add(SmallAction("Clear "+spec.Label+" keys",()=>SetClip(c,z=>Motion.Clear(z,prop))));
        var hint=Label("Click to scrub. Double-click to add a key. Drag a dot to change its time and value.");hint.Margin=new Thickness(0,10,0,0);Inspector.Children.Add(hint);
        bool syncing=false;
        slider.ValueChanged+=(_,_)=>{if(!syncing)input.Text=slider.Value.ToString("0.####");};
        slider.PreviewMouseDown+=(_,_)=>Pause();
        input.GotKeyboardFocus+=(_,_)=>{Pause();input.SelectAll();};
        input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Try(Add);e.Handled=true;}};
        updateCurve=()=>{
            int f=LocalFrame();chart.Frame=f;chart.InvalidateVisual();
            position.Text=$"Frame {f} / {c.Length-1}";
            if(slider.IsMouseCaptureWithin||input.IsKeyboardFocused)return;
            syncing=true;
            slider.Value=Motion.At(c,prop,f);input.Text=slider.Value.ToString("0.####");
            var point=Current();easing=point?.Ease??defaultEase;
            easeButton.Content=Pretty(easing)+"    ▾";
            add.Content=point==null?"◆  Add key":"◆  Update key";remove.IsEnabled=point!=null;
            bez.Visibility=easing=="bezier"?Visibility.Visible:Visibility.Collapsed;
            syncing=false;
        };
        updateCurve();
    }
    void EditBezier(Clip c,KeyPoint key)
    {
        Dialog("Cubic Bézier easing");
        DialogContent.Children.Add(Label($"Outgoing segment at frame {key.Frame}. X controls time (0–1). Y controls progress (−2 to 3), including overshoot."));
        var f1=Field("First handle X",Num(key.X1));var f2=Field("First handle Y",Num(key.Y1));
        var f3=Field("Second handle X",Num(key.X2));var f4=Field("Second handle Y",Num(key.Y2));
        Submit("Apply curve",()=>{
            var k=key with {Ease="bezier",X1=double.Parse(f1.Text),Y1=double.Parse(f2.Text),X2=double.Parse(f3.Text),Y2=double.Parse(f4.Text)};
            edit.Change("Updated Bézier curve",p=>Motion.Put(p.Find(c.Id),k));defaultEase="bezier";
        });
    }
    delegate void ParameterRow(string label,double val,double min,double max,double step,Action<Clip,double> set,string suffix="");
    void BuildEffects(Clip c,ParameterRow number)
    {
        Section("Looks");
        var page=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        string[] palette=["#292C34","#303441","#633929","#48415D","#594034","#543344","#2F4943","#253E57"];
        for(int i=0;i<Motion.Presets.Length;i++)
        {
            string name=Motion.Presets[i];
            var b=SmallAction(Pretty(name),()=>SetClip(c,x=>Motion.Preset(x,name)));
            b.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(palette[i]));
            page.Children.Add(b);
        }
        Inspector.Children.Add(page);
        Section("Image");
        foreach(var p in Motion.Parameters[7..25])
        {
            if(p.Name=="maskX")Section("Tracked blur");
            if(p.Name=="flipX")Section("Mirror");
            string key=p.Name;
            string name=key switch{"maskX"=>"Center X","maskY"=>"Center Y","maskW"=>"Width","maskH"=>"Height","maskBlur"=>"Strength",_=>p.Label};
            number(name,Motion.Base(c,key),p.Min,p.Max,p.Step,(item,val)=>Motion.Set(item,key,val));
        }
        var hint=Label("Use Motion to animate these settings. Keyframes override static values.");hint.Margin=new Thickness(0,10,0,0);
        Inspector.Children.Add(hint);
    }
    void BuildTransitions(Clip c)
    {
        bool previous=Doc.Clips.Any(z=>z.Track==c.Track&&z.End==c.Start);
        Section("Incoming transition");
        var desc=Label(previous?"Mixes with the preceding clip. Holds its last frame if no more footage is available.":"No adjacent clip. The picture appears over the layer beneath.");
        desc.Margin=new Thickness(0,0,0,6);Inspector.Children.Add(desc);
        var choices=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        foreach(string kind in Motion.Transitions)
        {
            var b=SmallAction(Pretty(kind),()=>{
                SetClip(c,z=>Motion.Join(z,kind,z.TransitionFrames,z.TransitionEase));
                Seek(c.Start+Math.Min(c.TransitionFrames,c.Length)/2);TimelineView.Follow();
            },kind==c.Transition);
            choices.Children.Add(b);
        }
        Inspector.Children.Add(choices);
        Section("Duration and easing");
        var row=new DockPanel();
        var value=new TextBox{Text=c.TransitionFrames.ToString(),Width=63,VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(value,Dock.Right);row.Children.Add(value);row.Children.Add(Label("Frames   ·   1–300"));
        Inspector.Children.Add(row);
        string ease=c.TransitionEase;
        Inspector.Children.Add(Options(ease,Motion.Easings.Select(x=>(x,Pretty(x))),id=>ease=id));
        Inspector.Children.Add(SmallAction("Apply timing",()=>{
            int n=int.Parse(value.Text);
            SetClip(c,z=>Motion.Join(z,z.Transition,n,ease));Seek(c.Start+Math.Min(c.Length,Math.Clamp(n,1,300))/2);
        },true));
        Inspector.Children.Add(SmallAction("Play from cut",()=>{Seek(Math.Max(0,c.Start-15));Play();}));
    }
}
