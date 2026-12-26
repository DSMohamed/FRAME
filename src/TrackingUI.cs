// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using static Frame.Format;
namespace Frame;

public partial class MainWindow
{
    Button Options(string current,IEnumerable<(string Id,string Label)> items,Action<string> action)
    {
        var choices=items.ToArray();
        var button=ActionButton("",()=>{});
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        void Update(string id)=>button.Content=choices.First(x=>x.Id==id).Label+"    ▾";
        Update(current);
        button.Click+=(_,_)=>{
            var host=new StackPanel();
            var popup=new Popup{PlacementTarget=button,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true,
                Child=new Border{Width=Math.Max(180,button.ActualWidth),Background=ColorOf("Surface"),BorderBrush=ColorOf("Line"),
                    BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),Padding=new Thickness(5),
                    Child=new ScrollViewer{Content=host,MaxHeight=300,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}}};
            foreach(var item in choices){
                var b=new Button{Content=item.Label,FontSize=12,Foreground=ColorOf(current==item.Id?"Accent":"Ink")};
                b.Click+=(_,_)=>{popup.IsOpen=false;current=item.Id;Update(current);Try(()=>action(current));};
                host.Children.Add(b);
            }
            popup.IsOpen=true;
        };
        return button;
    }
    async void TrackClick(object sender,RoutedEventArgs e)
    {
        if(tracking){
            Dialog("Object tracking");
            DialogContent.Children.Add(Label($"Processed {pointsRead} of {trackingRun!.Count} frames."));
            DialogContent.Children.Add(ActionButton("Cancel tracking",()=>{trackStop?.Cancel();DismissClick(null,null);}));
            DialogContent.Children.Add(ActionButton("Keep tracking",()=>DismissClick(null,null),true));return;
        }
        if(edit.Active is not {Media:not null} c||!c.Track.StartsWith('V')||Doc.Source(c.Media).Kind!="video")
        {Status("Select a video clip on a video track first.",true);return;}
        int first=edit.Head>=c.Start&&edit.Head<c.End-1?edit.Head:c.Start;
        if(c.Length<2){Status("Choose at least two video frames.",true);return;}
        Dialog("Track an object");
        DialogPanel.Width=640;
        var help=Label("Loading the selected video…");DialogContent.Children.Add(help);
        try
        {
            var png=await Compositor.Png(ObjectTracker.Isolate(Doc,c),first,360,lifetime.Token);
            if(!Curtain.IsVisible||!DialogContent.Children.Contains(help))return;
            var bitmap=Media.Bitmap(png);
            double scale=Math.Min(588d/bitmap.PixelWidth,Math.Clamp(ActualHeight-365,210,380)/bitmap.PixelHeight);
            double w=bitmap.PixelWidth*scale,h=bitmap.PixelHeight*scale;
            help.Text="Drag a box around a distinctive object. Include a little space around its edges.";
            var boxCanvas=new Canvas{Width=w,Height=h,Background=new ImageBrush(bitmap),Cursor=Cursors.Cross,Margin=new Thickness(0,12,0,8)};
            DialogContent.Children.Add(boxCanvas);
            var selection=new Border{BorderBrush=ColorOf("Accent"),BorderThickness=new Thickness(2),
                Background=new SolidColorBrush(Color.FromArgb(42,255,128,84)),Visibility=Visibility.Collapsed};
            boxCanvas.Children.Add(selection);
            Point anchor=new();
            SelectionBox? rect=null;
            void Draw(Point p)
            {
                double px=Math.Clamp(p.X,0,w),py=Math.Clamp(p.Y,0,h);
                double x=Math.Min(px,anchor.X),y=Math.Min(py,anchor.Y);
                Canvas.SetLeft(selection,x);Canvas.SetTop(selection,y);
                selection.Width=Math.Abs(px-anchor.X);selection.Height=Math.Abs(py-anchor.Y);
                selection.Visibility=Visibility.Visible;
                rect=new(x/w,y/h,selection.Width/w,selection.Height/h);
            }
            boxCanvas.MouseLeftButtonDown+=(_,ev)=>{anchor=ev.GetPosition(boxCanvas);boxCanvas.CaptureMouse();Draw(anchor);};
            boxCanvas.MouseMove+=(_,ev)=>{if(boxCanvas.IsMouseCaptured)Draw(ev.GetPosition(boxCanvas));};
            boxCanvas.MouseLeftButtonUp+=(_,ev)=>{Draw(ev.GetPosition(boxCanvas));boxCanvas.ReleaseMouseCapture();};
            var info=Label($"Starts at {Doc.TC(first)}   ·   Track up to {Math.Min(1800,c.End-first)} frames. Review the result after tracking.");
            DialogContent.Children.Add(info);
            string mode="blur";
            var modes=new List<(string,string)>{("blur","Blur the object"),("label","Follow with a new label")};
            modes.AddRange(Doc.Clips.Where(x=>x.Id!=c.Id&&x.Track[0]!='A'&&x.Start<=first&&x.End>first+1)
                .Select(x=>(x.Id,"Follow with "+x.Track+" · "+Doc.Label(x))));
            var settings=new UniformGridPanel(2){Margin=new Thickness(0,4,0,6)};
            var layout=new StackPanel();
            var fields=new UniformGridPanel(2);
            TextBox Entry(string name,string value)
            {
                var p=new StackPanel{Margin=new Thickness(3,4,3,4)};
                p.Children.Add(Label(name));
                var b=new TextBox{Text=value,Margin=new Thickness(0,3,0,0)};
                p.Children.Add(b);fields.Children.Add(p);return b;
            }
            var count=Entry("Frames",Math.Min(c.End-first,300).ToString());
            var amount=Entry("Strength · 1–80","32");
            var amountLabel=(TextBlock)((StackPanel)amount.Parent).Children[0];
            layout.Children.Add(Label("Tracking result"));
            layout.Children.Add(Options(mode,modes,id=>{
                mode=id;amountLabel.Text=id=="blur"?"Strength · 1–80":id=="label"?"Label text":"Y offset · -1 to 1";
                amount.Text=id=="blur"?"32":id=="label"?"Subject":"0";
                int last=id is "label" or "blur"?c.End:Math.Min(c.End,Doc.Find(id).End);
                count.Text=Math.Min(last-first,300).ToString();
            }));
            settings.Children.Add(layout);settings.Children.Add(fields);
            DialogContent.Children.Add(settings);
            Submit("Track and apply",()=>{
                Require(rect!=null && rect.Width*bitmap.PixelWidth>=9&&rect.Height*bitmap.PixelHeight>=9&&rect.Width*rect.Height<=.48,"Select an object smaller than half of the picture.");
                string op=mode is "blur" or "label"?mode:"follow";
                StartTrack(c,rect!,first,int.Parse(count.Text),op,mode,op=="label"?amount.Text:"Subject",0,
                    op=="label"?-.2:op=="follow"?double.Parse(amount.Text):0,op=="blur"?double.Parse(amount.Text):32);
            });
        }
        catch(Exception ex){help.Text=ex.Message;}
    }
}
