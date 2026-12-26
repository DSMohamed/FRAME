// SPDX-License-Identifier: MPL-2.0
// One dispatch per visible layer. Texture bytes and the packed output are BGRA.
// Source pixels are sampled at integer centers with transparent borders.
struct Layer {
    float4 rowX;    // inverse transform, opacity
    float4 rowY;
    float4 grade;   // brightness, contrast, saturation, warmth
    float4 tint;    // sepia, invert, vignette
};
cbuffer Params : register(b0) {
    float4 scene;   // width, height, transition kind, progress
    Layer incoming;
    Layer outgoing;
};
Texture2D<float4> current : register(t0);
Texture2D<float4> previous : register(t1);
RWTexture2D<uint> canvas : register(u0);

float4 sampleLayer(Texture2D<float4> image, Layer layer, float2 pixel, float2 uv) {
    float3 q=float3(pixel,1);
    float2 p=float2(dot(q,layer.rowX.xyz),dot(q,layer.rowY.xyz));
    // Match the 5-bit interpolation table used by the CPU warp.
    p=floor(p*32+.5)/32;
    int2 i=int2(floor(p));
    float2 f=frac(p);
    float4 a=lerp(image.Load(int3(i,0)),image.Load(int3(i+int2(1,0),0)),f.x);
    float4 b=lerp(image.Load(int3(i+int2(0,1),0)),image.Load(int3(i+int2(1,1),0)),f.x);
    float4 c=floor(lerp(a,b,f.y)*255+.5);
    float3 rgb=c.bgr;
    float lum=dot(rgb,float3(.2126,.7152,.0722));
    rgb=lerp(lum.xxx,rgb,layer.grade.z)*layer.grade.y
        +layer.grade.x*255+127.5*(1-layer.grade.y)+layer.grade.w*48*float3(1,.21,-1);
    float tone=dot(rgb,float3(.299,.587,.114));
    rgb=lerp(rgb,tone*float3(1.13,.99,.78)+float3(9,4,0),layer.tint.x);
    float2 d=uv*2-1;
    rgb=lerp(rgb,255-rgb,layer.tint.y)*(1-layer.tint.z*saturate((dot(d,d)-.1)*.78));
    return float4(floor(clamp(rgb.bgr,0,255)+.5),c.a*(layer.rowX.w/255));
}
[numthreads(16,16,1)]
void composite(uint3 threadID : SV_DispatchThreadID) {
    uint2 p=threadID.xy;
    if(any(p>=uint2(scene.xy)))return;
    float2 uv=(float2(p)+.5)/scene.xy;
    int style=(int)scene.z;
    float t=scene.w, k=t, wash=0;
    float2 distanceToCenter=abs(uv-.5);
    switch(style) {
        case 1:case 10:k=uv.x>=1-t?1:0;break;
        case 2:case 11:k=uv.x<t?1:0;break;
        case 3:k=uv.y>=1-t?1:0;break;
        case 4:k=uv.y<t?1:0;break;
        case 5:k=dot(distanceToCenter,distanceToCenter)<t*t*.5?1:0;break;
        case 6:k=distanceToCenter.x+distanceToCenter.y<t?1:0;break;
        case 7:k=frac(uv.x*12)<t?1:0;break;
        case 8:case 9:k=t<.5?0:1;wash=1-abs(2*t-1);break;
    }
    float4 src=sampleLayer(current,incoming,p,float2(p)/scene.xy);
    float4 old=0;
    if(outgoing.rowX.w>0)old=sampleLayer(previous,outgoing,p,float2(p)/scene.xy);
    float a=src.a*k*(1-wash), b=old.a*(1-k)*(1-wash);
    uint packed=canvas[p];
    float3 under=float3(packed&255,(packed>>8)&255,(packed>>16)&255);
    float3 color=under*(1-a-b-wash)+src.rgb*a+old.rgb*b+(style==8?255*wash:0);
    uint3 result=uint3(clamp(color+.5,0,255));
    canvas[p]=result.x|(result.y<<8)|(result.z<<16)|0xff000000u;
}
