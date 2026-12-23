@echo off
rem Сборка прикладной библиотеки «Поиск текста» для КОМПАС-3D (x64).
rem Interop-сборки НЕ хранятся в репозитории: они генерируются здесь из TLB
rem установленной версии КОМПАС-SDK (берётся самая свежая KOMPAS-3D vXX).
rem Требуется: .NET Framework csc (виндовый), rc.exe и link.exe из Windows Kits / VS BuildTools,
rem TlbImp.exe (Windows SDK) — из него генерируются interop-сборки из TLB самого КОМПАС-SDK.
cd /d "%~dp0"

rem --- interop-сборки из TLB установленного КОМПАС-SDK (в репозитории не лежат) ---
rem --- самая свежая установленная KOMPAS-3D (v22, v23, ...) ---
set SDKLIB=
for /d %%D in ("C:\Program Files\ASCON\KOMPAS-3D v*") do if exist "%%D\SDK\lib\kAPI7.tlb" set SDKLIB=%%D\SDK\lib
if not defined SDKLIB echo Не найден КОМПАС-SDK (KOMPAS-3D v*\SDK\lib) & exit /b 1
set TLBIMP=C:\Program Files (x86)\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools\x64\TlbImp.exe
if not exist "%SDKLIB%\kAPI7.tlb" echo Не найден КОМПАС-SDK: %SDKLIB% & exit /b 1
if not exist "%TLBIMP%" echo Не найден TlbImp.exe: %TLBIMP% & exit /b 1
if not exist interop mkdir interop
"%TLBIMP%" /out:interop\Kompas6API5.dll     /namespace:Kompas6API5     "%SDKLIB%\kAPI5.tlb"         >nul
if not exist interop\Kompas6API5.dll     exit /b 1
"%TLBIMP%" /out:interop\KompasAPI7.dll      /namespace:KompasAPI7      "%SDKLIB%\kAPI7.tlb"         >nul
if not exist interop\KompasAPI7.dll      exit /b 1
"%TLBIMP%" /out:interop\Kompas6Constants.dll /namespace:Kompas6Constants "%SDKLIB%\ksConstants.tlb" >nul
if not exist interop\Kompas6Constants.dll exit /b 1
"%TLBIMP%" /out:interop\KAPITypes.dll       /namespace:KAPITypes       "%SDKLIB%\kAPI2D5COM.tlb"    >nul
if not exist interop\KAPITypes.dll       exit /b 1
"%TLBIMP%" /out:interop\KompasLibrary.dll   /namespace:KompasLibrary   "%SDKLIB%\KompasLibrary.tlb" >nul
if not exist interop\KompasLibrary.dll   exit /b 1

for /d %%K in ("C:\Program Files (x86)\Windows Kits\10\Include\10.0.*") do set KITINC=%%K
"C:\Program Files (x86)\Windows Kits\10\bin\10.0.22621.0\x64\rc.exe" /nologo /I"%KITINC%\um" /I"%KITINC%\shared" /fo panel.res ..\src\panel.rc
if errorlevel 1 exit /b 1

"C:\Program Files (x86)\Microsoft Visual Studio\2019\BuildTools\VC\Tools\MSVC\14.29.30133\bin\Hostx64\x64\link.exe" /NOENTRY /DLL /NOLOGO /MACHINE:X64 /OUT:KompasTextSearch.res.dll panel.res
if errorlevel 1 exit /b 1

C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /optimize+ /target:library /platform:x64 /win32res:panel.res /out:KompasTextSearch.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:interop\KompasLibrary.dll /r:interop\Kompas6API5.dll /r:interop\KompasAPI7.dll /r:interop\Kompas6Constants.dll /r:interop\KAPITypes.dll ..\src\AssemblyInfo.cs ..\src\Library.cs ..\src\Engine.cs ..\src\SearchForm.cs ..\src\Disp.cs ..\src\interop_memids.cs
if errorlevel 1 exit /b 1

C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:exe /platform:x64 /out:selftest.exe ..\src\selftest.cs ..\src\Engine.cs ..\src\Disp.cs ..\src\interop_memids.cs
if errorlevel 1 exit /b 1

echo BUILD_OK: build\KompasTextSearch.dll  + KompasTextSearch.res.dll
echo Регистрация: python build\register.py build\KompasTextSearch.dll