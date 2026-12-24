param(
    [string]$InstallDir = "E:\Program Files\Glodon\GARCH",
    [string]$Version = "",
    [switch]$Uninstall
)

$ErrorActionPreference = "Stop"
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

$ScriptTitle = "图纸一键翻译 · 数维房建插件部署"

function Normalize-PathText([string]$p) {
    if ([string]::IsNullOrWhiteSpace($p)) { return "" }
    return $p.Trim().TrimEnd('\', '/').Replace('/', '\').ToLowerInvariant()
}

function Get-InternalVersion([string]$v) {
    if ([string]::IsNullOrWhiteSpace($v)) { return $null }
    $text = $v.Trim()
    if ($text -match '^\d{5,7}$') { return $text }
    $parts = $text.Split('.')
    if ($parts.Length -ge 3) {
        $a = 0
        $b = 0
        if ([int]::TryParse($parts[1], [ref]$a) -and [int]::TryParse($parts[2], [ref]$b)) {
            $left = $a.ToString().PadLeft(2, '0')
            $right = $b.ToString().PadLeft(4, '0')
            return $left + $right
        }
    }
    return $null
}

function Get-RegistryCandidates {
    $result = @()
    $regRoots = @(
        "HKLM:\SOFTWARE\Glodon\GARCH\release",
        "HKLM:\SOFTWARE\WOW6432Node\Glodon\GARCH\release"
    )
    foreach ($regRoot in $regRoots) {
        if (-not (Test-Path -LiteralPath $regRoot)) { continue }
        foreach ($key in @(Get-ChildItem -LiteralPath $regRoot -ErrorAction SilentlyContinue)) {
            $props = $null
            try { $props = Get-ItemProperty -LiteralPath $key.PSPath -ErrorAction Stop } catch { }
            if ($props -eq $null) { continue }
            $regPath = ""
            $regVersionText = ""
            try {
                if ($props.PSObject.Properties.Name -contains "Path") { $regPath = [string]$props.Path }
                if ($props.PSObject.Properties.Name -contains "Version") { $regVersionText = [string]$props.Version }
            } catch { }
            $internal = Get-InternalVersion $regVersionText
            if ($internal -ne $null) {
                $result += New-Object PSObject -Property @{
                    Version     = $internal
                    VersionText = $regVersionText
                    Path        = $regPath
                }
            }
        }
    }
    return $result
}

function Get-DirectoryCandidates([string]$baseDir) {
    $result = @()
    $root = Join-Path $baseDir "ExternalAddins"
    if (-not (Test-Path -LiteralPath $root)) { return $result }
    foreach ($dir in @(Get-ChildItem -LiteralPath $root -Directory -ErrorAction SilentlyContinue)) {
        if ($dir.Name -match '^\d{5,7}$') {
            $result += New-Object PSObject -Property @{
                Version = $dir.Name
                Path    = $root
            }
        }
    }
    return $result
}

function Sort-Candidates($items) {
    return @($items | Sort-Object -Property @{ Expression = { [int64]$_.Version }; Descending = $true })
}

function Resolve-VersionFolder {
    if (-not [string]::IsNullOrWhiteSpace($Version)) {
        return $Version.Trim()
    }

    $regCandidates = @(Get-RegistryCandidates)
    if ($regCandidates.Count -gt 0) {
        Write-Host "发现注册表中的数维版本信息：" -ForegroundColor DarkGray
        foreach ($c in $regCandidates) {
            Write-Host ("  - 内部版本 " + $c.Version + "  (Version=" + $c.VersionText + ", Path=" + $c.Path + ")") -ForegroundColor DarkGray
        }
    }

    $normalizedInstall = Normalize-PathText $InstallDir
    $pool = @($regCandidates | Where-Object { (Normalize-PathText $_.Path) -eq $normalizedInstall })
    if ($pool.Count -eq 0) {
        $pool = @($regCandidates | Where-Object { [string]::IsNullOrWhiteSpace($_.Path) })
    }
    if ($pool.Count -gt 0) {
        $picked = (Sort-Candidates $pool)[0]
        Write-Host ("根据注册表确定内部版本号：" + $picked.Version) -ForegroundColor Green
        return $picked.Version
    }

    $dirCandidates = @(Get-DirectoryCandidates $InstallDir)
    if ($dirCandidates.Count -gt 0) {
        $picked = (Sort-Candidates $dirCandidates)[0]
        Write-Host ("根据 ExternalAddins 目录确定内部版本号：" + $picked.Version) -ForegroundColor Yellow
        return $picked.Version
    }

    Write-Host "未能自动识别数维内部版本号。" -ForegroundColor Yellow
    Write-Host "可在注册表 HKLM\SOFTWARE\Glodon\GARCH\release\0.x 的 Version 值中查看（例如 0.41.0000.0003 对应 410000）。"
    $inputVersion = Read-Host "请输入内部版本号（例如 410000，直接回车退出）"
    if ([string]::IsNullOrWhiteSpace($inputVersion)) {
        throw "未提供内部版本号，部署已取消。"
    }
    return $inputVersion.Trim()
}

function Test-GarchRunning {
    $procs = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -match '^(AppGarch|Garch|GARCH)' })
    return ($procs.Count -gt 0)
}

try {
    Write-Host "==============================================" -ForegroundColor Cyan
    Write-Host ("  " + $ScriptTitle) -ForegroundColor Cyan
    Write-Host "==============================================" -ForegroundColor Cyan
    Write-Host ("安装目录：" + $InstallDir)

    if (-not (Test-Path -LiteralPath $InstallDir -PathType Container)) {
        Write-Host ("未找到数维建筑安装目录：" + $InstallDir) -ForegroundColor Red
        Write-Host "请确认路径是否正确，或用参数指定，例如：" -ForegroundColor Yellow
        Write-Host '  powershell -ExecutionPolicy Bypass -File deploy_shuwei.ps1 -InstallDir "D:\Program Files\Glodon\GARCH"' -ForegroundColor Yellow
        exit 2
    }

    if (Test-GarchRunning) {
        Write-Host "检测到数维建筑正在运行，请先完全退出数维建筑后再部署。" -ForegroundColor Red
        exit 3
    }

    $resolvedVersion = Resolve-VersionFolder
    $addinsRoot = Join-Path $InstallDir "ExternalAddins"
    $destRoot = Join-Path $addinsRoot $resolvedVersion
    $targetDir = Join-Path $destRoot "BimTranslate.Shuwei"

    if ($Uninstall) {
        Write-Host ""
        Write-Host ("卸载目标目录：" + $destRoot)
        $removed = 0
        foreach ($file in @("BimTranslate.addin", "BimTranslate.Shuwei.json")) {
            $path = Join-Path $destRoot $file
            if (Test-Path -LiteralPath $path) {
                Remove-Item -LiteralPath $path -Force
                Write-Host ("  已删除 " + $file) -ForegroundColor Green
                $removed++
            }
        }
        if (Test-Path -LiteralPath $targetDir) {
            Remove-Item -LiteralPath $targetDir -Recurse -Force
            Write-Host "  已删除 BimTranslate.Shuwei 目录" -ForegroundColor Green
            $removed++
        }
        if ($removed -eq 0) {
            Write-Host "未发现已安装的图纸一键翻译插件，无需卸载。" -ForegroundColor Yellow
        } else {
            Write-Host "卸载完成。" -ForegroundColor Green
        }
        exit 0
    }

    $payloadRoot = Join-Path $PSScriptRoot "payload"
    $payloadFolder = Join-Path $payloadRoot "BimTranslate.Shuwei"
    $required = @(
        (Join-Path $payloadRoot "BimTranslate.addin"),
        (Join-Path $payloadRoot "BimTranslate.Shuwei.json"),
        (Join-Path $payloadFolder "BimTranslate.Shuwei.dll"),
        (Join-Path $payloadFolder "glossary.tsv")
    )
    foreach ($file in $required) {
        if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {
            Write-Host ("部署包缺少文件：" + $file) -ForegroundColor Red
            Write-Host "请确认已将整个压缩包解压后再运行部署脚本。" -ForegroundColor Yellow
            exit 4
        }
    }

    Write-Host ("部署目标：" + $destRoot)
    New-Item -ItemType Directory -Path $destRoot -Force | Out-Null

    Copy-Item -LiteralPath (Join-Path $payloadRoot "BimTranslate.addin") -Destination (Join-Path $destRoot "BimTranslate.addin") -Force
    Copy-Item -LiteralPath (Join-Path $payloadRoot "BimTranslate.Shuwei.json") -Destination (Join-Path $destRoot "BimTranslate.Shuwei.json") -Force

    if (Test-Path -LiteralPath $targetDir) {
        Remove-Item -LiteralPath $targetDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
    Copy-Item -Path (Join-Path $payloadFolder "*") -Destination $targetDir -Recurse -Force

    $checkFiles = @(
        (Join-Path $destRoot "BimTranslate.addin"),
        (Join-Path $destRoot "BimTranslate.Shuwei.json"),
        (Join-Path $targetDir "BimTranslate.Shuwei.dll"),
        (Join-Path $targetDir "glossary.tsv")
    )
    $allOk = $true
    foreach ($file in $checkFiles) {
        if (Test-Path -LiteralPath $file -PathType Leaf) {
            Write-Host ("  [OK] " + $file) -ForegroundColor Green
        } else {
            Write-Host ("  [缺失] " + $file) -ForegroundColor Red
            $allOk = $false
        }
    }

    if (-not $allOk) {
        Write-Host "部署校验失败，请检查目录写入权限。" -ForegroundColor Red
        exit 5
    }

    Write-Host ""
    Write-Host "部署成功！" -ForegroundColor Green
    Write-Host "下一步：" -ForegroundColor Cyan
    Write-Host "  1. 启动数维建筑（AppGarch.exe），打开一个项目；"
    Write-Host "  2. 在顶部“工具”页签找到“图纸翻译”面板；"
    Write-Host "  3. 点击“图纸一键翻译”，勾选图纸并选择语言、颜色、字体、右侧/下侧；"
    Write-Host "  4. 点击“一键翻译”，完成后查看统计弹窗。"
    Write-Host ""
    Write-Host "如需卸载，双击本目录下的 uninstall_shuwei.bat 即可。" -ForegroundColor DarkGray
    exit 0
}
catch {
    Write-Host ("部署失败：" + $_.Exception.Message) -ForegroundColor Red
    exit 1
}
