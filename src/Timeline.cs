// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Frame.Format;

namespace Frame;

public sealed class Timeline : FrameworkElement
{
    const double Left=116, Top=29;
    public Editor Editor {get;set;}=new();
    public Dictionary<string,BitmapSource> Thumbs {get;}=[];
    public static string ThumbKey(Asset a,bool wave,double seconds=0)=>
        wave && a.Kind=="video"?a.Id+":wave":seconds>0?a.Id+":"+Num(seconds):a.Id;
    public event Action<string?>? SelectClip;
    public event Action<int>? Seek;
    public event Action<string>? Feedback;
    public event Action<string,string,int>? InsertMedia;
    public event Action? RangeChanged;
    public bool Snap=true;
    public double Offset;
    public double Unit=3;
    public bool Fitted=true;
    double Row=>Math.Max(1,(ActualHeight-Top)/Editor.Doc.Tracks.Length);
    public double Page=>Math.Max(1,ActualWidth-Left);
    public double MaxScroll=>Math.Max(0,Editor.Doc.Duration*Unit-Page*.85);
    double X(int frame)=>Left+frame*Unit-Offset;
    int At(double x)=>Math.Max(0,(int)Math.Round((x+Offset-Left)/Unit));
    int Lane(double y)=>Math.Clamp((int)((y-Top)/Row),0,Editor.Doc.Tracks.Length-1);
    string Track(double y)=>Editor.Doc.Tracks[Lane(y)];
    static readonly Dictionary<string,Brush> Colors=[];
    static Brush B(string s)
    {
        if(Colors.TryGetValue(s,out var b))return b;
        var col=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+s));col.Freeze();Colors[s]=col;return col;
    }
    public Timeline()
    {
        AllowDrop=true;
        DragOver+=(_,e)=>{
            if(e.Data.GetDataPresent("frameAsset"))
            {
                e.Effects=DragDropEffects.Copy;e.Handled=true;
            }
        };
        Drop+=(_,e)=>{
            if(e.Data.GetData("frameAsset") is string id)
            {
                var pt=e.GetPosition(this);
                InsertMedia?.Invoke(id,Track(pt.Y),SnapFrame(At(pt.X),null));
                e.Handled=true;
            }
        };
        SizeChanged+=(_,_)=>{if(Fitted)Fit();else UpdateRange();};
    }
    public void Fit()
    {
        Fitted=true;Offset=0;
        int frames=Editor.Doc.Duration>0?Editor.Doc.Duration:15*Editor.Doc.Fps;
        Unit=Math.Clamp(Page*.945/frames,.00008,32);
        UpdateRange();
    }
    public void UpdateRange()
    {
        Offset=Math.Clamp(Offset,0,MaxScroll);
        InvalidateVisual(); RangeChanged?.Invoke();
    }
    public void Zoom(double step,double? anchor=null)
    {
        var px=Math.Clamp(anchor??X(Editor.Head),Left,Left+Page);
        var before=(px+Offset-Left)/Unit;
        Unit=Math.Clamp(step,Math.Max(.00008,Page*.5/Math.Max(Editor.Doc.Duration,15*Editor.Doc.Fps)),32);
        Offset=before*Unit-px+Left;
        Fitted=false; UpdateRange();
    }
    public void Follow()
    {
        double at=X(Editor.Head);
        if(at>Left+Page-3||at<Left)
        {
            Offset=Editor.Head*Unit-Page*.12;UpdateRange();
        }
        else InvalidateVisual();
    }
    static readonly Typeface Regular=new("Segoe UI");
    static readonly Typeface Bold=new(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
    static readonly Typeface Mono=new("Consolas");
    double dpi;
    void Label(DrawingContext d,string label,double x,double y,Brush color,double fs=12,double max=200,Typeface? type=null)
    {
        if(max<10)return;
        var f=new FormattedText(label,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,type??Regular,fs,color,dpi)
            { MaxTextWidth=Math.Min(5000,max), MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis };
        d.DrawText(f,new Point(x,y-f.Height/2));
    }
    static void Line(DrawingContext d,Brush b,double x,double y,double xx,double yy,double width=1)
        =>d.DrawLine(new Pen(b,width),new Point(x,y),new Point(xx,yy));
    protected override void OnRender(DrawingContext d)
    {
        if(ActualHeight<=Top || ActualWidth<Left)return;
        dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        d.DrawRectangle(B("15171C"),null,new Rect(0,0,ActualWidth,ActualHeight));
        d.DrawRectangle(B("202229"),null,new Rect(0,0,ActualWidth,Top));
        var doc=Editor.Doc;
        for(int i=0;i<doc.Tracks.Length;i++)
        {
            double y=Top+i*Row;
            var t=Editor.Doc.Tracks[i];
            bool off=doc.Muted.Contains(t);
            d.DrawRectangle(B(i%2==1?"17191F":"191B21"),null,new Rect(0,y,ActualWidth,Row));
            d.DrawRectangle(B("1E2027"),null,new Rect(0,y,Left,Row));
            Line(d,B("2B2D35"),0,y,ActualWidth,y);
            var clr=B(off?"696C77":i==0?"E0B9FF":t[0]=='A'?"77DCC1":"93BFFD");
            Label(d,t,9,y+Row/2,clr,12,31,Bold);
            bool sync=doc.SyncLocks.Contains(t);
            if(sync)d.DrawRoundedRectangle(B("19483F"),null,new Rect(39,y+Row/2-10,38,20),4,4);
            Label(d,"Sync",44,y+Row/2,B(sync?"88F5D2":"969DAF"),11,36,sync?Bold:Regular);
            double cy=y+Row/2, cx=95;
            var pen=new Pen(B(off?"FF8054":"A1A5B3"),1.2);
            if(t[0]!='A')
            {
                d.PushTransform(new TranslateTransform(cx,cy));
                d.DrawGeometry(null,pen,Geometry.Parse("M-8,0 Q0,-9.5 8,0 Q0,9.5 -8,0 Z"));
                d.DrawEllipse(pen.Brush,null,new Point(0,0),2.25,2.25);d.Pop();
            }
            else
            {
                for(int j=-2;j<=2;j++){double ht=6-Math.Abs(j)*2;Line(d,pen.Brush,cx+j*3,cy-ht,cx+j*3,cy+ht,1.5);}
            }
            if(off)Line(d,B("FF8054"),cx-7,cy-7,cx+7,cy+7,1.8);
        }
        Label(d,Editor.Doc.TC(Editor.Head),13,Top/2,B("FF986F"),12,102,Mono);
        d.PushClip(new RectangleGeometry(new Rect(Left,0,Page,ActualHeight)));
        int[] seconds=[1,2,3,5,10,15,20,30,60,120,300,600,1800,3600,7200,14400,28800,57600];
        int[] steps=[1,2,5,10,15,..seconds.Select(s=>s*doc.Fps)];
        int step=steps.FirstOrDefault(f=>f*Unit>=82,steps[^1]);
        for(int t=At(Left)/step*step;t<At(ActualWidth)+step;t+=step)
        {
            double x=X(t);
            Line(d,B("34363E"),x,Top,x,ActualHeight);
            Line(d,B("777B85"),x,Top-8,x,Top);
            for(int j=1;j<5;j++)Line(d,B("51535E"),x+j*Unit*step/5,Top-4,x+j*Unit*step/5,Top);
            string stamp=step<doc.Fps?Editor.Doc.TC(t)[3..]:t>=3600*doc.Fps?Editor.Doc.TC(t)[..8]:doc.Short(t);
            Label(d,stamp,x+6,Top/2-1,B("AFB3C0"),11,100,Mono);
        }
        foreach(var c in doc.Clips)
        {
            if(ghost?.Id==c.Id)continue;
            DrawClip(d,c,c.Id==Editor.Selected||c.Link!=null&&c.Link==Editor.Active?.Link,doc.Muted.Contains(c.Track));
        }
        if(ghost!=null)DrawClip(d,ghost,true,false);
        foreach(var cue in doc.Markers){
            double xx=X(cue.Frame);
            if(xx<Left||xx>ActualWidth)continue;
            Line(d,B("6BEAC3"),xx,1,xx,Top,3);
            d.DrawRectangle(B("143E38"),null,new Rect(xx+1,0,92,15));
            Label(d,cue.Label,xx+4,7,B("92FFCC"),11,86);
        }
        double pos=Math.Round(X(Editor.Head))+.5;
        var accent=B("FF8054");
        Line(d,accent,pos,0,pos,ActualHeight,1.5);
        d.PushTransform(new TranslateTransform(pos,0));
        d.DrawGeometry(accent,null,Geometry.Parse("M-6,0 H6 V12 L0,18 L-6,12 Z"));
        d.Pop(); d.Pop();
        Line(d,B("363943"),Left-1,0,Left-1,ActualHeight);
    }
    void DrawClip(DrawingContext d,Clip c,bool active,bool muted)
    {
        double x=X(c.Start)+1,width=Math.Max(c.Length*Unit-2,2),hh=Row-6;
        if(x+width<Left||x>ActualWidth||hh<6)return;
        double y=Top+Array.IndexOf(Editor.Doc.Tracks,c.Track)*Row+3;
        bool audio=c.Track.StartsWith('A');
        var color=B(c.NestId!=null?"226A66":c.Angles.Length>0?"805233":c.IsTitle?"644988":audio?"23584F":c.Track=="V1"?"315489":"295A73");
        var highlight=B(c.IsTitle?"E2C7FF":audio?"8BF3CF":"C7DCFF");
        double begin=Math.Max(Left-6,x),end=Math.Min(x+width,ActualWidth+6);
        if(end<=begin)return;
        Rect rect=new(begin,y,end-begin,hh);
        if(muted)d.PushOpacity(.33);
        var clipShape=new RectangleGeometry(rect,5,5);
        d.PushClip(clipShape);
        d.DrawRectangle(color,null,rect);
        double tx=begin+9;
        bool waveform=false;
        if(c.Media!=null)
        {
            var a=Editor.Doc.Source(c.Media);
            if(!c.VideoOnly&&a.Audio&&c.Gain>0&&Thumbs.TryGetValue(ThumbKey(a,true),out var wave))
            {
                double inset=c.In*Editor.Doc.Fps/c.Speed*Unit;
                double full=a.Duration*Editor.Doc.Fps/c.Speed*Unit;
                if(full>0)
                {
                    double sourceL=Math.Clamp((begin-x+inset)/full,0,.9999), sourceR=Math.Clamp((end-x+inset)/full,sourceL+.00001,1);
                    var brush=new ImageBrush(wave){Viewbox=new Rect(sourceL,0,sourceR-sourceL,1),Stretch=Stretch.Fill};
                    d.DrawRectangle(brush,null,new Rect(begin,y+hh*(audio?.35:.53),end-begin,hh*(audio?.59:.42)));
                    waveform=true;
                }
            }
            if(!audio && (Thumbs.TryGetValue(ThumbKey(a,false,c.In),out var b)||Thumbs.TryGetValue(a.Id,out b)))
            {
                var imgW=hh*16/9;
                d.DrawImage(b,new Rect(x,y,imgW,hh));
                tx=Math.Max(begin+7,x+imgW+9);
            }
        }
        if(c.IsTitle)Label(d,"T",tx,y+hh*.5,highlight,14,20,Bold);
        if(c.IsTitle)tx+=20;
        string name=(c.Link==null?"":"↔  ")+Editor.Doc.Label(c)+(c.Speed!=1?$"  ·  {c.Speed:0.##}×":"");
        Label(d,name,tx,y+hh*(audio||waveform?.27:hh>=47 && !c.IsTitle?.36:.5),B("F5F7FD"),12,end-tx-6,Bold);
        if(!audio && !waveform && !c.IsTitle && hh>=47)Label(d,Editor.Doc.TC(c.Length)[3..],tx,y+hh*.71,highlight,11,end-tx-4,Mono);
        if(c.FadeIn>0)Line(d,highlight,x,y+hh,x+Math.Min(c.Length,c.FadeIn)*Unit,y,1.2);
        if(c.FadeOut>0)Line(d,highlight,x+width,y+hh,x+width-Math.Min(c.Length,c.FadeOut)*Unit,y,1.2);
        if(c.Transition!="none")
        {
            double edge=x+Math.Min(c.TransitionFrames,c.Length)*Unit;
            d.DrawRectangle(B("3858DEC7"),null,new Rect(x,y,Math.Max(1,edge-x),hh));
            Line(d,B("86F4EB"),x,y+hh,edge,y,1.5);
            Line(d,B("86F4EB"),edge,y,edge,y+hh,1.5);
        }
        double prior=double.NegativeInfinity;
        foreach(int f in c.Keys.Select(k=>k.Frame).Where(f=>f>=0&&f<c.Length).Distinct().Order())
        {
            double px=Math.Clamp(X(c.Start+f),x+4,Math.Max(x+4,x+width-4));
            if(px<Left||px>ActualWidth||px-prior<4)continue;
            prior=px;
            d.PushTransform(new TranslateTransform(px,y+hh-6));
            d.DrawGeometry(B("FFE1A2"),new Pen(B("9F22130E"),1),Geometry.Parse("M0,-4 L4,0 0,4 -4,0Z"));d.Pop();
        }
        if(active && width>17)
        {
            foreach(double grip in new[]{x+4,x+width-4})Line(d,B("FFF7ED"),grip,y+hh*.32,grip,y+hh*.68,2);
        }
        d.Pop();
        d.DrawGeometry(null,new Pen(active?B("FFB18D"):B("33FFFFFF"),active?2:1),clipShape);
        if(muted)d.Pop();
    }
    enum Mode{None,Seek,Left,Right,Move}
    Mode mode;
    Point down;
    Clip? origin,ghost;
    Clip? Hit(Point pt)=>pt.X<Left||pt.Y<Top?null:Editor.Doc.Clips.FirstOrDefault(c=>c.Track==Track(pt.Y) && pt.X>=X(c.Start) && pt.X<X(c.End));
    Mode Side(Clip c,double x)=>c.Length*Unit>14 && x-X(c.Start)<=7 ? Mode.Left : c.Length*Unit>14 && X(c.End)-x<=7 ? Mode.Right:Mode.Move;
    int SnapFrame(int f,Clip? ignore)
    {
        if(!Snap || (Keyboard.Modifiers&ModifierKeys.Alt)!=0)return f;
        double best=8;
        int result=f;
        void Check(int other)
        {
            var diff=Math.Abs(f-other)*Unit;if(diff<best){best=diff;result=other;}
        }
        Check(0);Check(Editor.Head);
        foreach(var c in Editor.Doc.Clips)if(c.Id!=ignore?.Id){Check(c.Start);Check(c.End);}
        return result;
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        down=e.GetPosition(this);
        if(down.X<Left)
        {
            if(down.Y>=Top && down.X>37)
            {
                var track=Track(down.Y);
                bool sync=down.X<=78;
                Editor.Change((sync?"Sync lock · ":"Toggled ")+track,p=>p.ManageTrack(sync?"sync":"mute",track,
                    enabled:!(sync?p.SyncLocks:p.Muted).Contains(track)));
            }
            return;
        }
        origin=Hit(down);
        if(origin==null)
        {
            if(down.Y>=Top)SelectClip?.Invoke(null);
            mode=Mode.Seek;Seek?.Invoke(At(down.X));
        }
        else
        {
            SelectClip?.Invoke(origin.Id); mode=Side(origin,down.X);
            if(Editor.Head<origin.Start||Editor.Head>=origin.End)Seek?.Invoke(origin.Start);
        }
        CaptureMouse();e.Handled=true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var pt=e.GetPosition(this);
        if(mode==Mode.None)
        {
            ToolTip=pt.X<Left&&pt.Y>=Top?Editor.Doc.TrackLabel(Track(pt.Y))+(pt.X>78?" · Toggle track":pt.X>37?" · Toggle sync lock":""):null;
            var clip=Hit(pt);
            Cursor=clip!=null?(Side(clip,pt.X)==Mode.Move?Cursors.Hand:Cursors.SizeWE):pt.X<Left&&pt.X>37?Cursors.Hand:Cursors.Arrow;
            return;
        }
        if(mode==Mode.Seek){Seek?.Invoke(At(pt.X));return;}
        if(origin==null||((pt-down).Length<3&&ghost==null))return;
        var c=origin;
        ghost=c with {};
        int delta=(int)Math.Round((pt.X-down.X)/Unit);
        var a=c.Media==null?null:Editor.Doc.Source(c.Media);
        if(mode==Mode.Left)
        {
            int min=c.NestId!=null?Math.Max(0,c.Start-Editor.Doc.Frames(c.In)):a==null||a.Still?0:Math.Max(0,c.Start-(int)Math.Floor(c.In*Editor.Doc.Fps/c.Speed+.001));
            ghost.TrimLeft(Math.Clamp(SnapFrame(c.Start+delta,c),min,c.End-1),Editor.Doc.Fps);
        }
        else if(mode==Mode.Right)
        {
            int max=c.NestId!=null?Editor.Doc.Nest(c.NestId).Length-Editor.Doc.Frames(c.In):a==null||a.Still?Editor.Doc.MaxFrame:Math.Max(1,Editor.Doc.Frames((a.Duration-c.In)/c.Speed));
            ghost.Length=Math.Clamp(SnapFrame(c.End+delta,c)-c.Start,1,max);
        }
        else
        {
            var start=SnapFrame(c.Start+delta,c);
            if(start==c.Start+delta)start=SnapFrame(c.End+delta,c)-c.Length;
            ghost.Start=Math.Max(0,start);
            if(Track(pt.Y)[0]==c.Track[0])ghost.Track=Track(pt.Y);
        }
        Feedback?.Invoke($"{ghost.Track}     {Editor.Doc.TC(ghost.Start)}   →   {Editor.Doc.TC(ghost.End)}     ·     Duration  {Editor.Doc.TC(ghost.Length)}");
        InvalidateVisual();
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        var result=ghost;ghost=null;mode=Mode.None;
        ReleaseMouseCapture();
        if(result!=null && result!=origin)
        {
            try
            {
                Editor.Change("Adjusted clip",p=>{
                    var old=p.Find(result.Id);
                    p.Clips[p.Clips.IndexOf(old)]=result;
                    p.Match(result,old);
                    if(old.End==result.End&&old.Start!=result.Start)p.Partner(result)?.ShiftKeys(old.Start-result.Start);
                });
            }
            catch(Exception ex){Feedback?.Invoke(ex.Message);}
        }
        origin=null;InvalidateVisual();
    }
    protected override void OnLostMouseCapture(MouseEventArgs e){mode=Mode.None;ghost=null;InvalidateVisual();}
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))return;
        if((Keyboard.Modifiers&ModifierKeys.Control)!=0)Zoom(Unit*Math.Pow(1.25,e.Delta/120.0),e.GetPosition(this).X);
        else {Offset-=e.Delta;UpdateRange();}
        e.Handled=true;
    }
}
