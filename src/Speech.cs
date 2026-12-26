using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using static Frame.Format;

namespace Frame;

public partial class MainWindow
{
    record Segment(int StartFrame,int EndFrame,string Text);
    string speechState="idle",speechError="";
    List<Segment> speechResults=[];
    CancellationTokenSource? speechStop;
    Task? speechTask;
    bool analyzing=>speechTask!=null&&!speechTask.IsCompleted;
    void SpeechClick(object sender,RoutedEventArgs e)
    {
        Dialog("Speech tools");
        if(analyzing)
        {
            DialogContent.Children.Add(Label("Analyzing audio locally. Keep the project unchanged until the job finishes."));
            DialogContent.Children.Add(ActionButton("Cancel analysis",()=>{speechStop?.Cancel();DismissClick(null,null);}));
            return;
        }
        if(edit.Active is not {Media:not null} c|| !Doc.Source(c.Media).Audio)
        {
            DialogContent.Children.Add(Label("Select a video with sound or an audio clip to generate captions or remove quiet passages."));
            DialogContent.Children.Add(ActionButton("Done",()=>DismissClick(null,null),true));return;
        }
        DialogContent.Children.Add(Label(Doc.Label(c)+"   ·   "+TC(c.Length),true));
        var info=Label("Generate editable titles on the T track using local speech recognition. Check the words and timing before export.");
        info.Margin=new Thickness(0,10,0,12);DialogContent.Children.Add(info);
        var lang=Field("Spoken language  ·  auto, en, ar, fr…","auto");
        void Run(string op)
        {
            DismissClick(null,null);
            StartSpeech(c.Id,op,lang.Text.Trim().ToLowerInvariant(),-35,.5);
        }
        DialogContent.Children.Add(ActionButton("Generate captions",()=>Run("captions"),true));
        var cut=Label($"Cut silences of at least 0.5s below −35 dB, leaving 0.1s padding. Later clips on {c.Track} move earlier. Other tracks stay in place. Undo reverses all cuts.");
        cut.Margin=new Thickness(0,17,0,10);DialogContent.Children.Add(cut);
        DialogContent.Children.Add(ActionButton("Remove silence",()=>Run("trim")));
    }
    void StartSpeech(string id,string action,string lang,int threshold,double min)
    {
        Require(!analyzing,"An audio analysis job is running.");
        Require(action is "transcribe" or "captions" or "silence" or "trim","Unknown speech action.");
        Require(threshold is >=-65 and <=-15 && min is >=.2 and <=10,"Invalid silence settings.");
        Require(Regex.IsMatch(lang,"^(auto|[a-z]{2,3})$"),"Use auto or a language code such as en or ar.");
        var c=Doc.Find(id);
        Require(c.Media!=null && Doc.Source(c.Media).Audio,"Select a clip with an audio stream.");
        Pause();
        speechStop?.Dispose();
        speechStop=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        speechState="running";speechError="";speechResults=[];
        SpeechButton.Content="Analyzing…";
        Status("Analyzing "+Doc.Label(c)+" locally. Keep the timeline unchanged.");
        speechTask=Analyze(c,action,lang,threshold,min,speechStop.Token);
    }
    async Task Analyze(Clip c,string action,string lang,int threshold,double min,CancellationToken ct)
    {
        int revision=edit.Revision;
        string stem="speech-"+Id();
        string wav=Path.Combine(Storage.Cache,stem+".wav");
        string json=Path.Combine(Storage.Cache,stem+".json");
        try
        {
            // Isolate this source clip, preserving speed and source trim, ignoring level and fades.
            var p=new Project{Assets=[Doc.Source(c.Media)],Clips=[c with {Start=0,Gain=1,FadeIn=0,FadeOut=0}]};
            var args=Media.Graph(p,0,c.Length,360,false,true);
            args.AddRange(["-ar","16000","-ac","1","-c:a","pcm_s16le",wav]);
            await Media.Run(args,ct);
            List<Segment> items=[];
            if(action is "captions" or "transcribe")
            {
                string model=Path.Combine(AppContext.BaseDirectory,"MediaTools","ggml-base.bin");
                await Media.Run(["-ng","-t","6","-m",model,"-l",lang,"-ml","32","-sow","-oj","-of",stem,"-f",stem+".wav"],ct,"whisper-cli");
                using var result=JsonDocument.Parse(await File.ReadAllTextAsync(json,ct));
                int last=c.Start;
                foreach(var piece in result.RootElement.GetProperty("transcription").EnumerateArray())
                {
                    var offsets=piece.GetProperty("offsets");
                    int start=Math.Max(last,c.Start+Frames(offsets.GetProperty("from").GetDouble()/1000));
                    int end=Math.Min(c.End,c.Start+Frames(offsets.GetProperty("to").GetDouble()/1000));
                    var text=piece.GetProperty("text").GetString()?.Trim()??"";
                    if(text.Length==0 || end<=start)continue;
                    items.Add(new(start,end,text));last=end;
                }
            }
            else
            {
                var bytes=await Media.Run(["-v","error","-nostdin","-i",wav,"-af",$"silencedetect=noise={threshold}dB:d={Num(min)},ametadata=print:file=-","-f","null","-"],ct);
                int? start=null;
                void End(int end)
                {
                    if(start==null)return;
                    int lo=start.Value+3,hi=Math.Min(end,c.End)-3;
                    if(hi>lo)items.Add(new(lo,hi,""));
                    start=null;
                }
                foreach(var line in Encoding.UTF8.GetString(bytes).Split('\n'))
                {
                    if(line.StartsWith("lavfi.silence_start="))start=c.Start+Frames(double.Parse(line.Split('=')[1]));
                    if(line.StartsWith("lavfi.silence_end="))End(c.Start+Frames(double.Parse(line.Split('=')[1])));
                }
                End(c.End);
            }
            ct.ThrowIfCancellationRequested();
            Require(revision==edit.Revision,"Project changed during audio analysis. Run the analysis again.");
            speechResults=items;
            if(action=="captions" && items.Count>0)
            {
                var next=Doc.Clone();
                foreach(var item in items)
                {
                    Require(!next.Clips.Any(t=>t.IsTitle && item.StartFrame<t.End && item.EndFrame>t.Start),"A title overlaps the captions. Move it aside and try again.");
                    var title=next.Title(item.Text,item.StartFrame,item.EndFrame-item.StartFrame);
                    title.Size=Doc.Ratio=="16:9"?59:52;title.Y=.68;title.Backdrop=true;
                }
                edit.Commit($"Created {items.Count} editable caption(s) on T",next);
            }
            else if(action=="trim" && items.Count>0)
            {
                var next=Doc.Clone();
                int removed=0,pos=c.Start;
                next.Clips.Remove(c);
                foreach(var cut in items.Append(new Segment(c.End,c.End,"")))
                {
                    int length=cut.StartFrame-pos;
                    if(length>0)
                    {
                        var fragment=c with {Id=pos==c.Start?c.Id:Id(), Start=pos-removed,Length=length, In=c.In+(pos-c.Start)*c.Speed/30,
                            FadeIn=pos==c.Start?c.FadeIn:0,FadeOut=cut.StartFrame==c.End?c.FadeOut:0};
                        fragment.ShiftKeys(c.Start-pos);
                        if(pos!=c.Start)fragment.Transition="none";
                        next.Clips.Add(fragment);
                    }
                    removed+=cut.EndFrame-cut.StartFrame;
                    pos=cut.EndFrame;
                }
                foreach(var later in next.Clips.Where(t=>t.Track==c.Track && t.Start>=c.End))later.Start-=removed;
                edit.Commit($"Removed {Sec(removed)} seconds of silence on {c.Track}",next);
            }
            else Status($"Audio analysis finished  ·  {items.Count} range(s) found");
            speechState="complete";
        }
        catch(Exception ex)
        {
            speechState=ct.IsCancellationRequested?"cancelled":"error";
            speechError=ct.IsCancellationRequested?"Analysis cancelled.":ex.Message;
            Status(speechError,true);
        }
        finally
        {
            SpeechButton.Content="Speech";
            try{File.Delete(wav);File.Delete(json);}catch(IOException){}
        }
    }
}
