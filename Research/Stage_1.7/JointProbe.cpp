// Read only the five known test markers of one frame from the local, tagged host.
#include "../Stage_1.5.2/Capture.cpp"

extern "C" __declspec(dllexport) int ReadJoint(INT64* time,const POINT* pts,int* seen) noexcept {
    if(!current||!time||!pts||!seen)return E_INVALIDARG;
    *time=0;*seen=0;
    try {
        current->validate();
        auto frame=current->pool.TryGetNextFrame();
        if(!frame)return 0;
        const auto size=frame.ContentSize();
        if(size.Width!=880||size.Height!=606)return E_INVALIDARG;
        auto access=frame.Surface().as<::Windows::Graphics::DirectX::Direct3D11::IDirect3DDxgiInterfaceAccess>();
        com_ptr<ID3D11Texture2D> src;
        check_hresult(access->GetInterface(__uuidof(ID3D11Texture2D),src.put_void()));
        *time=frame.SystemRelativeTime().count();
        auto ctx=current->context.get();
        auto staging=current->pixel.get();
        // Same frame retained through both mappings. No second pool read.
        int colors=0;
        for(int row=0;row<2;row++){
            const int n=row?4:1;
            for(int j=0;j<n;j++){
                POINT p=row?pts[j]:POINT{12,12};
                if(p.x<0||p.y<0||p.x>=880||p.y>=606)p=POINT{12,12};
                UINT x=p.x,y=p.y;
                D3D11_BOX box{x,y,0,x+1,y+1,1};
                ctx->CopySubresourceRegion(staging,0,j,0,0,src.get(),0,&box);
            }
            D3D11_MAPPED_SUBRESOURCE mapped{};
            check_hresult(ctx->Map(staging,0,D3D11_MAP_READ,0,&mapped));
            auto bytes=static_cast<const BYTE*>(mapped.pData);
            if(!row){
                if(bytes[2]==117&&bytes[3]==255)*seen=bytes[0]+256*bytes[1];
            }else for(int j=0;j<4;j++){
                auto c=bytes+4*j;
                auto match=[&](int r,int g,int b){return abs(c[2]-r)<=5&&abs(c[1]-g)<=5&&abs(c[0]-b)<=5;};
                int value=match(27,132,209)?1:match(23,180,91)?2:match(185,38,220)?3:match(223,123,17)?5:4;
                colors|=value<<(4*j);
            }
            ctx->Unmap(staging,0);
        }
        return colors;
    }catch(...){return to_hresult();}
}
