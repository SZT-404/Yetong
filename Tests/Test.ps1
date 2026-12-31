param([switch]$Offline)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try{
[void][IO.Directory]::CreateDirectory((Join-Path (Get-Location).Path 'Build'))
$ErrorActionPreference='Stop'
$fx=Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$out=New-Item -ItemType Directory -Path ('Build/verify-yt-'+(Get-Date -Format yyyyMMdd-HHmmss-fff))
$mode=@()
if($Offline){$mode+="/define:OFFLINE"}
Copy-Item -LiteralPath Art,Themes,使用说明.txt -Destination $out.FullName -Recurse
& "$fx\csc.exe" /nologo /codepage:65001 @mode /target:exe /main:Verify /platform:x64 "/out:$($out.FullName)\CheckYetong.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xaml.dll "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" Source\Effects.cs Source\Plugin.cs Source\Signal.cs Source\Motion.cs Source\OpeningEyes.cs Source\OpeningDress.cs /resource:Art\Opening.png,Opening.png /resource:Art\Wing.png,Wing.png Source\Preview.cs Source\Panel.cs /resource:Source\Panel.xaml,Panel.xaml Tests\Check.cs
if($LASTEXITCODE){throw 'build'}
Push-Location -LiteralPath $out.FullName
try{ & .\CheckYetong.exe; if($LASTEXITCODE){throw 'tests failed'}}finally{Pop-Location}
$ErrorActionPreference='Stop'
$fx=Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /codepage:65001 @mode /target:exe /main:LifetimeTest /platform:x64 /out:Build\TestLifetime.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xaml.dll "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" Source\Effects.cs Source\Plugin.cs Source\Signal.cs Source\Motion.cs Source\OpeningEyes.cs Source\OpeningDress.cs /resource:Art\Opening.png,Opening.png /resource:Art\Wing.png,Wing.png Source\Preview.cs Source\Panel.cs Tests\TestWindowLifetime.cs
if($LASTEXITCODE){throw 'build'}
& ./Build/TestLifetime.exe
if($LASTEXITCODE){throw 'lifetime test'}
Copy-Item -LiteralPath "Yetong.exe" -Destination $out.FullName
$exe=Join-Path $out.FullName "Yetong.exe"
foreach($arg in '--test','--smoke','--motion'){
# Keep square brackets in an extracted folder name literal.
$info=[Diagnostics.ProcessStartInfo]::new($exe,$arg)
$info.WorkingDirectory=$out.FullName
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
$p=[Diagnostics.Process]::Start($info)
try{
    if(!$p.WaitForExit(60000)){throw "Timed out $arg"}
    "$arg=$($p.ExitCode)";if($p.ExitCode){throw $arg}
}finally{$p.Dispose()}
}
Get-Content -LiteralPath (Join-Path $out.FullName "motion-test.txt"); $out.FullName
}finally{Pop-Location}
