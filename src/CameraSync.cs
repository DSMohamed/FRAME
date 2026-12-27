// SPDX-License-Identifier: MPL-2.0
using static Frame.Format;
namespace Frame;

// Compare short-time energy to tolerate changes in gain, polarity and microphone.
static class CameraSync
{
    const int Hz=200;
    static async Task<double[]> Envelope(Asset a,CancellationToken token,double start=0,int duration=30)
    {
        Require(a.Online&&a.Audio&&a.Kind=="video","Audio sync needs online videos with recorded sound.");
        var pcm=await Media.Run(["-v","error","-nostdin","-protocol_whitelist","file","-ss",Num(start),"-i",a.Path,
            "-map","0:a:0","-t",duration.ToString(),"-ac","1","-ar","8000","-f","s16le","pipe:1"],token);
        var env=new double[pcm.Length/80];
        for(int i=0;i<env.Length;i++){
            double sum=0;
            for(int j=0;j<80;j+=2){
                double x=BitConverter.ToInt16(pcm,i*80+j);
                sum+=x*x;
            }
            env[i]=Math.Sqrt(sum/40);
        }
        Require(env.Length>=Hz&&env.Max()>32,"Need at least a second of audible camera sound.");
        return env;
    }
    static (int Lag,double Score) Compare(double[] a,double[] b,CancellationToken token,int seconds=10)
    {
        var scores=new List<(int Lag,double Score)>();
        int minimum=Math.Max(Hz,Math.Min(a.Length,b.Length)/2);
        for(int lag=-seconds*Hz;lag<=seconds*Hz;lag++){
            token.ThrowIfCancellationRequested();
            int x=Math.Max(0,-lag),y=x+lag,n=Math.Min(a.Length-x,b.Length-y);
            if(n<minimum)continue;
            double u=0,v=0,uu=0,vv=0,uv=0;
            for(int i=0;i<n;i++){
                double p=a[x+i],q=b[y+i];
                u+=p;v+=q;uu+=p*p;vv+=q*q;uv+=p*q;
            }
            double va=uu-u*u/n,vb=vv-v*v/n;
            if(va<.0025*uu||vb<.0025*vv||va<=0||vb<=0)continue;
            scores.Add((lag,(uv-u*v/n)/Math.Sqrt(va*vb)));
        }
        var best=scores.OrderByDescending(x=>x.Score).FirstOrDefault();
        double rival=scores.Where(x=>Math.Abs(x.Lag-best.Lag)>Hz/10).Select(x=>x.Score).DefaultIfEmpty().Max();
        Require(best.Score>=.55&&best.Score-rival>=.08,"Audio match weak or ambiguous. Use manual frame offsets.");
        return best;
    }
    internal record DriftResult(string AssetId,double StartMs,double EndMs,double ChangeMs,double Score);
    // Offsets are already in sequence frames. Measure changes in residual lag
    // across two disjoint windows without moving clips or retiming the master.
    public static async Task<DriftResult[]> Drift(Project p,Camera[] cameras,CancellationToken token)
    {
        Require(cameras.Length is >=2 and <=8&&cameras.DistinctBy(c=>c.AssetId).Count()==cameras.Length&&
            cameras.All(c=>c.OffsetFrames>=0&&c.OffsetFrames<=p.MaxFrame),"Choose 2–8 different cameras with nonnegative offsets.");
        const int window=10;
        double Offset(Camera c)=>c.OffsetFrames/(double)p.Fps;
        double span=cameras.Min(c=>p.Source(c.AssetId).Duration-Offset(c));
        Require(span>=2*window,"Drift check needs at least 20 seconds of common footage.");
        async Task<double[]> Read(Camera c,bool end)=>await Envelope(p.Source(c.AssetId),token,
            Offset(c)+(end?span-window:0),window);
        var first=await Read(cameras[0],false);
        var last=await Read(cameras[0],true);
        var result=new List<DriftResult>();
        foreach(var c in cameras.Skip(1)){
            var head=await Read(c,false);
            var tail=await Read(c,true);
            Require(head.Length>=9*Hz&&tail.Length>=9*Hz&&first.Length>=9*Hz&&last.Length>=9*Hz,
                "Audio does not cover both comparison windows.");
            var a=await Task.Run(()=>Compare(first,head,token,2),token);
            var b=await Task.Run(()=>Compare(last,tail,token,2),token);
            result.Add(new(c.AssetId,a.Lag*1000d/Hz,b.Lag*1000d/Hz,(b.Lag-a.Lag)*1000d/Hz,Math.Min(a.Score,b.Score)));
        }
        return result.ToArray();
    }
    public static async Task<(Camera[] Angles,double[] Scores)> Match(Project p,string[] ids,CancellationToken token)
    {
        Require(ids.Length is >=2 and <=8&&ids.Distinct().Count()==ids.Length,"Choose 2–8 distinct cameras.");
        var reference=await Envelope(p.Source(ids[0]),token);
        int[] lag=new int[ids.Length];
        double[] scores=new double[ids.Length];
        scores[0]=1;
        for(int i=1;i<ids.Length;i++){
            var other=await Envelope(p.Source(ids[i]),token);
            (lag[i],scores[i])=await Task.Run(()=>Compare(reference,other,token),token);
        }
        int earliest=lag.Min();
        var cameras=ids.Select((id,i)=>new Camera(id,p.Frames((lag[i]-earliest)/(double)Hz))).ToArray();
        Require(cameras.All(c=>c.OffsetFrames<p.Frames(p.Source(c.AssetId).Duration)),"No common camera interval.");
        return (cameras,scores);
    }
}
