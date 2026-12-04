#define UNICODE
#define _UNICODE
#include <windows.h>
#include <shobjidl.h>
#include <shlwapi.h>
#include <new>
#include <string>

static HMODULE module;
static const GUID commandId = {0xc734316f,0x84c9,0x4744,{0xb2,0x9a,0xef,0x21,0xc4,0xe7,0x2c,0xa9}};

class Command final : public IExplorerCommand {
    LONG refs = 1;
public:
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id, void** out) override {
        *out = nullptr;
        if (id != IID_IUnknown && id != IID_IExplorerCommand) return E_NOINTERFACE;
        *out = this; AddRef(); return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return InterlockedIncrement(&refs); }
    ULONG STDMETHODCALLTYPE Release() override { auto n = InterlockedDecrement(&refs); if (!n) delete this; return n; }
    HRESULT STDMETHODCALLTYPE GetTitle(IShellItemArray*, LPWSTR* out) override { return SHStrDupW(L"使用牢许压缩",out); }
    HRESULT STDMETHODCALLTYPE GetIcon(IShellItemArray*, LPWSTR* out) override { *out=nullptr; return E_NOTIMPL; }
    HRESULT STDMETHODCALLTYPE GetToolTip(IShellItemArray*, LPWSTR* out) override { *out=nullptr; return E_NOTIMPL; }
    HRESULT STDMETHODCALLTYPE GetCanonicalName(GUID* id) override { *id=commandId; return S_OK; }
    HRESULT STDMETHODCALLTYPE GetState(IShellItemArray* items, BOOL, EXPCMDSTATE* state) override {
        DWORD count=0; SFGAOF attrs=0;
        *state = items && SUCCEEDED(items->GetCount(&count)) && count>0 &&
            SUCCEEDED(items->GetAttributes(SIATTRIBFLAGS_AND,SFGAO_FILESYSTEM,&attrs)) &&
            attrs==SFGAO_FILESYSTEM ? ECS_ENABLED : ECS_HIDDEN;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE Invoke(IShellItemArray* items, IBindCtx*) override {
        EXPCMDSTATE state; GetState(items,FALSE,&state);
        if (state!=ECS_ENABLED) return E_INVALIDARG;
        DWORD count=0;
        HRESULT hr=items->GetCount(&count);
        if (FAILED(hr)) return hr;
        try {
            std::wstring selection;
            for (DWORD i=0; i<count; ++i) {
                IShellItem* item=nullptr;
                hr=items->GetItemAt(i,&item);
                if (FAILED(hr)) return hr;
                PWSTR path=nullptr;
                hr=item->GetDisplayName(SIGDN_FILESYSPATH,&path);
                item->Release();
                if (FAILED(hr)) return hr;
                try { selection.append(path); selection.push_back(0); }
                catch (...) { CoTaskMemFree(path); throw; }
                CoTaskMemFree(path);
            }
            wchar_t location[32768];
            DWORD n=GetModuleFileNameW(module,location,32768);
            if (!n || n>=32768) hr=HRESULT_FROM_WIN32(GetLastError());
            else {
                std::wstring exe(location,n);
                exe.resize(exe.find_last_of(L'\\')+1);
                exe+=L"牢许压缩.exe";
                std::wstring args=L"\""+exe+L"\" --selection";
                SECURITY_ATTRIBUTES sa={sizeof(sa),nullptr,TRUE};
                HANDLE reader,writer;
                if (!CreatePipe(&reader,&writer,&sa,0)) return HRESULT_FROM_WIN32(GetLastError());
                STARTUPINFOW si={sizeof(si)};
                si.dwFlags=STARTF_USESTDHANDLES;
                si.hStdInput=reader;
                PROCESS_INFORMATION pi={};
                if (!SetHandleInformation(writer,HANDLE_FLAG_INHERIT,0) ||
                    !CreateProcessW(exe.c_str(),args.data(),nullptr,nullptr,TRUE,0,nullptr,nullptr,&si,&pi)) {
                    hr=HRESULT_FROM_WIN32(GetLastError());
                } else {
                    CloseHandle(pi.hThread); CloseHandle(pi.hProcess);
                }
                CloseHandle(reader);
                const char* data=reinterpret_cast<const char*>(selection.data());
                size_t remaining=selection.size()*sizeof(wchar_t);
                while (SUCCEEDED(hr) && remaining) {
                    DWORD written=0;
                    if (!WriteFile(writer,data,static_cast<DWORD>(remaining>65536?65536:remaining),&written,nullptr))
                        hr=HRESULT_FROM_WIN32(GetLastError());
                    else { remaining-=written; data+=written; }
                }
                CloseHandle(writer);
            }
        } catch (...) { hr=E_OUTOFMEMORY; }
        return hr;
    }
    HRESULT STDMETHODCALLTYPE GetFlags(EXPCMDFLAGS* flags) override { *flags=ECF_DEFAULT; return S_OK; }
    HRESULT STDMETHODCALLTYPE EnumSubCommands(IEnumExplorerCommand** out) override { *out=nullptr; return E_NOTIMPL; }
};

class Factory final : public IClassFactory {
public:
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id, void** out) override {
        *out=nullptr;
        if (id!=IID_IUnknown && id!=IID_IClassFactory) return E_NOINTERFACE;
        *out=this; AddRef(); return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return 2; }
    ULONG STDMETHODCALLTYPE Release() override { return 1; }
    HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer,REFIID id,void** out) override {
        *out=nullptr; if (outer) return CLASS_E_NOAGGREGATION;
        auto cmd=new(std::nothrow) Command;
        if (!cmd) return E_OUTOFMEMORY;
        HRESULT hr=cmd->QueryInterface(id,out); cmd->Release(); return hr;
    }
    HRESULT STDMETHODCALLTYPE LockServer(BOOL) override { return S_OK; }
};
extern "C" __declspec(dllexport) HRESULT WINAPI DllGetClassObject(REFCLSID cls,REFIID id,void** out) {
    static Factory factory;
    *out=nullptr; return cls==commandId ? factory.QueryInterface(id,out) : CLASS_E_CLASSNOTAVAILABLE;
}
BOOL WINAPI DllMain(HINSTANCE instance,DWORD reason,LPVOID) {
    if (reason==DLL_PROCESS_ATTACH) module=instance;
    return TRUE;
}

