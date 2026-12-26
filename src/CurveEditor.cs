// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
namespace Frame;

sealed class CurveEditor : FrameworkElement
{
    readonly Clip clip;
    readonly Parameter prop;
    readonly Action<int> seek;
    readonly Action<KeyPoint,KeyPoint> move;
    KeyPoint? drag,ghost;
    Point origin;
    readonly KeyPoint[] points;
    public int Frame;
    const double Pad=9;
    static readonly Brush Orange=new SolidColorBrush(Color.FromRgb(255,128,84));
    static readonly Brush GridBrush=new SolidColorBrush(Color.FromRgb(53,57,68));
    static readonly Brush BackgroundBrush=new SolidColorBrush(Color.FromRgb(17,19,24));
    double WidthInside=>Math.Max(1,ActualWidth-2*Pad);
    double HeightInside=>Math.Max(1,ActualHeight-2*Pad);
    double X(double f)=>Pad+f*WidthInside/Math.Max(1,clip.Length-1);
    double Y(double v)=>Pad+(prop.Max-v)*HeightInside/(prop.Max-prop.Min);
    int At(double x)=>Math.Clamp((int)Math.Round((x-Pad)/WidthInside*(clip.Length-1)),0,clip.Length-1);
    public CurveEditor(Clip c,Parameter p,Action<int> scrub,Action<KeyPoint,KeyPoint> changed)
    {
        clip=c;prop=p;seek=scrub;move=changed;
        Height=104;Cursor=Cursors.Cross;Margin=new Thickness(0,8,0,5);
        points=c.Keys.Where(k=>k.Property==prop.Name&&k.Frame>=0&&k.Frame<c.Length).ToArray();
        ToolTip="Scrub the graph, drag a point to move it, or double-click to add a keyframe.";
    }
    protected override void OnRender(DrawingContext d)
    {
        d.DrawRoundedRectangle(BackgroundBrush,new Pen(GridBrush,1),new Rect(0,0,ActualWidth,ActualHeight),6,6);
        for(int i=0;i<=4;i++)
        {
            double x=Pad+i*WidthInside/4,y=Pad+i*HeightInside/4;
            d.DrawLine(new Pen(GridBrush,.7),new Point(x,Pad),new Point(x,Pad+HeightInside));
            d.DrawLine(new Pen(GridBrush,.7),new Point(Pad,y),new Point(Pad+WidthInside,y));
        }
        Clip sample=clip;
        if(ghost!=null && drag!=null){
            sample=clip with {};Motion.Clear(sample,prop.Name,drag.Frame);Motion.Put(sample,ghost);
        }
        var path=new StreamGeometry();
        using(var ctx=path.Open()){
            ctx.BeginFigure(new Point(Pad,Y(Motion.At(sample,prop.Name,0))),false,false);
            for(int i=1;i<=145;i++)
            {
                double f=(clip.Length-1)*i/145d;
                ctx.LineTo(new Point(X(f),Y(Motion.At(sample,prop.Name,f))),true,false);
            }
        }
        d.DrawGeometry(null,new Pen(Orange,1.8),path);
        d.DrawLine(new Pen(Brushes.White,1),new Point(X(Frame),3),new Point(X(Frame),ActualHeight-3));
        foreach(var k in points){
            var plotted=k==drag&&ghost!=null?ghost:k;
            var pt=new Point(X(plotted.Frame),Y(plotted.Value));
            d.DrawEllipse(plotted.Frame==Frame?Brushes.White:Orange,new Pen(BackgroundBrush,1),pt,4.7,4.7);
        }
        if(ghost!=null && drag==null)d.DrawEllipse(Brushes.White,null,new Point(X(ghost.Frame),Y(ghost.Value)),4,4);
    }
    KeyPoint AtPoint(Point p,KeyPoint? from)
    {
        double v=prop.Max-(p.Y-Pad)/HeightInside*(prop.Max-prop.Min);
        v=Math.Clamp(Math.Round(v/prop.Step)*prop.Step,prop.Min,prop.Max);
        return (from??new KeyPoint(prop.Name,0,0)) with {Frame=At(p.X),Value=v};
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        origin=e.GetPosition(this);
        drag=points.Where(k=>Math.Abs(X(k.Frame)-origin.X)<8&&Math.Abs(Y(k.Value)-origin.Y)<8)
            .OrderBy(k=>Math.Abs(X(k.Frame)-origin.X)).FirstOrDefault();
        if(e.ClickCount>1&&drag==null)
        {
            var k=AtPoint(origin,null);move(k,k);return;
        }
        CaptureMouse();
        seek(drag?.Frame??At(origin.X));
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if(!IsMouseCaptured)return;
        var p=e.GetPosition(this);
        if(drag==null)seek(At(p.X));
        else if((p-origin).Length>3){
            ghost=AtPoint(p,drag);Frame=ghost.Frame;InvalidateVisual();
        }
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        var old=drag;var next=ghost;
        ReleaseMouseCapture();
        if(old!=null&&next!=null)move(old,next);
    }
    protected override void OnLostMouseCapture(MouseEventArgs e){drag=ghost=null;InvalidateVisual();}
}
