param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
Set-Location $Root

if (-not (Test-Path "third_party/shuwei/Glodon.Gap.DB.dll") -or -not (Test-Path "third_party/shuwei/Glodon.Gap.UI.dll")) {
    Write-Host "[0/6] 未找到数维 SDK 引用，自动拉取..."
    & "$PSScriptRoot/fetch-shuwei-sdk.ps1"
}

Write-Host "[1/6] 还原 NuGet 包..."
dotnet restore BIMOnClickTranslate.sln

Write-Host "[2/6] 编译 $Configuration ..."
dotnet build BIMOnClickTranslate.sln -c $Configuration --no-restore

Write-Host "[3/6] 运行自动化测试..."
dotnet test tests/BimTranslate.Core.Tests/BimTranslate.Core.Tests.csproj -c $Configuration --no-build

Write-Host "[4/6] 整理双平台输出..."
if (Test-Path "artifacts") { Remove-Item "artifacts" -Recurse -Force }
New-Item -ItemType Directory -Path "artifacts/revit" | Out-Null
New-Item -ItemType Directory -Path "artifacts/shuwei/BimTranslate.Shuwei" | Out-Null

$revitOut = "src/BimTranslate.Revit/bin/x64/$Configuration/net48"
if (-not (Test-Path $revitOut)) { $revitOut = "src/BimTranslate.Revit/bin/$Configuration/net472" }
$shuweiOut = "src/BimTranslate.Shuwei/bin/x64/$Configuration/net472"
if (-not (Test-Path $shuweiOut)) { $shuweiOut = "src/BimTranslate.Shuwei/bin/$Configuration/net472" }

Copy-Item "$revitOut/BimTranslate.Revit.dll", "$revitOut/BimTranslate.addin", "$revitOut/glossary.tsv" "artifacts/revit/"
Copy-Item "docs/USER_GUIDE.md" "artifacts/revit/"

Copy-Item "$shuweiOut/BimTranslate.addin", "$shuweiOut/BimTranslate.Shuwei.json" "artifacts/shuwei/"
Copy-Item "$shuweiOut/BimTranslate.Shuwei.dll", "$shuweiOut/glossary.tsv" "artifacts/shuwei/BimTranslate.Shuwei/"
Copy-Item "docs/USER_GUIDE.md" "artifacts/shuwei/BimTranslate.Shuwei/"

Write-Host "[5/6] 生成发布压缩包与数维一键部署包..."
python scripts/package.py

Write-Host "[6/6] 校验产物..."
python scripts/verify_artifacts.py

Write-Host "构建、测试与打包完成。产物位于 artifacts/ 与 artifacts/BIMOnClickTranslate-v1.0.1.zip"