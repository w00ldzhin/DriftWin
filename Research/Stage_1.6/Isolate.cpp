// Run only the named guard on a disposable, non-input desktop. Never switch desktops.
#define UNICODE
#include <windows.h>
#include <filesystem>
#include <string>
#include <cstdio>
int wmain(int argc,wchar_t** argv){
    bool rays=argc==2&&wcscmp(argv[1],L"--rays")==0;
    if(argc!=1&&!rays)return 7;
    wchar_t module[MAX_PATH]{};
    if(!GetModuleFileNameW(nullptr,module,MAX_PATH))return 1;
    const auto guard=std::filesystem::path(module).parent_path()/L"guard152.exe";
    auto previous=GetThreadDesktop(GetCurrentThreadId());
    auto name=L"Drift16Test-"+std::to_wstring(GetCurrentProcessId())+L"-"+std::to_wstring(GetTickCount64());
    HDESK desktop=CreateDesktopW(name.c_str(),nullptr,nullptr,0,DESKTOP_CREATEWINDOW|DESKTOP_READOBJECTS|DESKTOP_WRITEOBJECTS,nullptr);
    if(!desktop)return 2;
    STARTUPINFOW si{sizeof(si)};
    si.lpDesktop=name.data();
    si.dwFlags=STARTF_USESHOWWINDOW;si.wShowWindow=SW_HIDE;
    PROCESS_INFORMATION pi{};
    auto args=L"\""+guard.wstring()+(rays?L"\" benchRays":L"\" benchIsolated");
    bool ok=CreateProcessW(guard.c_str(),args.data(),nullptr,nullptr,FALSE,CREATE_NO_WINDOW,nullptr,nullptr,&si,&pi);
    DWORD code=3;
    if(ok){
        if(WaitForSingleObject(pi.hProcess,59000)==WAIT_OBJECT_0)GetExitCodeProcess(pi.hProcess,&code);
        else code=4; // Guard owns its own deadline. Never kill an unrelated process.
        CloseHandle(pi.hThread);CloseHandle(pi.hProcess);
    }
    if(GetThreadDesktop(GetCurrentThreadId())!=previous&&!SetThreadDesktop(previous))return 5;
    if(!CloseDesktop(desktop))return 6;
    wprintf(L"isolated guard status %lu\n",code);
    return int(code);
}
