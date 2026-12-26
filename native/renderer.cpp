// SPDX-License-Identifier: MPL-2.0
#define NOMINMAX
#include <windows.h>
#include <d3d11.h>
#include <wrl/client.h>
#include <cstring>
#include <mutex>
#include <memory>
#include <utility>
#include <new>
#include "composite.h"

using Microsoft::WRL::ComPtr;
#define API extern "C" __declspec(dllexport)
#define CHECK(call) do { const HRESULT hr_=(call); if(FAILED(hr_)) return hr_; } while(false)

namespace {
// Each compositor owns its textures. Only submission to the immediate context
// is serialized. CPU decoding, effects and playback can proceed concurrently.
std::mutex submit;
ComPtr<ID3D11Device> device;
ComPtr<ID3D11DeviceContext> context;
ComPtr<ID3D11ComputeShader> shader;
ComPtr<ID3D11Buffer> constants;
constexpr UINT parameterBytes=36*sizeof(float);
struct Input {
    ComPtr<ID3D11Texture2D> texture;
    ComPtr<ID3D11ShaderResourceView> view;
    UINT width=0,height=0;
    HRESULT upload(const void* pixels,UINT w,UINT h) {
        if(!pixels||!w||!h||w>8192||h>8192)return E_INVALIDARG;
        if(w!=width||h!=height||!view) {
            view.Reset();texture.Reset();
            D3D11_TEXTURE2D_DESC d{};
            d.Width=w;d.Height=h;d.MipLevels=d.ArraySize=d.SampleDesc.Count=1;
            d.Format=DXGI_FORMAT_R8G8B8A8_UNORM;
            d.BindFlags=D3D11_BIND_SHADER_RESOURCE;
            CHECK(device->CreateTexture2D(&d,nullptr,&texture));
            CHECK(device->CreateShaderResourceView(texture.Get(),nullptr,&view));
            width=w;height=h;
        }
        context->UpdateSubresource(texture.Get(),0,nullptr,pixels,w*4,0);
        return S_OK;
    }
};
struct Canvas {
    Input inputs[2],spare;
    ComPtr<ID3D11Texture2D> output,staging;
    ComPtr<ID3D11UnorderedAccessView> view;
    UINT width,height;
};
}

API HRESULT FrameInit(wchar_t* adapter,UINT capacity) {
    if(!adapter||capacity<128)return E_INVALIDARG;
    std::lock_guard lock(submit);
    if(!device) {
        D3D_FEATURE_LEVEL level=D3D_FEATURE_LEVEL_11_0;
        CHECK(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,0,&level,1,
            D3D11_SDK_VERSION,&device,nullptr,&context));
    }
    if(!shader)CHECK(device->CreateComputeShader(g_composite,sizeof(g_composite),nullptr,&shader));
    if(!constants) {
        D3D11_BUFFER_DESC b{};
        b.ByteWidth=parameterBytes;b.BindFlags=D3D11_BIND_CONSTANT_BUFFER;
        CHECK(device->CreateBuffer(&b,nullptr,&constants));
    }
    ComPtr<IDXGIDevice> dx;
    ComPtr<IDXGIAdapter> gpu;
    DXGI_ADAPTER_DESC desc{};
    CHECK(device.As(&dx));
    CHECK(dx->GetAdapter(&gpu));
    CHECK(gpu->GetDesc(&desc));
    wcscpy_s(adapter,capacity,desc.Description);
    return device->GetDeviceRemovedReason();
}

API HRESULT FrameCreate(UINT w,UINT h,Canvas** result) {
    if(!result||!device||!w||!h||w>4096||h>4096)return E_INVALIDARG;
    *result=nullptr;
    std::unique_ptr<Canvas> c(new(std::nothrow) Canvas{});
    if(!c)return E_OUTOFMEMORY;
    c->width=w;c->height=h;
    D3D11_TEXTURE2D_DESC d{};
    d.Width=w;d.Height=h;d.MipLevels=d.ArraySize=d.SampleDesc.Count=1;
    d.Format=DXGI_FORMAT_R32_UINT;d.BindFlags=D3D11_BIND_UNORDERED_ACCESS;
    CHECK(device->CreateTexture2D(&d,nullptr,&c->output));
    CHECK(device->CreateUnorderedAccessView(c->output.Get(),nullptr,&c->view));
    d.Usage=D3D11_USAGE_STAGING;d.BindFlags=0;d.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
    CHECK(device->CreateTexture2D(&d,nullptr,&c->staging));
    *result=c.release();
    return S_OK;
}

API void FrameDestroy(Canvas* c) { delete c; }

API HRESULT FrameDraw(Canvas* c,const void* pixels,UINT w,UINT h,
    const void* prev,UINT pw,UINT ph,const float* params,UINT first) {
    if(!c||!params||params[0]!=c->width||params[1]!=c->height)return E_INVALIDARG;
    std::lock_guard lock(submit);
    // A source and a full-canvas title commonly alternate on every frame.
    // Keep one spare upload texture up to 16 MiB to avoid recreating both.
    auto& input=c->inputs[0];
    if((input.width!=w||input.height!=h)&&input.width*input.height<=4194304u)
        std::swap(input,c->spare);
    CHECK(input.upload(pixels,w,h));
    if(prev)CHECK(c->inputs[1].upload(prev,pw,ph));
    if(first) {
        constexpr UINT black[]={0xff000000,0,0,0};
        context->ClearUnorderedAccessViewUint(c->view.Get(),black);
    }
    context->UpdateSubresource(constants.Get(),0,nullptr,params,0,0);
    ID3D11ShaderResourceView* views[]={c->inputs[0].view.Get(),prev?c->inputs[1].view.Get():nullptr};
    context->CSSetShader(shader.Get(),nullptr,0);
    context->CSSetConstantBuffers(0,1,constants.GetAddressOf());
    context->CSSetShaderResources(0,2,views);
    context->CSSetUnorderedAccessViews(0,1,c->view.GetAddressOf(),nullptr);
    context->Dispatch((c->width+15)/16,(c->height+15)/16,1);
    ID3D11ShaderResourceView* empty[]={nullptr,nullptr};
    ID3D11UnorderedAccessView* none=nullptr;
    context->CSSetShaderResources(0,2,empty);
    context->CSSetUnorderedAccessViews(0,1,&none,nullptr);
    return S_OK;
}

API HRESULT FrameRead(Canvas* c,void* output,UINT bytes) {
    if(!c||!output||bytes!=c->width*c->height*4)return E_INVALIDARG;
    std::lock_guard lock(submit);
    context->CopyResource(c->staging.Get(),c->output.Get());
    D3D11_MAPPED_SUBRESOURCE mapped{};
    CHECK(context->Map(c->staging.Get(),0,D3D11_MAP_READ,0,&mapped));
    for(UINT y=0;y<c->height;++y)
        std::memcpy(static_cast<BYTE*>(output)+y*c->width*4,
            static_cast<const BYTE*>(mapped.pData)+y*mapped.RowPitch,c->width*4);
    context->Unmap(c->staging.Get(),0);
    return device->GetDeviceRemovedReason();
}
