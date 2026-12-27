// SPDX-License-Identifier: MPL-2.0
#if DEBUG
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Frame;
public partial class MainWindow
{
    async Task TestWindow()
    {
        string root=Path.Combine(Storage.Root,"tests");
        Directory.CreateDirectory(root);
        void Log(string s)=>File.AppendAllText(Path.Combine(root,"report.txt"),s+"\n");
        void Capture(string name)
        {
            Shell.UpdateLayout();
            var image=new RenderTargetBitmap((int)Shell.ActualWidth,(int)Shell.ActualHeight,96,96,PixelFormats.Pbgra32);
            image.Render(Shell);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
            using var f=File.Create(Path.Combine(root,name+".png"));encoder.Save(f);
        }
        try
        {
            Log("Process "+Environment.ProcessId);
            OpenDemo();
            await Task.Delay(1800);
            Capture("window");
            LibraryClick(null,null);Capture("bins");DismissClick(null,null);
            AssetDialog(Doc.Assets.First());Capture("asset");DismissClick(null,null);
            CreateNestDialog();Capture("nest");DismissClick(null,null);
            CreateCameraDialog();Capture("cameras");DismissClick(null,null);
            var scene=Doc.Clone();
            scene.Clips.Clear();
            var angles=scene.Assets.Where(a=>a.Kind=="video").Take(3).Select(a=>new Camera(a.Id)).ToArray();
            var camera=scene.MakeCameras(angles,1,0,90,null,0,null);
            edit.Commit("Multicam QA",scene,camera.Id);
            Seek(32);CutCamera(camera,2);Seek(54);
            await Task.Delay(550);
            for(int count=2;count<=8;count++){
                var panel=AnglePanel(count);
                for(int i=0;i<count;i++)panel.Children.Add(new System.Windows.Controls.Button{Height=168});
                panel.Measure(new Size(800,1000));
                panel.Arrange(new Rect(0,0,800,panel.DesiredSize.Height));
                foreach(UIElement tile in panel.Children){
                    var bottom=tile.TranslatePoint(new Point(0,tile.RenderSize.Height),panel).Y;
                    Format.Require(bottom<=panel.RenderSize.Height&&tile.RenderSize.Height>=168,"Clipped camera tile");
                }
            }
            Log("Grid layout 2–8 passed");
            CameraGrid(edit.Active!);await Task.Delay(1800);Capture("multicam");DismissClick(null,null);
            OpenDemo();await Task.Delay(350);
            LicenseDialog();Capture("licenses");DismissClick(null,null);
            EngineClick(null,null);Capture("engine");DismissClick(null,null);
            Log("Initial: "+Notice.Text);
            SourceOpen(Doc.Source(edit.Active!.Media));
            SourceSeek(30);SourceAction("markIn");SourceAction("markOut",70);
            await Task.Delay(550);Capture("source");
            RatioClick(null,null);Capture("settings");DismissClick(null,null);
            var oldWidth=Width;Width=1040;await Task.Delay(300);Capture("dual-small");Width=oldWidth;
            TracksClick(this,new RoutedEventArgs());await Task.Delay(150);Capture("tracks");DismissClick(null,null);
            edit.Change("Sequence QA",p=>{p.ManageTrack("add","","video");p.ManageTrack("sync","A1",enabled:true);});
            videoTarget="V3";routing="video";SourceEdit("overwrite",0);SourceClose();
            await Task.Delay(450);Capture("sequence");
            OpenDemo();
            var id=edit.Selected!;
            edit.Change("Animation QA",p=>{
                var c=p.Find(id);
                Motion.Put(c,new("zoom",0,1,"bezier",.3,-.2,.7,1.2));Motion.Put(c,new("zoom",77,2.55,"smooth"));Motion.Put(c,new("zoom",119,1.16));
                Motion.Join(p.Clips.First(x=>x.Track=="V1"&&x.Start==120),"iris",25,"smooth");
            });
            inspectorTab=1;BuildInspector();await Task.Delay(650);Capture("motion");
            inspectorTab=2;BuildInspector();await Task.Delay(300);Capture("effects");
            inspectorTab=3;Select(Doc.Clips.First(x=>x.Track=="V1"&&x.Start==120).Id);Seek(132);await Task.Delay(700);Capture("mix");
            Select(id);Seek(0);TrackClick(this,new RoutedEventArgs());await Task.Delay(800);Capture("tracking");DismissClick(null,null);
            inspectorTab=0;OpenDemo();
            Play();await Task.Delay(2300);
            Log("Playback frame "+edit.Head+" "+Notice.Text);
            Pause(); Seek(35);await Task.Delay(450);
            CutClick(null,null);Log("Split: "+Doc.Clips.Count+" "+Notice.Text);
            UndoClick(null,null);
            Select(Doc.Clips.First(c=>c.IsTitle).Id);
            await Task.Delay(800);
            Capture("type");
            Width=1100;Height=704;
            await Task.Delay(350);
            Capture("small");
            ExportClick(null,null);
            await Task.Delay(300);Capture("export");
            Log("Done");
        }
        catch(Exception ex){Log(ex.ToString());}
        finally{closing=true;playback.Stop();lifetime.Cancel();File.Delete(Storage.Recovery);Close();}
    }
}
#endif
