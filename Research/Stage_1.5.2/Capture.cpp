// Local module linked by the fixture. Never opens a display or another process's window.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <roapi.h>
#include <d3d11.h>
#include <windows.graphics.capture.interop.h>
#include <windows.graphics.directx.direct3d11.interop.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Graphics.Capture.h>
#include <winrt/Windows.Graphics.DirectX.Direct3D11.h>
#include <memory>
#include <string>
using namespace winrt;
namespace cap = winrt::Windows::Graphics::Capture;
namespace dx = winrt::Windows::Graphics::DirectX;
namespace d11 = dx::Direct3D11;

namespace {
struct Probe {
    HWND hwnd{};
    std::wstring tag;
    com_ptr<ID3D11Device> gpu;
    com_ptr<ID3D11DeviceContext> context;
    com_ptr<ID3D11Texture2D> pixel;
    cap::Direct3D11CaptureFramePool pool{nullptr};
    cap::GraphicsCaptureSession session{nullptr};

    void validate() const {
        DWORD pid{};
        if (!hwnd || GetWindowThreadProcessId(hwnd,&pid)!=GetCurrentThreadId() ||
            pid!=GetCurrentProcessId() || tag.rfind(L"Drift15-",0)!=0 ||
            GetPropW(hwnd,tag.c_str())!=reinterpret_cast<HANDLE>(1))
            throw hresult_access_denied();
    }
    void open(HWND h,PCWSTR key){
        hwnd=h;tag=key;validate();
        if(!cap::GraphicsCaptureSession::IsSupported()) throw hresult_not_implemented();
        check_hresult(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,
            D3D11_CREATE_DEVICE_BGRA_SUPPORT,nullptr,0,D3D11_SDK_VERSION,gpu.put(),nullptr,context.put()));
        auto adapter=gpu.as<IDXGIDevice>();
        com_ptr<::IInspectable> inspect;
        check_hresult(CreateDirect3D11DeviceFromDXGIDevice(adapter.get(),inspect.put()));
        auto device=inspect.as<d11::IDirect3DDevice>();
        D3D11_TEXTURE2D_DESC desc{};
        desc.Width=4;desc.Height=desc.MipLevels=desc.ArraySize=desc.SampleDesc.Count=1;
        desc.Format=DXGI_FORMAT_B8G8R8A8_UNORM;
        desc.Usage=D3D11_USAGE_STAGING;
        desc.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
        check_hresult(gpu->CreateTexture2D(&desc,nullptr,pixel.put()));
        auto factory=get_activation_factory<cap::GraphicsCaptureItem,IGraphicsCaptureItemInterop>();
        cap::GraphicsCaptureItem item{nullptr};
        validate();
        check_hresult(factory->CreateForWindow(h,guid_of<cap::GraphicsCaptureItem>(),put_abi(item)));
        auto size=item.Size();
        if(!((size.Width==880&&size.Height==606)||(size.Width==430&&size.Height==315)))throw hresult_invalid_argument();
        pool=cap::Direct3D11CaptureFramePool::CreateFreeThreaded(device,dx::DirectXPixelFormat::B8G8R8A8UIntNormalized,2,size);
        session=pool.CreateCaptureSession(item);
        session.IsCursorCaptureEnabled(false);
        session.StartCapture();
    }
    int sample(INT64* stamp, const POINT* pts, int n){
        validate();
        auto frame=pool.TryGetNextFrame();
        if(!frame)return 0;
        auto size=frame.ContentSize();
        *stamp=frame.SystemRelativeTime().count();
        if(!((size.Width==880&&size.Height==606)||(size.Width==430&&size.Height==315)))return E_INVALIDARG;
        auto access=frame.Surface().as<::Windows::Graphics::DirectX::Direct3D11::IDirect3DDxgiInterfaceAccess>();
        com_ptr<ID3D11Texture2D> tex;
        check_hresult(access->GetInterface(__uuidof(ID3D11Texture2D),tex.put_void()));
        for(int i=0;i<n;++i){
            auto p=pts[i];
            if(p.x<0||p.x>=size.Width||p.y<0||p.y>=size.Height)return E_INVALIDARG;
            UINT x=p.x,y=p.y;
            D3D11_BOX box{x,y,0,x+1,y+1,1};
        context->CopySubresourceRegion(pixel.get(),0,i,0,0,tex.get(),0,&box); }
        D3D11_MAPPED_SUBRESOURCE read{};
        check_hresult(context->Map(pixel.get(),0,D3D11_MAP_READ,0,&read));
        int result=0;for(int i=0;i<n;++i){ const BYTE* c=static_cast<const BYTE*>(read.pData)+4*i;
        auto match=[&](int r,int g,int b){
            return abs(c[2]-r)<=5&&abs(c[1]-g)<=5&&abs(c[0]-b)<=5;
        };
        const int color=match(27,132,209)?1:match(23,180,91)?2:match(185,38,220)?3:match(223,123,17)?5:4; result|=color<<(4*i); }
        context->Unmap(pixel.get(),0);
        return result;
    }
    ~Probe() noexcept {
        try {if(session)session.Close();}catch(...){}
        try {if(pool)pool.Close();}catch(...){}
    }
};
Probe* current{};
}
extern "C" __declspec(dllexport) int OpenProbe(HWND hwnd,PCWSTR key) noexcept {
    if(current||!key)return E_INVALIDARG;
    HRESULT initialized=RoInitialize(RO_INIT_SINGLETHREADED);
    if(FAILED(initialized))return initialized;
    try{
        auto p=std::make_unique<Probe>();p->open(hwnd,key);current=p.release();return 0;
    }catch(...){auto hr=to_hresult();RoUninitialize();return hr;}
}
extern "C" __declspec(dllexport) int ReadProbe(INT64* stamp, const POINT* pts, int n) noexcept {
    if(!current||!stamp||!pts||n<1||n>4)return E_INVALIDARG;
    try{return current->sample(stamp,pts,n);}catch(...){return to_hresult();}
}
extern "C" __declspec(dllexport) void CloseProbe() noexcept {
    if(current){delete current;current=nullptr;RoUninitialize();}
}
