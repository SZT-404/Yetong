[CmdletBinding()]
param(
    [ValidateSet('Get','Set','Reset','Panel','Close','Replay')][string]$Action='Get',
    [ValidateRange(6,52)][int]$Strength,
    [ValidateSet('small','medium','large')][string]$Size,
    [ValidateSet('top','middle','bottom')][string]$Placement,
    [ValidateSet('on','off')][string]$Enabled,
    [ValidateSet('on','off')][string]$Shift,
    [ValidateSet('on','off')][string]$Eyes,
    [ValidateSet('on','off')][string]$Quiet,
    [ValidateSet("red","purple","ice","snow","ink")][string]$Theme,
    [ValidateSet("on","off")][string]$Reading,
    [ValidateSet("on","off")][string]$Motion,
    [ValidateSet("on","off")][string]$Blink,
    [ValidateSet("on","off")][string]$Glitch,
    [ValidateSet("on","off")][string]$Opening
)
$ErrorActionPreference='Stop'
$key='Local\YetongPluginV3'
$names=@('Strength','Size','Placement','Enabled','Shift','Eyes','Quiet','Theme','Reading',$null,'Motion','Blink','Glitch','Opening')
$themes=@('red','purple','ice','snow','ink')
$actions=@('Get','Set','Reset','Panel','Close','Replay')
$sizes=@('small','medium','large')
$places=@('top','middle','bottom')
$flags=@('off','on')
[int[]]$values=@(-1,-1,-1,-1,-1,-1,-1,-1,-1,-1,-1,-1,-1,-1)
for($i=0;$i -lt $names.Count;$i++){
    $n=$names[$i]
    if(!$n -or !$PSBoundParameters.ContainsKey($n)){continue}
    if($Action -ne 'Set'){throw '修改参数时请指定 -Action Set'}
    $v=$PSBoundParameters[$n]
    $values[$i]=switch($i){
        0 {$v}
        1 {[Array]::IndexOf($sizes,$v.ToLowerInvariant())}
        2 {[Array]::IndexOf($places,$v.ToLowerInvariant())}
        7 {[Array]::IndexOf($themes,$v.ToLowerInvariant())}
        default {[Array]::IndexOf($flags,$v.ToLowerInvariant())}
    }
}
if($Action -eq 'Set' -and ($values | Where-Object {$_ -ne -1} | Measure-Object).Count -eq 0){throw '请提供要调节的项目'}
$mutex=[Threading.Mutex]::new($false,$key+'_client')
$owned=$false
$map=$null;$view=$null;$ping=$null;$ack=$null
try{
    try{$owned=$mutex.WaitOne(3500)}catch [Threading.AbandonedMutexException]{$owned=$true}
    if(!$owned){throw '夜瞳正忙，请稍后重试'}
    try{$map=[IO.MemoryMappedFiles.MemoryMappedFile]::OpenExisting($key)}
    catch{
        if($Action -eq 'Close' -or !(Get-Process -Name ChatGPT,Codex -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0)){throw '请先打开 ChatGPT 桌面版'}
        $start=[Diagnostics.ProcessStartInfo]::new((Join-Path $PSScriptRoot "Yetong.exe"),"--follow")
        $start.WorkingDirectory=$PSScriptRoot
        $start.UseShellExecute=$false
        $start.CreateNoWindow=$true
        $start.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
        [Diagnostics.Process]::Start($start).Dispose()
        for($i=0;$i -lt 25 -and !$map;$i++){
            Start-Sleep -Milliseconds 160
            try{$map=[IO.MemoryMappedFiles.MemoryMappedFile]::OpenExisting($key)}catch{}
        }
        if(!$map){throw '夜瞳未能启动'}
    }
    $view=$map.CreateViewAccessor()
    $ping=[Threading.EventWaitHandle]::OpenExisting($key+'_ping')
    $ack=[Threading.EventWaitHandle]::OpenExisting($key+'_ack')
    $null=$ack.Reset()
    [int]$seq=Get-Random -Minimum 1 -Maximum 2147483646
    $view.Write(0,[int][Array]::IndexOf($actions,$Action.Substring(0,1).ToUpperInvariant()+$Action.Substring(1).ToLowerInvariant()))
    for($i=0;$i -lt 10;$i++){$view.Write(4+$i*4,[int]$values[$i])}
    $view.Write(44,[int]32)
    for($i=0;$i -lt 3;$i++){$view.Write(128+$i*4,[int]$values[11+$i])}
    $view.Write(52,[int]$values[10])
    $view.Write(48,$seq)
    $null=$ping.Set()
    if(!$ack.WaitOne(4000) -or $view.ReadInt32(120) -ne $seq){throw '夜瞳没有确认设置'}
    if($view.ReadInt32(116) -eq 5){throw '请先在 ChatGPT 的「插件 → 已安装 → 夜瞳」启用插件。'}
    if($view.ReadInt32(116) -ne 0){throw ('设置未保存，返回码 '+$view.ReadInt32(116))}
    [ordered]@{
        strength=$view.ReadInt32(64);size=$sizes[$view.ReadInt32(68)];placement=$places[$view.ReadInt32(72)]
        enabled=$flags[$view.ReadInt32(76)];shift=$flags[$view.ReadInt32(80)]
        eyes=$flags[$view.ReadInt32(84)];quiet=$flags[$view.ReadInt32(88)]
        theme=$themes[$view.ReadInt32(92)];reading=$flags[$view.ReadInt32(96)]
        motion=$flags[$view.ReadInt32(104)];animating=[bool]$view.ReadInt32(108)
        blink=$flags[$view.ReadInt32(144)];glitch=$flags[$view.ReadInt32(148)];opening=$flags[$view.ReadInt32(152)]
        introPlaying=[bool]$view.ReadInt32(156);ambient=[bool]$view.ReadInt32(160)
        pluginEnabled=[bool]$view.ReadInt32(164);pluginLinked=[bool]$view.ReadInt32(168)
        avoidPreview=[bool]$view.ReadInt32(172);previewClear=[bool]$view.ReadInt32(176)
        panelOpen=[bool]$view.ReadInt32(112)
    }|ConvertTo-Json -Compress
}finally{
    foreach($handle in @($ack,$ping,$view,$map)){if($null -ne $handle){$handle.Dispose()}}
    if($owned){$mutex.ReleaseMutex()}
    $mutex.Dispose()
}
