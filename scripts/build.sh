#!/usr/bin/env bash
# 构建、测试并打包 Revit 与数维房建双平台插件，同时生成数维一键部署包。
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1

if [ ! -f "third_party/shuwei/Glodon.Gap.DB.dll" ] || [ ! -f "third_party/shuwei/Glodon.Gap.UI.dll" ]; then
  echo "[0/6] 未找到数维 SDK 引用，自动拉取..."
  bash scripts/fetch-shuwei-sdk.sh
fi

echo "[1/6] 还原 NuGet 包..."
dotnet restore BIMOnClickTranslate.sln

echo "[2/6] 编译 Release（Core / UI / Revit / Shuwei / Tests）..."
dotnet build BIMOnClickTranslate.sln -c Release --no-restore

echo "[3/6] 运行自动化测试..."
dotnet test tests/BimTranslate.Core.Tests/BimTranslate.Core.Tests.csproj -c Release --no-build

echo "[4/6] 整理双平台输出..."
rm -rf artifacts/revit artifacts/shuwei artifacts/deploy_shuwei
rm -f artifacts/BIMOnClickTranslate-v1.0.1.zip artifacts/BIMOnClickTranslate-Shuwei-Deploy.zip
mkdir -p artifacts/revit artifacts/shuwei/BimTranslate.Shuwei

REVIT_OUT="src/BimTranslate.Revit/bin/x64/Release/net48"
SHUWEI_OUT="src/BimTranslate.Shuwei/bin/x64/Release/net472"
[ -d "$REVIT_OUT" ] || REVIT_OUT="src/BimTranslate.Revit/bin/Release/net48"
[ -d "$SHUWEI_OUT" ] || SHUWEI_OUT="src/BimTranslate.Shuwei/bin/Release/net48"

# Revit：清单与 DLL 同目录（Revit 标准部署方式）
cp "$REVIT_OUT/BimTranslate.Revit.dll" "$REVIT_OUT/BimTranslate.addin" "$REVIT_OUT/glossary.tsv" artifacts/revit/
cp docs/USER_GUIDE.md artifacts/revit/

# 数维：清单 + JSON 位于 AddIns 根，程序集位于 BimTranslate.Shuwei 子目录（官方示例约定）
cp "$SHUWEI_OUT/BimTranslate.addin" "$SHUWEI_OUT/BimTranslate.Shuwei.json" artifacts/shuwei/
cp "$SHUWEI_OUT/BimTranslate.Shuwei.dll" "$SHUWEI_OUT/glossary.tsv" artifacts/shuwei/BimTranslate.Shuwei/
cp docs/USER_GUIDE.md artifacts/shuwei/BimTranslate.Shuwei/

echo "[5/6] 生成发布压缩包与数维一键部署包..."
python3 scripts/package.py

echo "[6/6] 校验产物..."
python3 scripts/verify_artifacts.py

echo "构建、测试与打包全部完成。"
