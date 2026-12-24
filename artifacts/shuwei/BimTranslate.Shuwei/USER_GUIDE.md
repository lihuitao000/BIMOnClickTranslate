# 图纸一键翻译 · 使用指南

## 一、功能简介

“图纸一键翻译（BIM On-Click Translate）”是一款同时支持 **Autodesk Revit** 与 **广联达数维房建（GNA）** 的插件。在选定图纸后，一键把图纸中的文字注释、标签等翻译为 **英语 / 法语 / 西班牙语**，并将译文作为新文字自动放置在原文的 **右侧** 或 **下侧**，不修改原文。

界面中可交互设置：

- **目标语言**：English（英语）/ Français（法语）/ Español（西班牙语）；
- **放置位置**：右侧 / 下侧；
- **译文颜色**：8 种预设色，或通过“自定义颜色…”选择任意 RGB 颜色；
- **译文字体**：下拉选择或手动输入字体名称（如 Arial、Calibri、Times New Roman）。

## 二、Revit 中的使用

1. 启动 Revit（2020–2024，64 位），打开项目；
2. 切换到“图纸翻译”页签，点击“图纸一键翻译”；
3. 在弹窗中勾选图纸（Sheet，自动包含图纸上放置的全部视图）或单个视图（平面、天花、立面、剖面、详图、绘图视图）；
4. 选择目标语言、放置位置、字体与颜色，可在“效果预览”中查看示例；
5. 点击“一键翻译”，完成后弹出统计报告。

支持的文字类型：

- 文字注释 `TextNote`；
- 独立标签 `IndependentTag`（如构件标签、多类别标签）；
- 房间标签 `RoomTag`、面积标签 `AreaTag`、空间标签 `SpaceTag`。

译文通过专用文字类型 `BIMTranslate_<语言>_<字体>_<颜色>` 写入；再次运行时会自动跳过插件生成的译文，避免重复翻译。

## 三、数维房建中的使用

1. 启动数维建筑设计（GNA 建筑专业），打开项目；
2. 在“工具”页签的“图纸翻译”面板中点击“图纸一键翻译”；
3. 在弹窗中勾选图纸（DrawingLayout，自动包含其视口引用的模型视图）或二维模型视图；
4. 设置目标语言、放置位置、字体与颜色并点击“一键翻译”。

支持的文字类型：

- 富文本注释 `AnnotationRichText`（最常用的可编辑注释）；
- 门窗编号 `DoorWindowNumberAnnotation`（读取编号文字并在旁边生成译文）；
- 房间注释 `RoomAnnotation`（读取房间名称并在旁边生成译文）。

译文使用专用文字样式 `BIMTranslate_<语言>_<字体>_<颜色>` 创建；字体自动匹配数维内置 TrueType 字体列表，找不到指定字体时回退到 Arial 或列表首个字体。

## 四、翻译说明

- 内置 377 条建筑专业三语词条，覆盖图纸说明、房间名称、墙体构件、材料、结构、机电、消防、门窗及常见批注；
- 支持“数字+厚+构件”“C30混凝土”“2%坡度”“详见建施-01”“由甲方确定/由专业厂家深化/现场确定”等标注模板；
- 数字、拉丁字母、图号、标高、门窗编号等保持不变；例如“±0.000”“C30”“M-1”不会被当作待翻译文字；
- 未收录的中文词汇保留原文并在报告中提示，可在插件目录的 `glossary.tsv` 中补充自定义词条（UTF-8、制表符分隔四列，`#` 开头为注释）；
- 同一段文字在多个位置出现时只翻译一次、逐处生成译文。

## 五、安装

### Revit

将 `artifacts/revit/` 目录整体复制到：
`%APPDATA%\Autodesk\Revit\Addins\2024\`（其他版本放入对应年份目录，如 `2023`）。
确保 `BimTranslate.addin`、`BimTranslate.Revit.dll`、`BimTranslate.UI.dll`、`BimTranslate.Core.dll` 位于同一目录。

### 数维房建

**方式一（推荐）：一键部署脚本**

1. 完全退出数维建筑（`AppGarch.exe`）；
2. 解压 `artifacts/BIMOnClickTranslate-Shuwei-Deploy.zip`；
3. 双击 `deploy_shuwei.bat`（自动请求管理员权限）。脚本读取注册表 `HKLM\SOFTWARE\Glodon\GARCH\release\0.x` 的 `Version`（例如 `0.41.0000.0003` → 内部版本 `410000`），部署到：
   `E:\Program Files\Glodon\GARCH\ExternalAddins\<内部版本号>\`
   如安装目录不同，可用参数指定：`deploy_shuwei.ps1 -InstallDir "D:\...\GARCH" -Version 410000`。

**方式二：手动复制**

在 `E:\Program Files\Glodon\GARCH\ExternalAddins\<内部版本号>\` 下保持如下结构（`artifacts/shuwei/` 已按此结构组织）：

```text
ExternalAddins/<内部版本号>/
├─ BimTranslate.addin                 （<Assembly>BimTranslate.Shuwei\BimTranslate.Shuwei.dll</Assembly>）
├─ BimTranslate.Shuwei.json
└─ BimTranslate.Shuwei/
   ├─ BimTranslate.Shuwei.dll         （单文件，已内置界面与翻译核心）
   ├─ glossary.tsv
   └─ USER_GUIDE.md
```

卸载：完全退出数维建筑后双击 `uninstall_shuwei.bat`。

## 六、注意事项

- 当前版本的自动翻译为**离线建筑词表 + 标注模板**，不联网、不上传图纸内容；若需要开放式机器翻译，可在 `ITranslationProvider` 接口上扩展在线翻译提供者；
- 译文为独立的新建文字，不会覆盖或改动原图文字；
- 若所选图纸中文字全部是数字/英文/符号，报告会提示“没有可翻译的中文注释”；
- 首次运行建议在测试项目上验证字体与颜色效果，确认后再用于正式出图；
- 若运行异常，请查看 `%LocalAppData%\BimTranslate\logs\shuwei.log`（Revit 为 `revit.log`），其中记录了异常类型、堆栈与发生阶段，可直接反馈给开发排查。