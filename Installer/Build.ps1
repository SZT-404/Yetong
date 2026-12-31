param([switch]$Trial)
$ErrorActionPreference='Stop'
$main=Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $main
try {
$fx=Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$out=if($Trial){'Build\TrialRun'}else{'Build\Release'}
[void][IO.Directory]::CreateDirectory((Join-Path $main $out))
$files=@('Manage.exe','Yetong.exe','Art\Signal.png','Art\Shift.png','Control.ps1','使用说明.txt','LICENSE','ASSETS.md','Themes\0.txt','Themes\1.txt','Themes\2.txt','Themes\3.txt','Themes\4.txt','Extension\.agents\plugins\marketplace.json','Extension\plugins\yetong-chat\.codex-plugin\plugin.json','Extension\plugins\yetong-chat\assets\iris.svg','Extension\plugins\yetong-chat\skills\yetong\SKILL.md')
$quoted=($files|ForEach-Object {'@"'+$_+'"'}) -join ','
(Get-Content -LiteralPath 'Installer\Setup.cs' -Encoding UTF8 -Raw).Replace('__FILES__',$quoted) | Set-Content -LiteralPath "$out\Setup.g.cs" -Encoding UTF8
$refs=@('/nologo','/codepage:65001','/platform:x64','/optimize+','/r:Microsoft.CSharp.dll','/r:System.Xaml.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll",'/win32icon:Source\Iris.ico','/resource:Installer\Setup.xaml,Setup.xaml')
if($Trial){$refs+='/define:TRIAL';$refs+='/target:exe'}else{$refs+='/target:winexe'}
& "$fx\csc.exe" @refs "/out:$out\Manage.exe" "$out\Setup.g.cs"
if($LASTEXITCODE){throw 'Management program build failed'}
$resources=foreach($item in $files){
    $inputFile=if($item -eq 'Manage.exe'){"$out\Manage.exe"}else{$item}
    "/resource:$inputFile,app/$item"
}
& "$fx\csc.exe" @refs @resources '/resource:Art\Shift.png,cover' "/out:$out\Yetong-3.3.43-Setup.exe" "$out\Setup.g.cs"
if($LASTEXITCODE){throw 'Setup build failed'}
} finally {Pop-Location}
