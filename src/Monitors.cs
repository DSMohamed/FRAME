// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using static Frame.Format;
namespace Frame;

public partial class MainWindow
{
    bool dual=true,sourceActive,updatingProgram;
    object MonitorInfo()=>new{
        layout=dual?"dual":"single",focus=sourceActive?"source":"program",
        sourceVisible=reel!=null&&(dual||sourceActive),programVisible=dual||!sourceActive,
        sourceFrame=reel==null?(int?)null:sourceHead,programFrame=edit.Head
    };
    void ActivateMonitor(bool source)
    {
        if(source&&reel==null)return;
        if(source&&playback.Playing)Pause();
        if(!source&&sourcePlayer.Playing)SourceAction("pause");
        if(sourceActive==source)return;
        sourceActive=source;
        LayoutMonitors();
    }
    void LayoutMonitors()
    {
        bool left=reel!=null&&(dual||sourceActive),right=dual||!sourceActive;
        SourceColumn.Width=new GridLength(left?1:0,GridUnitType.Star);
        ProgramColumn.Width=new GridLength(right?1:0,GridUnitType.Star);
        SourceFrame.Visibility=left?Visibility.Visible:Visibility.Collapsed;
        ProgramFrame.Visibility=right?Visibility.Visible:Visibility.Collapsed;
        SourceFrame.Margin=new Thickness(0,0,right?3:0,0);
        ProgramFrame.Margin=new Thickness(left?3:0,0,0,0);
        DualFooter.Visibility=left&&right?Visibility.Visible:Visibility.Collapsed;
        ProgramClock.Visibility=left&&right?Visibility.Collapsed:Visibility.Visible;
        SourceFrame.BorderBrush=ColorOf(sourceActive?"Accent":"Line");
        ProgramFrame.BorderBrush=ColorOf(!sourceActive&&left?"Accent":"Line");
        ShowSource.Visibility=reel!=null&&!left?Visibility.Visible:Visibility.Collapsed;
    }
    async Task<object> MonitorCommand(JsonElement o)
    {
        switch(Get(o,"action")){
            case "status":break;
            case "set":
                string? layout=Opt(o,"layout"),focus=Opt(o,"focus");
                Require(layout is null or "dual" or "single","Choose dual or single.");
                Require(focus is null or "source" or "program","Choose source or program.");
                Require(focus!="source"||reel!=null,"Open Source first.");
                if(layout!=null)dual=layout=="dual";
                ActivateMonitor(focus==null?sourceActive:focus=="source");
                if(reel!=null)BuildSource();else LayoutMonitors();
                break;
            case "compare":
                Require(reel!=null&&LoadedAsset!.Kind!="audio"&&Doc.Duration>0,"Open a visual source and put clips on the timeline.");
                int rev=edit.Revision;
                // Capture both heads and immutable project references before awaiting either preview.
                var pair=new[]{("Source",reel!,sourceHead),("Program",Doc,Math.Min(edit.Head,Doc.Duration-1))};
                List<object> content=[];
                foreach(var (name,project,f) in pair){
                    var bytes=await Media.Preview(project,f,540,lifetime.Token);
                    content.Add(new{type="text",text=$"{name} · revision {rev} · frame {f} · {project.TC(f)}"});
                    content.Add(new{type="image",mimeType="image/png",data=Convert.ToBase64String(bytes)});
                }
                return new{content};
            default:throw new ArgumentException("Unknown monitor action.");
        }
        return Mcp.Text(new{edit.Revision,monitors=MonitorInfo()});
    }
}
