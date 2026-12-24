# 图纸一键翻译 · BIM On-Click Translate

面向 **Autodesk Revit** 与 **广联达数维房建（GNA 建筑）** 双平台的 Add-in 插件：在宿主中选定图纸后，一键把图纸里的文字注释、标签等翻译为 **英语 / 法语 / 西班牙语**，并将译文自动排布在原文的 **右侧** 或 **下侧**。用户可在界面中交互选择译文 **颜色**、**字体**、**放置位置** 与 **目标语言**。

> 版本：V1.0.1 · 编译产物：`artifacts/BIMOnClickTranslate-v1.0.1.zip`

## 功能清单

| 需求 | 实现 |
| --- | --- |
| Revit + 数维房建双平台 Add-in | `BimTranslate.Revit`（net48 x64，Revit 2024 API）与 `BimTranslate.Shuwei`（net48 x64，数维 GNA DB/UI SDK），共用 Core 与 WPF 界面 |
| 根据用户选定图纸一键翻译 | 弹窗列出图纸与视图（带文字数量），默认勾选当前图纸；Revit 的图纸（Sheet）自动展开其上的全部视图，数维图纸（DrawingLayout）自动展开其视口引用的模型视图 |
| 翻译注释、标签等文字 | Revit：`TextNote`、`IndependentTag`、`RoomTag`、`AreaTag`、`SpaceTag`；数维：`AnnotationRichText`、`DoorWindowNumberAnnotation`、`RoomAnnotation` |
| 交互选择译文颜色 | 8 种预设色 + “自定义颜色…”任意 RGB 取色，实时预览 |
| 交互选择译文字体 | 下拉选择或手动输入字体；Revit 读取系统字体，数维读取内置 TrueType 字体并自动回退 |
| 放置位置（右侧 / 下侧） | 单选项；按原文包围盒与字高计算间距，右侧贴右边、下侧贴底边 |
| 手动选择目标语言 | English（英语）/ Français（法语）/ Español（西班牙语） |
| 自动翻译 | 内置 377 条建筑专业三语词表 + 最长短语匹配 + 标注模板（厚度/强度/坡度/详见/甲方确定等）；支持 `glossary.tsv` 自定义词表；纯离线、不上传图纸 |
| 测试验证与最终编译 | 86 项自动化测试全部通过；Release 0 警告 0 错误；37 项产物校验通过 |

## 目录结构

```text
BIMOnClickTranslate/
├─ BIMOnClickTranslate.sln
├─ Directory.Build.props
├─ src/
│  ├─ BimTranslate.Core/            netstandard2.0：模型、翻译器、词表、放置算法、编排服务、宿主接口
│  ├─ BimTranslate.UI/              net48 WPF：交互对话框（语言/颜色/字体/位置/图纸/预览/报告）
│  ├─ BimTranslate.Revit/           net48 x64：Revit 适配器、Ribbon、ExternalCommand、.addin
│  └─ BimTranslate.Shuwei/          net48 x64：数维 GNA 适配器、工作区按钮、IExternalCommand、.addin
├─ tests/BimTranslate.Core.Tests/   net8.0 xUnit：词表、翻译、放置、服务、验收矩阵
├─ packaging/                       Revit / Shuwei 的 .addin 清单与 glossary.tsv 模板
├─ scripts/                         build.sh、verify_artifacts.py
├─ docs/                            USER_GUIDE.md、ARCHITECTURE.md、TEST_REPORT.md
├─ third_party/shuwei/              数维 SDK 编译期引用（不进入发布包，遵循官方使用声明）
└─ artifacts/                       Release 产物与发布压缩包
```

## 快速开始（Linux / macOS / WSL / Windows）

环境要求：.NET SDK 8.0+；Linux 上交叉编译 net48 WPF 需联网还原 `Microsoft.NETFramework.ReferenceAssemblies` 与 `Revit_API_x64` 包。

数维 SDK 引用程序集不纳入仓库，首次构建会自动执行 `scripts/fetch-shuwei-sdk.sh`（Windows 为 `fetch-shuwei-sdk.ps1`）从官方 gnova 仓库拉取到 `third_party/shuwei/`；也可手动放置。

```bash
bash scripts/build.sh
```

该脚本依次执行：还原 → Release 编译全部 5 个工程 → 运行 86 项测试 → 整理 `artifacts/revit` 与 `artifacts/shuwei` → 生成 `BIMOnClickTranslate-v1.0.1.zip` 与数维一键部署包 `BIMOnClickTranslate-Shuwei-Deploy.zip` → 执行 37 项产物校验。

仅编译或仅测试：

```bash
dotnet build BIMOnClickTranslate.sln -c Release
dotnet test tests/BimTranslate.Core.Tests/BimTranslate.Core.Tests.csproj -c Release
```

## 安装与使用

- **Revit 2024**：将 `artifacts/revit/` 下全部文件复制到 `%APPDATA%\Autodesk\Revit\Addins\2024\`，启动 Revit 后进入“图纸翻译”页签，点击“图纸一键翻译”。
- **数维房建（GNA 建筑）**：运行 `artifacts/BIMOnClickTranslate-Shuwei-Deploy.zip` 解压后的 `deploy_shuwei.bat`，脚本会自动读取注册表内部版本并部署到 `E:\Program Files\Glodon\GARCH\ExternalAddins\<内部版本号>\`；也可手动将 `artifacts/shuwei/` 下 `BimTranslate.addin`、`BimTranslate.Shuwei.json` 与 `BimTranslate.Shuwei\` 子目录复制到 `ExternalAddins\<内部版本号>\`。启动后在“工具”页签 →“图纸翻译”面板点击“图纸一键翻译”。

详细操作见 [docs/USER_GUIDE.md](docs/USER_GUIDE.md)。

## 设计要点

- **双平台共享一套核心**：`ITranslationHost` 抽象只暴露“列图纸、读文字、取字体、写译文”，翻译、去重、放置、统计、报告全部在 `BimTranslate.Core` 中完成，两个适配器只处理宿主 API 与事务。
- **不修改原文**：译文以新建文字（Revit `TextNote` / 数维 `AnnotationRichText`）写入，专用样式名以 `BIMTranslate_` 开头，重复运行自动跳过已生成译文，避免递归翻译。
- **可预测的放置**：以原文左上角为基准，右侧 `x + width + 0.35×height`，下侧 `y − height − 0.35×height`（Y 轴向上，Revit 与数维一致）。
- **离线隐私安全**：默认翻译不联网；可通过 `ITranslationProvider` 扩展在线/大模型翻译，不影响宿主适配层。
- **单文件交付（V1.0.1）**：Core 与 UI 源码直接编入插件工程，每个平台仅一个 DLL；数维目标 net472（与官方示例一致），避免宿主加载依赖程序集失败导致“调用的目标发生了异常”。

更多细节见 [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)。

## 验证状态（如实说明）

| 项目 | 结果 |
| --- | --- |
| Release 编译（Core / UI / Revit / Shuwei） | ✅ 成功，0 警告 0 错误（Revit 针对 `Revit_API_x64 2024.0.2`；数维针对 GNA `Glodon.Gap.DB/UI.dll`） |
| 自动化测试（net8.0） | ✅ 86 / 86 通过 |
| 产物校验 | ✅ 37 / 37 通过 |
| 真实 Revit / 数维宿主内运行 | ⚠️ 未在本次 Linux 沙箱执行：沙箱无 Windows、无 Revit 与数维客户端。已通过真实 SDK 编译校验与假宿主集成测试；上机验收步骤见 [docs/TEST_REPORT.md](docs/TEST_REPORT.md) 第五节 |

## 许可与合规

- Revit API 程序集通过 NuGet `Revit_API_x64` 仅编译期引用，不随插件分发；
- 数维 SDK 程序集位于 `third_party/shuwei/`，仅编译期引用，不进入 `artifacts/` 与发布压缩包，使用须遵守《数维房建 SDK 使用声明》并取得产品授权。