# Export only reviewed project files. Never zip the working directory recursively.
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$base=Split-Path -Parent $PSScriptRoot
$manifest=@(
    '.gitattributes','.gitignore','README.md','LICENSE','ASSETS.md','Build.cmd','Control.ps1','构建说明.txt','使用说明.txt'
    'Art/Opening.png','Art/Signal.png','Art/Shift.png','Art/Wing.png'
    'Docs/intro.png','Docs/desktop.png'
    'Source/build.ps1','Source/Yetong.rsp','Source/Iris.ico','Source/Effects.cs'
    'Source/Motion.cs','Source/OpeningDress.cs','Source/OpeningEyes.cs','Source/Panel.cs'
    'Source/Panel.xaml','Source/Plugin.cs','Source/Preview.cs','Source/Signal.cs'
    'Themes/0.txt','Themes/1.txt','Themes/2.txt','Themes/3.txt','Themes/4.txt'
    'Tests/Check.cs','Tests/TestWindowLifetime.cs','Tests/Test.ps1','Tests/Rollback.ps1'
    'Installer/Build.ps1','Installer/Setup.cs','Installer/Setup.xaml'
    'Extension/.agents/plugins/marketplace.json'
    'Extension/plugins/yetong-chat/.codex-plugin/plugin.json'
    'Extension/plugins/yetong-chat/assets/iris.svg'
    'Extension/plugins/yetong-chat/skills/yetong/SKILL.md'
    'Tools/Export-Source.ps1'
)
foreach($file in $manifest){
    $path=$base
    foreach($part in $file.Split('/')){
        $path=Join-Path $path $part
        if(([IO.File]::GetAttributes($path) -band [IO.FileAttributes]::ReparsePoint) -ne 0){
            throw "请检查链接文件或目录 $file"
        }
    }
    if(![IO.File]::Exists($path)){throw "缺少 $file"}
}
$plugin=[IO.File]::ReadAllText((Join-Path $base 'Extension/plugins/yetong-chat/.codex-plugin/plugin.json')) | ConvertFrom-Json
$version=$plugin.version
if($version -notmatch '^\d+\.\d+\.\d+$'){throw '请检查插件版本号'}
foreach($file in 'Source/Effects.cs','Source/Panel.xaml','Installer/Setup.cs','Installer/Build.ps1','使用说明.txt','构建说明.txt'){
    $body=[IO.File]::ReadAllText((Join-Path $base $file))
    if($body -notmatch ('(?<![\d.])'+[regex]::Escape($version)+'(?!\d)')){throw "版本号与插件不一致 $file"}
}
foreach($i in 0..4){
    $theme=[IO.File]::ReadAllText((Join-Path $base "Themes/$i.txt")).Trim()
    if(!$theme.StartsWith('codex-theme-v1:')){throw "主题码格式错误 $i"}
    $data=$theme.Substring('codex-theme-v1:'.Length) | ConvertFrom-Json
    if(!$data.theme -or $data.variant -notin 'light','dark'){throw "主题码缺少颜色或外观 $i"}
}
$folder="Yetong-$version"
$out=Join-Path $base 'Build'
[void][IO.Directory]::CreateDirectory($out)
$fileName=Join-Path $out "$folder-Source.zip"
$tempFile=Join-Path $out ([Guid]::NewGuid().ToString('N')+'.tmp')
try{
    $zip=[IO.Compression.ZipFile]::Open($tempFile,[IO.Compression.ZipArchiveMode]::Create,[Text.Encoding]::UTF8)
    try{
        foreach($file in $manifest){
            $entry=$zip.CreateEntry("$folder/$file")
            $entry.LastWriteTime=[DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
            $stream=$entry.Open()
            try{
                $source=[IO.File]::OpenRead((Join-Path $base $file))
                try{$source.CopyTo($stream)}finally{$source.Dispose()}
            }finally{$stream.Dispose()}
        }
    }finally{$zip.Dispose()}
    if([IO.File]::Exists($fileName)){[IO.File]::Replace($tempFile,$fileName,[NullString]::Value)}
    else{[IO.File]::Move($tempFile,$fileName)}
}finally{if([IO.File]::Exists($tempFile)){[IO.File]::Delete($tempFile)}}
Get-FileHash -LiteralPath $fileName -Algorithm SHA256
