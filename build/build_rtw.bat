REM Сборка KompasTextSearch.rtw (нативная библиотека КОМПАС, DLL-тип).
REM cl.exe x64 из VS2019 BuildTools; запускать через python subprocess.
call "C:\Program Files (x86)\Microsoft Visual Studio\2019\BuildTools\VC\Auxiliary\Build\vcvars64.bat" >nul 2>&1
if errorlevel 1 echo VCVARS_FAIL & exit /b 1
cl /nologo /O2 /MT /EHsc /LD /DWIN32 /D_WIN64 /Fe:KompasTextSearch.rtw ..\src\RtwLibrary.cpp ole32.lib oleaut32.lib user32.lib /link /NOLOGO /MACHINE:X64
if errorlevel 1 echo RTW_CL_FAIL & exit /b 1
del /q RtwLibrary.obj 2>nul
copy /y KompasTextSearch.rtw ..\deploy\ >nul
echo RTW_BUILD_OK
