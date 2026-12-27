// SPDX-License-Identifier: MPL-2.0
using static Frame.Format;
namespace Frame;

// Compare short-time energy to tolerate changes in gain, polarity and microphone.
static class CameraSync
{
    const int Hz=200;
    static async Task<double[]> Envelope(Asset a,CancellationToken token)
    {
        Require(a.Online&&a.Audio&&a.Kind=="video","Audio sync needs online videos with recorded sound.");
        var pcm=await Media.Run(["-v","error","-nostdin","-protocol_whitelist","file","-i",a.Path,
            "-map","0:a:0","-t","30","-ac","1","-ar","8000","-f","s16le","pipe:1"],token);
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
    static (int Lag,double Score) Compare(double[] a,double[] b,CancellationToken token)
    {
        var scores=new List<(int Lag,double Score)>();
        int minimum=Math.Max(Hz,Math.Min(a.Length,b.Length)/2);
        for(int lag=-10*Hz;lag<=10*Hz;lag++){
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
