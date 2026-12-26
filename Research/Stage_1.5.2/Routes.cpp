// DirectComposition contract probe. Only attach to tagged test windows.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <d3d11.h>
#include <dcomp.h>
#include <wrl/client.h>
#include <array>
#include <memory>
#include <cwchar>
using Microsoft::WRL::ComPtr;
namespace {
struct Route {
    ComPtr<IDCompositionDevice> dev;
    ComPtr<IDCompositionTarget> target;
    ComPtr<IDCompositionVisual> parent,leaf;
    HWND receiver{};
    bool drag{},wheel{},split{};
    HRESULT flush(){
        HRESULT hr=dev->Commit();
        return FAILED(hr)?hr:dev->WaitForCommitCompletion();
    }
    HRESULT close(){
        if(!target)return S_FALSE;
        HRESULT a=S_OK,b=S_OK;
        if(wheel)b=DCompositionAttachMouseWheelToHwnd(split?parent.Get():leaf.Get(),receiver,FALSE);
        if(drag)a=DCompositionAttachMouseDragToHwnd(leaf.Get(),receiver,FALSE);
        HRESULT c=target->SetRoot(nullptr),d=flush();
        target.Reset();
        return FAILED(a)?a:FAILED(b)?b:FAILED(c)?c:d;
    }
    ~Route(){close();}
};
bool check(HWND h,DWORD pid,PCWSTR key){
    DWORD current{};
    return GetWindowThreadProcessId(h,&current)&&current==pid&&GetPropW(h,key)==HANDLE(1);
}
}
// mode 1 drag, 2 wheel, 3 drag+wheel, 4 wheel+drag, 5 parent wheel, 0 image only.
extern "C" __declspec(dllexport) HRESULT BindRoute(HWND host,HWND receiver,HWND mirror,
    DWORD pid,PCWSTR key,int mode,int width,HRESULT* status,Route** result) noexcept {
    if(!key||wcsncmp(key,L"Drift15-",8)||!status||!result||
       GetWindowThreadProcessId(host,nullptr)!=GetCurrentThreadId()||
       !check(host,GetCurrentProcessId(),key)||!check(receiver,pid,key)||
       (mirror&&!check(mirror,pid,key))||width<90||width>720)return E_ACCESSDENIED;
    *result=nullptr;
    try {
        auto s=std::make_unique<Route>();
        s->receiver=receiver;s->split=mode==5;
        ComPtr<ID3D11Device> gpu;
        ComPtr<IDXGIDevice> dx;
        ComPtr<ID3D11DeviceContext> context;
#define STEP(expr) do { HRESULT hr_=(expr); if(FAILED(hr_))return hr_; } while(false)
        STEP(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,
            nullptr,0,D3D11_SDK_VERSION,&gpu,nullptr,&context));
        STEP(gpu.As(&dx));
        STEP(DCompositionCreateDevice(dx.Get(),IID_PPV_ARGS(&s->dev)));
        STEP(s->dev->CreateTargetForHwnd(host,TRUE,&s->target));
        STEP(s->dev->CreateVisual(&s->parent));
        STEP(s->dev->CreateVisual(&s->leaf));
        STEP(s->target->SetRoot(s->parent.Get()));
        STEP(s->parent->AddVisual(s->leaf.Get(),TRUE,nullptr));
        ComPtr<IUnknown> image;
        if(mirror){
            status[0]=s->dev->CreateSurfaceFromHwnd(mirror,&image);
            STEP(status[0]);
        }else{
            ComPtr<IDCompositionSurface> surface;
            STEP(s->dev->CreateSurface(360,196,DXGI_FORMAT_B8G8R8A8_UNORM,DXGI_ALPHA_MODE_PREMULTIPLIED,&surface));
            ComPtr<IDXGISurface> dxSurface;
            POINT offset{};
            STEP(surface->BeginDraw(nullptr,IID_PPV_ARGS(&dxSurface),&offset));
            ComPtr<ID3D11Texture2D> texture;
            STEP(dxSurface.As(&texture));
            auto pixels=std::make_unique<std::array<UINT,360*196>>();
            for(int i=0;i<360*196;i++)(*pixels)[i]=(i%360<180)?0xff1b84d1:0xff17b45b;
            UINT x=offset.x,y=offset.y;
            D3D11_BOX box{x,y,0,x+360,y+196,1};
            context->UpdateSubresource(texture.Get(),0,&box,pixels->data(),360*4,0);
            STEP(surface->EndDraw());STEP(surface.As(&image));status[0]=S_OK;
        }
        STEP(s->leaf->SetContent(image.Get()));
        float z=width/360.0f;
        D2D_MATRIX_3X2_F matrix{z,0,0,z,24,30};
        STEP(s->leaf->SetTransform(matrix));
        auto drag=[&](){status[1]=DCompositionAttachMouseDragToHwnd(s->leaf.Get(),receiver,TRUE);s->drag=SUCCEEDED(status[1]);};
        auto wheel=[&](){status[2]=DCompositionAttachMouseWheelToHwnd(s->split?s->parent.Get():s->leaf.Get(),receiver,TRUE);s->wheel=SUCCEEDED(status[2]);};
        if(mode==4)wheel();
        if(mode==1||mode>=3)drag();
        if(mode==2||mode==3||mode==5)wheel();
        status[3]=s->flush();STEP(status[3]);
        *result=s.release();
        return S_OK;
    }catch(...){return E_FAIL;}
}
extern "C" __declspec(dllexport) HRESULT DropRoute(Route* ptr) noexcept{
    if(!ptr)return S_FALSE;
    HRESULT hr=ptr->close();delete ptr;return hr;
}
