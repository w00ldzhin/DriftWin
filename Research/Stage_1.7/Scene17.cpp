// Reuse the reviewed GPU path in the worker. This module is never loaded into a source app.
#include "../Stage_1.6/Scene.cpp"
#include <dwmapi.h>

// This is a desktop-wide timing statistic, never an HWND presentation receipt.
extern "C" __declspec(dllexport) int GlobalTiming(INT64* displayed, INT64* blank) noexcept {
    DWM_TIMING_INFO info{};
    info.cbSize=sizeof(info);
    auto hr=DwmGetCompositionTimingInfo(nullptr,&info);
    *displayed=info.qpcFrameDisplayed;*blank=info.qpcVBlank;
    return hr;
}

struct Badge {
    com_ptr<IDCompositionSurface> content;
    com_ptr<IDCompositionVisual> visual;
};
extern "C" __declspec(dllexport) int SceneLabel(Handle h,Badge** holder,int id) noexcept {
    if(!holder||id<1||id>65535)return E_INVALIDARG;
    try{
        h->verify(h->host,GetCurrentProcessId());
        if(!*holder){
            auto b=std::make_unique<Badge>();
            check_hresult(h->dev->CreateVisual(b->visual.put()));
            check_hresult(h->dev->CreateSurface(24,24,DXGI_FORMAT_B8G8R8A8_UNORM,DXGI_ALPHA_MODE_PREMULTIPLIED,b->content.put()));
            check_hresult(b->visual->SetContent(b->content.get()));
            check_hresult(h->root->AddVisual(b->visual.get(),FALSE,nullptr));
            *holder=b.release();
        }
        auto& badge=**holder;
        POINT offset{};
        com_ptr<IDXGISurface> dest;
        check_hresult(badge.content->BeginDraw(nullptr,__uuidof(IDXGISurface),dest.put_void(),&offset));
        auto texture=dest.as<ID3D11Texture2D>();
        UINT x=offset.x,y=offset.y;
        D3D11_BOX box{x,y,0,x+24,y+24,1};
        std::array<UINT,24*24> pixels;
        pixels.fill(0xff750000u|UINT(id));
        h->ctx->UpdateSubresource(texture.get(),0,&box,pixels.data(),24*4,0);
        return badge.content->EndDraw();
    }catch(...){return to_hresult();}
}
extern "C" __declspec(dllexport) void BadgeClose(Badge* b) noexcept {delete b;}

extern "C" __declspec(dllexport) int SceneFence(Handle h) noexcept {
    return h->dev->WaitForCommitCompletion();
}
// Keep a retained texture when only the camera has changed.
extern "C" __declspec(dllexport) int ScenePan(Handle h,unsigned i,int x,int y,int width) noexcept {
    try {
        h->verify(h->host,GetCurrentProcessId());
        auto &p=h->slots.at(i);
        if(!p||!p->ready||width<90||width>720)throw hresult_invalid_argument();
        h->verify(p->hwnd,p->pid);
        float z=width/360.f;
        D2D_MATRIX_3X2_F m{z,0,0,z,float(x),float(y)};
        return p->visual->SetTransform(m);
    }catch(...){return to_hresult();}
}
