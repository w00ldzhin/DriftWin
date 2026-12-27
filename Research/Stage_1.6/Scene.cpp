// One GPU device, two retained surfaces. Never open a monitor or an untagged window.
#define NOMINMAX
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <roapi.h>
#include <d3d11.h>
#include <dcomp.h>
#include <windows.graphics.capture.interop.h>
#include <windows.graphics.directx.direct3d11.interop.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Graphics.Capture.h>
#include <winrt/Windows.Graphics.DirectX.Direct3D11.h>
#include <array>
#include <memory>
#include <string>
using namespace winrt;
namespace cap=winrt::Windows::Graphics::Capture;
namespace dx=winrt::Windows::Graphics::DirectX;
namespace d11=dx::Direct3D11;
namespace {
struct Slot {
    HWND hwnd{};
    DWORD pid{};
    cap::Direct3D11CaptureFramePool pool{nullptr};
    cap::GraphicsCaptureSession session{nullptr};
    com_ptr<IDCompositionVisual> visual;
    com_ptr<IDCompositionSurface> surface;
    bool ready{};
    ~Slot() noexcept {
        try{if(session)session.Close();}catch(...){}
        try{if(pool)pool.Close();}catch(...){}
    }
};
struct Scene {
    HWND host{};
    DWORD thread{};
    std::wstring tag;
    com_ptr<ID3D11Device> gpu;
    com_ptr<ID3D11DeviceContext> ctx;
    com_ptr<IDCompositionDevice> dev;
    com_ptr<IDCompositionTarget> tree;
    com_ptr<IDCompositionVisual> root;
    d11::IDirect3DDevice device{nullptr};
    std::array<std::unique_ptr<Slot>,2> slots;
    void verify(HWND h,DWORD expected){
        DWORD pid{};
        if(!h||!expected||thread!=GetCurrentThreadId()||tag.rfind(L"Drift15-",0)!=0||
            !GetWindowThreadProcessId(h,&pid)||pid!=expected||GetPropW(h,tag.c_str())!=HANDLE(1))
            throw hresult_access_denied();
    }
    void init(HWND h,PCWSTR key){
        host=h;tag=key;thread=GetCurrentThreadId();verify(h,GetCurrentProcessId());
        check_hresult(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,
            nullptr,0,D3D11_SDK_VERSION,gpu.put(),nullptr,ctx.put()));
        auto adapter=gpu.as<IDXGIDevice>();
        check_hresult(DCompositionCreateDevice(adapter.get(),__uuidof(IDCompositionDevice),dev.put_void()));
        check_hresult(dev->CreateTargetForHwnd(host,TRUE,tree.put()));
        check_hresult(dev->CreateVisual(root.put()));check_hresult(tree->SetRoot(root.get()));
        com_ptr<::IInspectable> u;check_hresult(CreateDirect3D11DeviceFromDXGIDevice(adapter.get(),u.put()));
        device=u.as<d11::IDirect3DDevice>();
    }
    void bind(unsigned i,HWND h,DWORD pid,int kind){
        verify(host,GetCurrentProcessId());
        auto& old=slots.at(i);
        if(old){
            check_hresult(root->RemoveVisual(old->visual.get()));check_hresult(dev->Commit());
            old.reset();
        }
        if(!h)return;
        verify(h,pid);
        auto p=std::make_unique<Slot>();p->hwnd=h;p->pid=pid;
        if(kind!=4){
            auto interop=get_activation_factory<cap::GraphicsCaptureItem,IGraphicsCaptureItemInterop>();
            cap::GraphicsCaptureItem item{nullptr};
            verify(h,pid);
            check_hresult(interop->CreateForWindow(h,guid_of<cap::GraphicsCaptureItem>(),put_abi(item)));
            auto size=item.Size();if(size.Width!=360||size.Height!=196)throw hresult_invalid_argument();
            p->pool=cap::Direct3D11CaptureFramePool::CreateFreeThreaded(device,dx::DirectXPixelFormat::B8G8R8A8UIntNormalized,2,size);
            p->session=p->pool.CreateCaptureSession(item);
            p->session.IsCursorCaptureEnabled(false);
            if(kind==5){
                wchar_t name[160]{};
                DWORD size{};
                if(!GetUserObjectInformationW(GetThreadDesktop(thread),UOI_NAME,name,sizeof(name),&size)
                    || wcsncmp(name,L"Drift16Test-",12)!=0)throw hresult_access_denied();
                p->session.IncludeSecondaryWindows(true);
                if(!p->session.IncludeSecondaryWindows())throw hresult_not_implemented();
            }
            p->session.StartCapture();
        }
        check_hresult(dev->CreateVisual(p->visual.put()));
        check_hresult(dev->CreateSurface(360,196,DXGI_FORMAT_B8G8R8A8_UNORM,DXGI_ALPHA_MODE_PREMULTIPLIED,p->surface.put()));
        auto below=i==1&&slots[0]?slots[0]->visual.get():nullptr;
        check_hresult(root->AddVisual(p->visual.get(),TRUE,below));old=std::move(p);
    }
    int update(unsigned i,int x,int y,int width,UINT fill,INT64* stamp){
        auto& ptr=slots.at(i);
        if(!ptr||width<1||width>1440)throw hresult_invalid_argument();
        auto& p=*ptr;verify(host,GetCurrentProcessId());verify(p.hwnd,p.pid);
        float z=width/360.0f;
        D2D_MATRIX_3X2_F matrix{z,0,0,z,float(x),float(y)};
        check_hresult(p.visual->SetTransform(matrix));
        cap::Direct3D11CaptureFrame frame{nullptr};
        com_ptr<ID3D11Texture2D> src;
        if(p.pool){
            frame=p.pool.TryGetNextFrame();
            if(!frame)return p.ready?1:2;
            auto size=frame.ContentSize();
            if(size.Width!=360||size.Height!=196)throw hresult_invalid_argument();
            *stamp=frame.SystemRelativeTime().count();
            auto access=frame.Surface().as<::Windows::Graphics::DirectX::Direct3D11::IDirect3DDxgiInterfaceAccess>();
            check_hresult(access->GetInterface(__uuidof(ID3D11Texture2D),src.put_void()));
        }
        POINT offset{};
        com_ptr<IDXGISurface> dest;
        check_hresult(p.surface->BeginDraw(nullptr,__uuidof(IDXGISurface),dest.put_void(),&offset));
        auto tex=dest.as<ID3D11Texture2D>();
        UINT a=offset.x,b=offset.y;
        if(src){
            D3D11_BOX box{0,0,0,360,196,1};
            ctx->CopySubresourceRegion(tex.get(),0,a,b,0,src.get(),0,&box);
        }else{
            auto pixels=std::make_unique<std::array<UINT,360*196>>();pixels->fill(fill);
            D3D11_BOX box{a,b,0,a+360,b+196,1};
            ctx->UpdateSubresource(tex.get(),0,&box,pixels->data(),360*4,0);
        }
        check_hresult(p.surface->EndDraw());
        if(!p.ready){check_hresult(p.visual->SetContent(p.surface.get()));p.ready=true;}
        return 0;
    }
};
using Handle=Scene*;
}
extern "C" __declspec(dllexport) int SceneOpen(HWND h,PCWSTR key,Handle* out) noexcept{
    *out=nullptr;auto hr=RoInitialize(RO_INIT_SINGLETHREADED);if(FAILED(hr))return hr;
    try{auto p=std::make_unique<Scene>();p->init(h,key);*out=p.release();return 0;}
    catch(...){auto err=to_hresult();RoUninitialize();return err;}
}
extern "C" __declspec(dllexport) int SceneBind(Handle h,unsigned slot,HWND src,DWORD pid,int kind) noexcept{
    try{h->bind(slot,src,pid,kind);return 0;}catch(...){return to_hresult();}
}
extern "C" __declspec(dllexport) int SceneDraw(Handle h,unsigned slot,int x,int y,int width,UINT fill,INT64* stamp) noexcept{
    try{*stamp=0;return h->update(slot,x,y,width,fill,stamp);}catch(...){return to_hresult();}
}
extern "C" __declspec(dllexport) int SceneCommit(Handle h) noexcept{return h->dev->Commit();}
extern "C" __declspec(dllexport) void SceneClose(Handle h) noexcept{if(h){delete h;RoUninitialize();}}
