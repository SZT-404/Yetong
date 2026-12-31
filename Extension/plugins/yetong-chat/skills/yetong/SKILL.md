---
name: yetong
description: 用户明确要求操作夜瞳 3 的聊天背景、主题、调节卡、偶尔眨眼、信号错位、开场动画、动态微光、阅读模式或启用或停用夜瞳时使用。
---

# 夜瞳 3

在 Windows PowerShell 里用下面的命令读取本机状态。将 Get 替换为所需操作。不要自动下载或安装组件。

```powershell
$control=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\Yetong3\Control.ps1'
& $control -Action Get
```

- 用户说「开启夜瞳」或「关闭夜瞳」时，用 `-Action Set -Enabled on` 或 `-Action Set -Enabled off`，无需退出进程或卸载。pluginLinked 表示能读到本地插件开关。若 pluginEnabled 为 false，请提示用户从 ChatGPT「插件 → 已安装 → 夜瞳」启用，不要自行修改配置。
- Panel 打开聊天内调节卡，Close 收起。导入图片和调整扫描线请打开卡片由用户操作。
- Set 只传用户要改的参数。例如 `-Action Set -Theme ice -Strength 28 -Quiet on`。
- -Theme red、purple、ice、snow、ink 依次对应绯红、幽紫、霜月、初雪、静默。
- -Strength 为 6 到 52 的整数，-Size small、medium、large，-Placement top、middle、bottom。
- -Enabled、-Shift、-Eyes、-Quiet、-Reading 使用 on 或 off，依次表示背景、分色、加强眼神、对话区减淡和阅读模式。关闭背景后调节按钮保留。要一起收起背景和按钮，请在 ChatGPT「插件 → 已安装 → 夜瞳」停用插件。
- 用 `-Action Set -Motion on` 或 `-Motion off` 切换动态微光。motion 表示开关偏好，animating 表示当前实际在播放。阅读、隐藏、自选图及系统减少动画会暂停微光。右键调节按钮也能切换阅读。
- `-Action Set -Blink on -Glitch on -Opening on` 分别设置眨眼、信号错位、启动动画，可单独使用，off 表示关闭。用户明确要求预览开场时用 `-Action Replay`，在聊天窗口位于前台后播放。阅读模式、暂停、自选图或系统禁用动画时不会播放。
- 用户要求恢复默认才使用 Reset。依据返回状态确认结果。更改只影响夜瞳，ChatGPT 本身的主题需手动导入。
