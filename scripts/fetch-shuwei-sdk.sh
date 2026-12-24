#!/usr/bin/env bash
# 拉取数维房建 GNA 编译期引用程序集（Glodon.Gap.DB.dll / Glodon.Gap.UI.dll）与使用声明。
# 来源：https://gitee.com/glodon/gnovalab （SDK/GNA/.NET/Samples/ThirdParty/Glodon）
# 这些 DLL 属于官方 SDK，不纳入本仓库版本管理，仅用于本地编译。
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DEST="$ROOT/third_party/shuwei"
BASE="https://gitee.com/glodon/gnovalab/raw/master/SDK/GNA/.NET/Samples/ThirdParty/Glodon"
mkdir -p "$DEST"

for name in Glodon.Gap.DB.dll Glodon.Gap.UI.dll; do
  if [ ! -f "$DEST/$name" ]; then
    echo "[fetch-sdk] 下载 $name ..."
    curl -fL --retry 3 --retry-delay 2 -o "$DEST/$name" "$BASE/$name"
  else
    echo "[fetch-sdk] 已存在 $DEST/$name"
  fi
done

if [ ! -f "$DEST/使用声明.md" ]; then
  curl -fsSL -o "$DEST/使用声明.md" "https://gitee.com/glodon/gnovalab/raw/master/SDK/使用声明.md" || true
fi
echo "[fetch-sdk] 数维 SDK 引用就绪：$DEST"
