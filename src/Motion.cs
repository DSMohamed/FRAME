// SPDX-License-Identifier: MPL-2.0
using static Frame.Format;
namespace Frame;

public sealed record KeyPoint(string Property,int Frame,double Value,string Ease="smooth",
    double X1=.25,double Y1=.1,double X2=.25,double Y2=1);

public record Parameter(string Name,string Label,double Min,double Max,double Default=0,double Step=.01);

public static class Motion
{
    public static readonly string[] Easings=["linear","smooth","easeIn","easeOut","hold","bezier"];
    public static readonly string[] Transitions=["none","dissolve","wipeLeft","wipeRight","wipeUp","wipeDown","slideLeft","slideRight","iris","diamond","blinds","zoom","flash","dipBlack","spin"];
    public static readonly Parameter[] Parameters=[
        new("zoom","Scale",.1,4,1),new("x","Position X",-1,1),new("y","Position Y",-1,1),
        new("rotation","Rotation °",-1080,1080,0,1),new("opacity","Opacity",0,1,1),
        new("brightness","Brightness",-.5,.5),new("saturation","Saturation",0,3,1),new("contrast","Contrast",0,3,1),
        new("warmth","Warmth",-1,1),new("sepia","Sepia",0,1),new("invert","Invert",0,1),
        new("blur","Blur",0,60,0,.5),new("sharpen","Sharpen",0,3),new("glow","Glow",0,2),
        new("vignette","Vignette",0,1),new("grain","Grain",0,1),new("pixelate","Mosaic",0,100,0,1),
        new("shake","Shake",0,1),new("flipX","Mirror X",0,1,0,1),new("flipY","Mirror Y",0,1,0,1),
        new("maskX","Blur center X",0,1,.5),new("maskY","Blur center Y",0,1,.5),
        new("maskW","Blur width",.01,1,.2),new("maskH","Blur height",.01,1,.2),new("maskBlur","Region blur",0,80,0,1),
        new("gain","Volume",0,3,1)
    ];
    public static readonly Dictionary<string,Parameter> Specs=Parameters.ToDictionary(p=>p.Name);
    public static readonly string[] Presets=["clean","noir","sunset","dream","retro","punch","negative","frost"];
    public static Parameter Spec(string prop)=>Specs.TryGetValue(prop,out var spec)?spec:throw new ArgumentException("Unknown property "+prop);
    public static bool Active(Project p)=>p.Clips.Any(c=>!c.Track.StartsWith('A')&&
        (c.Effects.Count!=0||c.Keys.Any(k=>k.Property!="gain")||c.Transition!="none"));
    static void Check(Clip c,string prop,double value)
    {
        var s=Spec(prop);
        Require(!c.Track.StartsWith('A')||prop=="gain","Only gain can be animated on an audio track.");
        Require(!c.IsTitle||prop!="gain","Titles have no audio.");
        Require(value>=s.Min && value<=s.Max,$"{s.Label} must be between {s.Min} and {s.Max}.");
    }
    public static void Validate(Clip c)
    {
        Require(Transitions.Contains(c.Transition) && c.TransitionFrames is >=1 and <=300 &&
            Easings.Contains(c.TransitionEase) && (c.Transition=="none" || !c.Track.StartsWith('A')),"Invalid transition.");
        Require(c.Keys.Length<=20000 && c.Effects.Count<=Specs.Count,"Too many keyframes or effects.");
        var seen=new HashSet<(string,int)>();
        foreach(var k in c.Keys)
        {
            Check(c,k.Property,k.Value);
            Require(seen.Add((k.Property,k.Frame)) && k.Frame is >=-5184000 and <=10368000 &&
                Easings.Contains(k.Ease) && k.X1 is >=0 and <=1 && k.X2 is >=0 and <=1 &&
                k.Y1 is >=-2 and <=3 && k.Y2 is >=-2 and <=3,"Invalid or duplicated keyframe.");
        }
        Require(c.Keys.Count(k=>k.Property=="gain")<=40,"Use up to 40 volume keys on one clip.");
        foreach(var item in c.Effects)Check(c,item.Key,item.Value);
    }
    public static double Base(Clip c,string prop)=>prop switch {
        "x"=>c.X,"y"=>c.Y,"zoom"=>c.Zoom,"opacity"=>c.Opacity,"gain"=>c.Gain,
        "saturation"=>c.Saturation,"brightness"=>c.Brightness,_=>c.Effects.GetValueOrDefault(prop,Spec(prop).Default)};
    public static void Set(Clip c,string prop,double value)
    {
        Check(c,prop,value);
        switch(prop)
        {
            case "x":c.X=value;break;case "y":c.Y=value;break;case "zoom":c.Zoom=value;break;
            case "opacity":c.Opacity=value;break;case "gain":c.Gain=value;break;
            case "brightness":c.Brightness=value;break;case "saturation":c.Saturation=value;break;
            default:
                var copy=new Dictionary<string,double>(c.Effects);
                if(value==Spec(prop).Default)copy.Remove(prop);else copy[prop]=value;
                c.Effects=copy;
                break;
        }
    }
    public static void Preset(Clip c,string name)
    {
        Require(Presets.Contains(name)&&!c.Track.StartsWith('A'),"Choose a visual preset.");
        foreach(var key in Parameters[5..20])Set(c,key.Name,key.Default);
        switch(name)
        {
            case "noir":Set(c,"contrast",1.32);c.Saturation=0;Set(c,"grain",.22);Set(c,"vignette",.48);break;
            case "sunset":Set(c,"warmth",.47);c.Saturation=1.23;Set(c,"glow",.2);Set(c,"vignette",.3);break;
            case "dream":Set(c,"glow",.57);Set(c,"blur",1.8);Set(c,"contrast",.89);c.Saturation=.84;break;
            case "retro":Set(c,"sepia",.62);Set(c,"grain",.36);Set(c,"vignette",.5);Set(c,"contrast",1.14);break;
            case "punch":Set(c,"contrast",1.23);Set(c,"sharpen",.6);c.Saturation=1.24;break;
            case "negative":Set(c,"invert",1);break;
            case "frost":Set(c,"warmth",-.51);Set(c,"contrast",1.15);c.Saturation=.78;break;
        }
    }
    public static void Put(Clip c,KeyPoint key)
    {
        Check(c,key.Property,key.Value);
        Require(key.Frame>=0 && key.Frame<c.Length,"Keyframe must be within the clip, starting at local frame 0.");
        c.Keys=c.Keys.Where(x=>x.Frame!=key.Frame||x.Property!=key.Property).Append(key).OrderBy(k=>k.Frame).ToArray();
    }
    public static void Clear(Clip c,string? prop=null,int? frame=null)
    {
        if(prop!=null)Spec(prop);
        c.Keys=c.Keys.Where(k=>(prop!=null&&k.Property!=prop)||(frame!=null&&frame!=k.Frame)).ToArray();
    }
    public static double Curve(string easing,double t,KeyPoint? key=null)
    {
        t=Math.Clamp(t,0,1);
        if(t<=0||t>=1)return t;
        if(easing=="bezier")
        {
            static double Axis(double u,double a,double b)=>3*u*(1-u)*((1-u)*a+u*b)+u*u*u;
            double lo=0,hi=1;
            for(int i=0;i<18;i++){
                double u=(lo+hi)/2;
                if(Axis(u,key?.X1??.25,key?.X2??.25)<t)lo=u;else hi=u;
            }
            return Axis((lo+hi)/2,key?.Y1??.1,key?.Y2??1);
        }
        return easing switch {"hold"=>0,"easeIn"=>t*t*t,"easeOut"=>1-(1-t)*(1-t)*(1-t),
            "smooth"=>t*t*(3-2*t),_=>t};
    }
    public static double At(Clip c,string prop,double frame)
    {
        KeyPoint? a=null,b=null;
        foreach(var k in c.Keys)
        {
            if(k.Property!=prop)continue;
            if(k.Frame<=frame && (a==null||k.Frame>a.Frame))a=k;
            else if(k.Frame>frame&&(b==null||k.Frame<b.Frame))b=k;
        }
        if(a==null)return b?.Value??Base(c,prop);
        if(b==null)return a.Value;
        double v=a.Value+(b.Value-a.Value)*Curve(a.Ease,(frame-a.Frame)/(b.Frame-a.Frame),a);
        var spec=Spec(prop);return Math.Clamp(v,spec.Min,spec.Max);
    }
    public static void Join(Clip c,string style,int frames,string easing)
    {
        Require(Transitions.Contains(style)&&Easings.Contains(easing)&&frames is >=1 and <=300,"Invalid transition or duration.");
        c.Transition=style;c.TransitionFrames=frames;c.TransitionEase=easing;
    }
    // Evaluate volume at 10 ms intervals. Split power curves and Bézier curves
    // into short linear spans to keep the audio filter deterministic after seeks.
    public static string Volume(Clip c,int offset,int fps)
    {
        var keys=c.Keys.Where(k=>k.Property=="gain").OrderBy(k=>k.Frame).ToArray();
        if(keys.Length==0)return "volume="+Num(c.Gain);
        List<(double f,double v,bool hold)> points=[];
        for(int i=0;i<keys.Length;i++){
            var k=keys[i];
            points.Add((k.Frame,k.Value,k.Ease=="hold"));
            if(i==keys.Length-1||k.Ease is "linear" or "hold")continue;
            for(int j=1;j<8;j++){
                double f=k.Frame+(keys[i+1].Frame-k.Frame)*j/8d;
                points.Add((f,At(c,"gain",f),false));
            }
        }
        string fvar=$"(t*{fps}+{offset})";
        string Tree(int lo,int hi)
        {
            if(hi==lo){
                var a=points[lo];
                if(a.hold||lo==points.Count-1)return Num(a.v);
                var b=points[lo+1];
                return $"{Num(a.v)}+({Num(b.v-a.v)})*clip(({fvar}-({Num(a.f)}))/{Num(b.f-a.f)},0,1)";
            }
            int mid=(lo+hi+1)/2;
            return $"if(lt({fvar},{Num(points[mid].f)}),{Tree(lo,mid-1)},{Tree(mid,hi)})";
        }
        return "asetnsamples=n=480:p=0,volume='"+Tree(0,points.Count-1)+"':eval=frame";
    }
}
