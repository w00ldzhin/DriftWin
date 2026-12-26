$ErrorActionPreference='Stop'
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class Equipment16 {
 [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
 [DllImport("user32")] public static extern int GetSystemMetrics(int index);
 [DllImport("user32")] public static extern uint GetDpiForSystem();
 [DllImport("user32",CharSet=CharSet.Unicode)] public static extern bool EnumDisplaySettingsW(string device,int mode,IntPtr info);
 public static int[] Primary(){
  var buf=Marshal.AllocHGlobal(220);
  try {
   Marshal.Copy(new byte[220],0,buf,220);Marshal.WriteInt16(buf,68,220);
   if(!EnumDisplaySettingsW(null,-1,buf))throw new Exception();
   return new[]{Marshal.ReadInt32(buf,172),Marshal.ReadInt32(buf,176),Marshal.ReadInt32(buf,184)};
  }finally{Marshal.FreeHGlobal(buf);}
 }
}
'@
$prev=[Equipment16]::SetThreadDpiAwarenessContext(-4)
try{
 $d=[Equipment16]::Primary()
 $available=Get-PnpDevice -PresentOnly | Where-Object Status -eq 'OK'
 [ordered]@{build=[Environment]::OSVersion.Version.Build;monitors=[Equipment16]::GetSystemMetrics(80);primaryWidth=$d[0];primaryHeight=$d[1];refreshHz=$d[2];systemDpi=[Equipment16]::GetDpiForSystem();mouseClass=@($available|Where-Object Class -eq Mouse).Count;touchpadUsage=@($available|Where-Object {($_.HardwareID -join ' ') -match 'UP:000D_U:0005|SYSTEM_TOUCHPAD'}).Count;remoteSession=[Equipment16]::GetSystemMetrics(4096)}|ConvertTo-Json
}finally{[void][Equipment16]::SetThreadDpiAwarenessContext($prev)}
