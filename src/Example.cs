// SPDX-License-Identifier: MPL-2.0
#if DEBUG
using System.Numerics;
namespace Frame;

// Original project media. Generate once at build time with --make-example.
public static class Example
{
    const int W=1280,H=720;
    static Vector3 Color(int rgb)=>new((rgb>>16)&255,(rgb>>8)&255,rgb&255);
    static double Noise(double x,int seed)
    {
        static double Hash(int i)
        {
            uint n=unchecked((uint)(i*374761393));
            n=(n^(n>>13))*1274126177u;
            return ((n^(n>>16))&65535)/32768.0-1;
        }
        int k=(int)Math.Floor(x);
        double t=x-k;
        return Hash(k+seed)*(1-t)+Hash(k+seed+1)*t;
    }
    static int[] Ridge(int i,int shot)
    {
        int[] line=new int[W+260];
        var rand=new Random(103+i*333+shot);
        for(int x=0;x<line.Length;x++)
        {
            double u=x/(double)W;
            double y=.38+i*.063 + .10*Math.Cos(5*u+shot+i*.95) + .06*Math.Sin(10*u+i*2+shot*3);
            if(shot==0) y=.46+i*.058-.19*Math.Pow(Math.Abs((u-.54)*2),1.5)+.05*Math.Sin(13*u+i*2.7);
            if(shot==2)y+=.025;
            for(int f=1;f<=512;f*=2)y+=Noise(u*f*3.5,shot*88+f*45+i*78)*.071/Math.Pow(f,.82);
            line[x]=(int)(y*H);
        }
        if(i>=3)
        {
            int max=(int)Math.Pow(2,i-2)*3;
            var ground=(int[])line.Clone();
            for(int x=20;x<line.Length-20;x+=rand.Next(2,Math.Max(3,max/4)))
            {
                int ht=(int)(max*(rand.NextDouble()+.2));
                if(i==6 && (x<240 || x>W+35))ht*=3;
                int baseY=ground[x];
                for(int dx=-ht/5;dx<=ht/5;dx++)
                {
                    int j=x+dx;
                    if(j<0||j>=line.Length)continue;
                    int above=ht-(int)(Math.Abs(dx)*(5+rand.NextDouble()*2));
                    line[j]=Math.Min(line[j],baseY-above);
                }
            }
        }
        return line;
    }
    static void Video(string file,int shot)
    {
        int[][] tones=[
            [0x534767,0xE58979,0xFFD392,0xffb47e,0xdb7969,0xae5660,0x803f56,0x482c49,0x271e37,0x14142b,0x0e1020],
            [0x182f4c,0x708dab,0xffad8c,0xd79c97,0x968399,0x5d6282,0x414568,0x2b3356,0x1e2546,0x131939,0x0b1128],
            [0x102639,0x285578,0x8dc9c9,0x75adbd,0x528b9e,0x366d85,0x285469,0x203950,0x152e44,0x0b1b32,0x050f20]];
        var palette=tones[shot].Select(Color).ToArray();
        var ridges=Enumerable.Range(0,7).Select(i=>Ridge(i,shot)).ToArray();
        int sunX=new int[]{810,370,880}[shot],sunY=new int[]{303,231,187}[shot];
        int rad=new int[]{96,54,45}[shot];
        var sunlight=Color(shot==2?0xeaffff:0xffefbf);
        Vector3[] sky=new Vector3[(W+32)*H];
        var random=new Random(338);
        for(int y=0;y<H;y++)for(int x=0;x<W+32;x++)
        {
            float k=y/(float)H;
            float dist=MathF.Sqrt((sunX-x)*(sunX-x)+(sunY-y)*(sunY-y));
            float glow=MathF.Exp(-dist/220);
            Vector3 rgb=k<.27f?Vector3.Lerp(palette[0],palette[1],k/.27f):Vector3.Lerp(palette[1],palette[2],Math.Min(1,(k-.27f)/.25f));
            rgb=Vector3.Lerp(rgb,sunlight,glow*.59f);
            var cloud=Noise(y*.22+x*.008,shot+9)*Noise(x*.01,shot+(y/6));
            rgb+=new Vector3((float)(cloud*13));
            if(dist<=rad)rgb=sunlight;
            if(shot>0&&y<245&&random.Next(1300)==1)rgb+=new Vector3(random.Next(28,124));
            sky[y*(W+32)+x]=rgb;
        }
        using var proc=Media.Start(["-v","error","-f","rawvideo","-s","1280x720","-pix_fmt","rgb24","-r","30","-i","pipe:0","-c:v","libx264","-preset","veryfast","-crf","18","-pix_fmt","yuv420p","-threads","4","-y",file],stdin:true);
        var error=proc.StandardError.ReadToEndAsync();
        var data=new byte[W*H*3];
        int[] grain=Enumerable.Range(0,W*H).Select(i=>random.Next(-4,5)).ToArray();
        for(int f=0;f<120;f++)
        {
            double t=f/120d;
            var move=Enumerable.Range(0,7).Select(i=>(int)(t*(8+i*i*3))+i*7).ToArray();
            int lake=shot==1?420:510;
            Parallel.For(0,H,new ParallelOptions{MaxDegreeOfParallelism=5},y=>{
                bool water=y>lake;
                int yy=water?lake-(int)((y-lake)*.74):y;
                int ripple=water?(int)(Math.Sin(y*22.2+t*9)*(y-lake)*.065):0;
                float wave=(float)Noise(y*1.9-t*4,4);
                for(int x=0;x<W;x++)
                {
                    int xx=Math.Clamp(x+ripple,0,W-1);
                    var rgb=sky[yy*(W+32)+xx+(int)(t*6)];
                    for(int i=0;i<5;i++)if(yy>=ridges[i][xx+move[i]])rgb=palette[i+3]+new Vector3(Math.Max(0,yy-ridges[i][xx+move[i]])*.052f);
                    if(water)
                    {
                        rgb=Vector3.Lerp(rgb,palette[6],.43f)+new Vector3(wave*7);
                        if(Math.Abs(xx-sunX)<(y-lake)*.26+16 && wave>.26)rgb=Vector3.Lerp(rgb,sunlight,.24f+wave*.4f);
                    }
                    for(int i=5;i<7;i++)
                    {
                        double bank=Math.Max(0,1-Math.Abs(x/(double)W-.5)*2);
                        if(y>=ridges[i][x+move[i]]+bank*360)rgb=palette[i+3];
                    }
                    var idx=y*W+x;
                    rgb+=new Vector3(grain[idx]);
                    rgb=Vector3.Clamp(rgb,Vector3.Zero,new Vector3(255));
                    data[idx*3]=(byte)rgb.X; data[idx*3+1]=(byte)rgb.Y;data[idx*3+2]=(byte)rgb.Z;
                }
            });
            for(int bird=0;bird<6;bird++)
            {
                int bx=(int)(305+bird*49+t*149);
                int by=(int)(151+31*Math.Sin(t*3+bird)+bird*8);
                for(int dx=-8;dx<=8;dx++)
                {
                    int dy=(int)(Math.Sin(t*15+bird)*Math.Abs(dx)*.55+dx*dx*.025);
                    int idx=((by+dy)*W+bx+dx)*3;
                    for(int z=0;z<3;z++)data[idx+z]=data[idx+W*3+z]=(byte)(44+z*7);
                }
            }
            proc.StandardInput.BaseStream.Write(data);
        }
        proc.StandardInput.Close();proc.WaitForExit();
        if(proc.ExitCode!=0)throw new Exception(error.Result);
    }
    static void Audio(string path)
    {
        int n=48000*12;
        using var b=new BinaryWriter(File.Create(path));
        b.Write("RIFF"u8);b.Write(36+n*2);b.Write("WAVEfmt "u8);b.Write(16);b.Write((short)1);b.Write((short)1);
        b.Write(48000);b.Write(96000);b.Write((short)2);b.Write((short)16);b.Write("data"u8);b.Write(n*2);
        double[] notes=[293.66,440,554.37,659.26,246.94,369.99,440,587.33,196,293.66,369.99,440,220,329.63,440,554.37];
        for(int i=0;i<n;i++)
        {
            double t=i/48000d,v=0;
            for(int j=0;j<16;j++)
            {
                double x=t-j*.75;
                if(x<0)break;
                double p=x*notes[j]*Math.Tau;
                v+=(Math.Sin(p)+.34*Math.Sin(p*2.002)+.08*Math.Sin(p*3))*Math.Min(1,x*60)*Math.Exp(-x*1.48);
                if(j%4==0)v+=.5*(Math.Sin(p/4)+.55*Math.Sin(p/2))*Math.Min(1,x*3)*Math.Exp(-x*.65);
            }
            b.Write((short)(v*7200*Math.Min(1,12-t)));
        }
    }
    public static void Create()
    {
        var dir=Path.GetDirectoryName(Storage.Demo)!;
        Directory.CreateDirectory(dir);
        var p=new Project{Name="Afterglow"};
        string[] files=["01 · Sundown.mp4","02 · Still water.mp4","03 · Blue hour.mp4","Soft light.wav"];
        for(int i=0;i<4;i++)
        {
            string path=Path.Combine(dir,files[i]);
            if(i==3)Audio(path);else Video(path,i);
            var a=new Asset{Kind=i==3?"audio":"video",Path=files[i],Width=i==3?0:W,Height=i==3?0:H,Duration=i==3?12:4,Audio=i==3};
            p.Assets.Add(a);
            var c=p.Insert(a.Id);
            if(i==2)c.FadeOut=21;
        }
        var title=p.Title("Afterglow",0,106);
        title.Size=150; title.Serif=true;title.Color="#FFF5DC";title.FadeOut=18;title.Y=.02;
        var end=p.Title("B L U E   H O U R",252,93);end.Size=48;end.FadeIn=20;end.FadeOut=18;end.Color="#E2F4FF";
        p.Validate();
        File.WriteAllText(Storage.Demo,p.Serialize());
    }
}
#endif
