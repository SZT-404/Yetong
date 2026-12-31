$ErrorActionPreference="Stop"
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try{
$fx=Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
if(-not (Test-Path -LiteralPath "$fx\csc.exe")){throw "需要 Windows x64 和 .NET Framework 4.8。未找到 $fx\csc.exe"}
foreach($file in "Art\Signal.png","Art\Shift.png","Art\Opening.png","Art\Wing.png","Source\Iris.ico","Source\Panel.xaml","使用说明.txt","Themes\0.txt","Themes\1.txt","Themes\2.txt","Themes\3.txt","Themes\4.txt"){
    if(-not (Test-Path -LiteralPath $file -PathType Leaf)){throw "缺少 $file。请先完整解压源码。"}
}
& "$fx\csc.exe" "/lib:$fx\WPF" "@Source\Yetong.rsp"
if ($LASTEXITCODE -ne 0) {throw "编译失败。请检查上方编译器提示，确认当前目录的 Yetong.exe 未被占用。"}
}finally{Pop-Location}
