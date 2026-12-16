@echo off
rem Сборка прикладной библиотеки «Поиск текста» для КОМПАС-3D v22 (x64).
rem Требуется: .NET Framework csc (виндовый), rc.exe и link.exe из Windows Kits / VS BuildTools.
cd /d "%~dp0"

"C:\Program Files (x86)\Windows Kits\10\bin\10.0.22621.0\x64\rc.exe" /nologo /fo panel.res ..\src\panel.rc
if errorlevel 1 exit /b 1

"C:\Program Files (x86)\Microsoft Visual Studio\2019\BuildTools\VC\Tools\MSVC\14.29.30133\bin\Hostx64\x64\link.exe" /NOENTRY /DLL /NOLOGO /MACHINE:X64 /OUT:KompasTextSearch.res.dll panel.res
if errorlevel 1 exit /b 1

C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:library /platform:x64 /win32res:panel.res /out:KompasTextSearch.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:..\src\KompasLibrary.dll /r:..\src\lib\Kompas6API5.dll /r:..\src\lib\KompasAPI7.dll /r:..\src\lib\Kompas6Constants.dll /r:..\src\lib\KAPITypes.dll ..\src\Library.cs ..\src\Engine.cs ..\src\SearchForm.cs ..\src\PropPanel.cs ..\src\Disp.cs ..\src\interop_memids.cs
copy /y ..\src\KompasLibrary.dll . >nul
if errorlevel 1 exit /b 1

C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:exe /platform:x64 /out:selftest.exe ..\src\selftest.cs ..\src\Engine.cs ..\src\Disp.cs ..\src\interop_memids.cs
if errorlevel 1 exit /b 1

echo BUILD_OK: build\KompasTextSearch.dll  ^+ KompasTextSearch.res.dll
echo Регистрация: python build\register.py build\KompasTextSearch.dll
