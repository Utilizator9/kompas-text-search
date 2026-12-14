param([string]$Path)
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public class R {
  [DllImport("kernel32", CharSet=CharSet.Unicode, SetLastError=true)] public static extern IntPtr LoadLibraryExW(string f, IntPtr h, uint f2);
  [DllImport("user32", CharSet=CharSet.Unicode)] public static extern int LoadStringW(IntPtr m, uint id, StringBuilder b, int max);
  [DllImport("kernel32")] public static extern bool FreeLibrary(IntPtr m);
}
"@
$m = [R]::LoadLibraryExW($Path, [IntPtr]0, 0x00000004)  # LOAD_LIBRARY_AS_DATAFILE
if ($m -eq [IntPtr]0) { Write-Output ("DATAFILE_FAIL werr=" + [Runtime.InteropServices.Marshal]::GetLastWin32Error()); exit }
$sb = New-Object System.Text.StringBuilder 256
$n = [R]::LoadStringW($m, 30000, $sb, 256)
Write-Output ("STR(30000) len=$n : " + $sb.ToString())
[R]::FreeLibrary($m) | Out-Null
$m2 = [R]::LoadLibraryExW($Path, [IntPtr]0, 0)
Write-Output ("FULLLOAD: " + ($m2 -ne [IntPtr]0))
if ($m2 -ne [IntPtr]0) { [R]::FreeLibrary($m2) | Out-Null }
