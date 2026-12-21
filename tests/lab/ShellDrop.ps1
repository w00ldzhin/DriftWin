# STA only. No external paths or clipboard. Only a fresh synthetic source and empty destination.
$ErrorActionPreference='Stop'
if ([Threading.Thread]::CurrentThread.ApartmentState -ne 'STA') {throw 'Use Windows PowerShell -STA'}
$base=(Resolve-Path "$PSScriptRoot/../../target").Path
$folder=New-Item -ItemType Directory -Path "$base/drop-$([guid]::NewGuid().ToString('N'))"
$destination=New-Item -ItemType Directory -Path "$folder/receiver"
Set-Content -LiteralPath "$folder/sample.txt" -Value 'DriftWin OLE fixture' -Encoding Ascii
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

public static class ShellDrop {
    [ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Item {
        void BindToHandler(IntPtr context,ref Guid handler,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out object value);
    }
    [StructLayout(LayoutKind.Sequential)] struct Point {public int x,y;}
    [ComImport,Guid("00000122-0000-0000-c000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Target {
        void DragEnter(IDataObject data,uint keys,Point pt,ref uint effect);
        void DragOver(uint keys,Point pt,ref uint effect);
        void DragLeave();
        void Drop(IDataObject data,uint keys,Point pt,ref uint effect);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern void SHCreateItemFromParsingName(string path,IntPtr bind,ref Guid id,out Item item);
    [DllImport("ole32.dll")] static extern int OleInitialize(IntPtr reserved);
    [DllImport("ole32.dll")] static extern void OleUninitialize();
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);
    static T Get<T>(string path,Guid handler) {
        Item item; var id=typeof(Item).GUID; object value;
        SHCreateItemFromParsingName(path,IntPtr.Zero,ref id,out item);
        id=typeof(T).GUID;
        item.BindToHandler(IntPtr.Zero,ref handler,ref id,out value);
        return (T)value;
    }
    public static uint Probe(string dir) {
        Marshal.ThrowExceptionForHR(OleInitialize(IntPtr.Zero));
        try {
            var data=Get<IDataObject>(dir+@"\sample.txt",new Guid("b8c0bd9f-ed24-455c-83e6-d5390c4fe8c4"));
            var dest=Get<Target>(dir+@"\receiver",new Guid("3981e225-f559-11d3-8e3a-00c04f6837d5"));
            Point p; if(!GetCursorPos(out p)) throw new Exception("No pointer");
            uint effect=1; // COPY only
            dest.DragEnter(data,9,p,ref effect);
            if(effect!=1){dest.DragLeave();return 0;}
            effect=1; dest.DragOver(9,p,ref effect);
            if(effect!=1){dest.DragLeave();return 0;}
            effect=1; dest.Drop(data,8,p,ref effect);
            return effect;
        } finally {OleUninitialize();}
    }
}
'@
$effect=[ShellDrop]::Probe($folder.FullName)
for($i=0;$i -lt 50 -and !(Test-Path "$destination/sample.txt");$i++){Start-Sleep -Milliseconds 100}
$match=(Get-FileHash "$folder/sample.txt").Hash -eq (Get-FileHash "$destination/sample.txt").Hash
"effect=$effect source_retained=$(Test-Path "$folder/sample.txt") destination_equal=$match"
if($effect -ne 1 -or !$match){throw 'No verified copy'}
