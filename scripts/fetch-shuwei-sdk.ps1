# 拉取数维房建 GNA 编译期引用程序集（Glodon.Gap.DB.dll / Glodon.Gap.UI.dll）。
$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
$Dest = Join-Path $Root "third_party\shuwei"
$Base = "https://gitee.com/glodon/gnovalab/raw/master/SDK/GNA/.NET/Samples/ThirdParty/Glodon"
New-Item -ItemType Directory -Path $Dest -Force | Out-Null

foreach ($name in @("Glodon.Gap.DB.dll", "Glodon.Gap.UI.dll")) {
    $target = Join-Path $Dest $name
    if (-not (Test-Path $target)) {
        Write-Host "[fetch-sdk] 下载 $name ..."
        Invoke-WebRequest -Uri "$Base/$name" -OutFile $target -UseBasicParsing
    } else {
        Write-Host "[fetch-sdk] 已存在 $target"
    }
}
$notice = Join-Path $Dest "使用声明.md"
if (-not (Test-Path $notice)) {
    try { Invoke-WebRequest -Uri "https://gitee.com/glodon/gnovalab/raw/master/SDK/使用声明.md" -OutFile $notice -UseBasicParsing } catch { }
}
Write-Host "[fetch-sdk] 数维 SDK 引用就绪：$Dest"
