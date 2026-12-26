// SPDX-License-Identifier: MPL-2.0
using System.Runtime.InteropServices;
using OpenCvSharp;
namespace Frame;

// The native ABI takes tightly packed BGRA8 surfaces and the shader's 36 floats.
// Load only the sidecar shipped next to FRAME. All native work is synchronous.
sealed unsafe class NativeRenderer : IDisposable
{
    const string Library="FrameRender.dll";
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory|DllImportSearchPath.System32)]
    [DllImport(Library)] static extern int FrameInit(char* adapter,int capacity);
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory|DllImportSearchPath.System32)]
    [DllImport(Library)] static extern int FrameCreate(int width,int height,out nint canvas);
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory|DllImportSearchPath.System32)]
    [DllImport(Library)] static extern void FrameDestroy(nint canvas);
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory|DllImportSearchPath.System32)]
    [DllImport(Library)] static extern int FrameDraw(nint canvas,nint pixels,int w,int h,nint previous,int pw,int ph,float* parameters,int first);
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory|DllImportSearchPath.System32)]
    [DllImport(Library)] static extern int FrameRead(nint canvas,nint output,int size);
    static readonly Lazy<string?> adapter=new(Probe);
    static string? Probe()
    {
        try{
            char* name=stackalloc char[128];
            Check(FrameInit(name,128));
            return new string(name);
        }
        catch(Exception ex)when(IsNativeError(ex)){Disable(ex);return null;}
    }
    public static string? Adapter=>adapter.Value;
    public static volatile string? Error;
    public static bool Available=>Adapter!=null&&Error==null;
    public static bool IsNativeError(Exception ex)=>ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException or ExternalException;
    public static void Disable(Exception ex)=>Error=ex is ExternalException?ex.Message:"FrameRender.dll unavailable or incompatible.";
    static void Check(int result)
    {
        if(result<0)throw new ExternalException($"Direct3D 11 failed (0x{result:X8}). Using CPU.",result);
    }
    nint canvas;
    readonly int width,height;
    readonly float[] parameters=new float[36];
    public NativeRenderer(int w,int h)
    {
        width=w;height=h;
        Check(FrameCreate(w,h,out canvas));
    }
    public void Dispose()
    {
        if(canvas!=0){FrameDestroy(canvas);canvas=0;}
    }
    public readonly record struct Layer(Mat Image, double XX,double XY,double X0,double YX,double YY,double Y0,
        float Alpha, float Bright,float Contrast,float Saturation,float Warmth,float Sepia,float Invert,float Vignette)
    {
        public void Pack(Span<float> d)
        {
            var m=Image;
            Format.Require(m.Type()==MatType.CV_8UC4&&m.Step()==m.Width*4,"Expected packed BGRA.");
            d[0]=(float)XX;d[1]=(float)XY;d[2]=(float)X0;d[3]=Alpha;
            d[4]=(float)YX;d[5]=(float)YY;d[6]=(float)Y0;
            d[8]=Bright;d[9]=Contrast;d[10]=Saturation;d[11]=Warmth;
            d[12]=Sepia;d[13]=Invert;d[14]=Vignette;
        }
    }
    public void Draw(Layer src,Layer? prev,int kind,float progress,bool first)
    {
        parameters[0]=width;parameters[1]=height;parameters[2]=kind;parameters[3]=progress;
        src.Pack(parameters.AsSpan(4));
        if(prev.HasValue)prev.Value.Pack(parameters.AsSpan(20));
        else parameters[23]=0;
        var a=src.Image;var b=prev?.Image;
        fixed(float* data=parameters)
            Check(FrameDraw(canvas,a.Data,a.Width,a.Height,b?.Data??0,b?.Width??0,b?.Height??0,data,first?1:0));
        GC.KeepAlive(a);GC.KeepAlive(b);
    }
    public void Read(Mat output)
    {
        Format.Require(output.Width==width&&output.Height==height&&output.Step()==width*4,"Invalid output buffer.");
        Check(FrameRead(canvas,output.Data,width*height*4));
        GC.KeepAlive(output);
    }
}
