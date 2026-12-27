// Reuse the reviewed GPU path in the worker. This module is never loaded into a source app.
#include "../Stage_1.6/Scene.cpp"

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
