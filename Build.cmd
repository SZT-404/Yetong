@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" (
    echo Requires Windows x64 with .NET Framework 4.8.
    goto failed
)
for %%F in (Art\Signal.png Art\Shift.png Art\Opening.png Art\Wing.png Source\Iris.ico Source\Panel.xaml Source\Yetong.rsp Themes\0.txt Themes\1.txt Themes\2.txt Themes\3.txt Themes\4.txt) do (
    if not exist "%%F" (
        echo Missing %%F. Extract the entire source archive first.
        goto failed
    )
)
"%fx%\csc.exe" "/lib:%fx%\WPF" "@Source\Yetong.rsp"
if errorlevel 1 goto failed
echo Built Yetong.exe. Open the ChatGPT desktop app, then run Yetong.exe.
popd
if /i not "%~1"=="--quiet" pause
exit /b 0
:failed
echo Build failed. See the compiler output above.
popd
if /i not "%~1"=="--quiet" pause
exit /b 1
