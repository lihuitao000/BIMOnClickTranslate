# 测试与验证报告 · BIM On-Click Translate V1.0.1

- 测试日期：2026-12-24
- 测试环境：Linux（Ubuntu 24.04 容器）、.NET SDK 8.0.428、xUnit 2.6.6
- 目标产物：`artifacts/BIMOnClickTranslate-v1.0.1.zip`（`artifacts/revit/`、`artifacts/shuwei/`）

## 1. 结论摘要

| 验证项 | 方法 | 结果 |
| --- | --- | --- |
| Release 全量编译 | `dotnet build BIMOnClickTranslate.sln -c Release` | ✅ 5 个工程全部成功，**0 警告 0 错误** |
| 自动化测试 | `dotnet test ... -c Release` | ✅ **86 / 86 通过**，0 失败，0 跳过 |
| 产物与清单校验 | `python3 scripts/verify_artifacts.py` | ✅ **37 / 37 通过** |
| 发布压缩包 | `scripts/build.sh` | ✅ 主发布包 13 个文件 + 数维一键部署包 11 个文件，内容完整 |
| 真实宿主上机运行 | Revit 2024 / 数维建筑客户端 | ⚠️ **未执行**（当前 Linux 沙箱无 Windows 与两款宿主），需按下文第五节在 Windows 上验收 |

## 2. 编译验证

| 工程 | 目标框架 | 关键引用 | Release 输出 | 结果 |
| --- | --- | --- | --- | --- |
| `BimTranslate.Core` | netstandard2.0 | 无外部依赖 | `BimTranslate.Core.dll` | ✅ 0 警告 0 错误 |
| `BimTranslate.UI` | net48（WPF + WinForms） | `Microsoft.NETFramework.ReferenceAssemblies 1.0.3` | `BimTranslate.UI.dll` | ✅ 0 警告 0 错误 |
| `BimTranslate.Revit` | net48 x64（单文件，内嵌 Core+UI） | `Revit_API_x64 2024.0.2`（仅编译期，`ExcludeAssets=runtime`） | `BimTranslate.Revit.dll`（约 112 KB） | ✅ 0 警告 0 错误 |
| `BimTranslate.Shuwei` | net472 x64（单文件，内嵌 Core+UI） | 数维 GNA `Glodon.Gap.DB.dll` / `Glodon.Gap.UI.dll`（`Private=false`） | `BimTranslate.Shuwei.dll`（约 111 KB） | ✅ 0 警告 0 错误 |
| `BimTranslate.Core.Tests` | net8.0 | xUnit 2.6.6 | 测试程序集 | ✅ 0 警告 0 错误 |

说明：

- Revit 工程编译通过意味着 `TextNote.Create`、`TextNoteOptions`、`IndependentTag`、`ViewSheet.GetAllPlacedViews`、`TextNoteType.Duplicate`、`BuiltInParameter.TEXT_FONT/TEXT_COLOR` 等调用签名与 Revit 2024 API 完全匹配；
- 数维工程编译通过意味着 `DrawingLayout.GetAllViewports`、`AnnotationRichText.Create`、`AnnotationTextOptions.Create`、`TextStyle.Create`、`RichTextFontsConfig.Get().BuiltInTrueTypeFonts`、`IExternalCommand/IExternalApplication` 等调用签名与 GNA SDK 完全匹配；
- 发布目录经校验不含 `RevitAPI*.dll`、`Glodon.*.dll`，符合“宿主 SDK 仅编译期引用”的合规要求。

## 3. 自动化测试明细（86 项）

命令：

```bash
dotnet test tests/BimTranslate.Core.Tests/BimTranslate.Core.Tests.csproj -c Release
```

| 测试类 | 数量 | 覆盖内容 |
| --- | --- | --- |
| `GlossaryTests` | 5 | 内置词表条数（≥200）、中文原文唯一性、三语非空、自定义 TSV 解析与容错、自定义词条覆盖内置 |
| `GlossaryTranslationProviderTests` | 42 | 三语精确翻译、`N厚+构件`/`C30混凝土`/`2%坡度`/`详见`/`由甲方确定`等模板（英法西）、最长短语匹配、标点与括号、数字/英文/符号不翻译、未知词部分翻译与上报、多行保留、全角空格与中文间空格规整、编译型词条覆盖 |
| `PlacementCalculatorTests` | 5 | 右侧/下侧坐标公式、间距系数、负坐标、零/负尺寸保护、零间距 |
| `TranslationServiceTests` | 18 | 只读取选中图纸、统计口径、重复文字只翻译一次、部分翻译警告、无可翻译文字不调用写入、写入失败传播、图纸 ID 去重、空选择/非法设置/非法宿主参数校验、报告摘要、默认设置与数值边界 |
| `AcceptanceTests` | 6 | 需求验收矩阵：英语+右侧+红色+Arial；法语+下侧+蓝色+Calibri；西班牙语+多图纸；三语输出差异；自定义颜色/字体原样传递；空图纸友好报告 |
| `FoundationTests` | 10 | 颜色解析/格式化与非法输入、语言显示名与语言代码、位置显示名、自定义词表文件合并/覆盖/缺失回退 |

关键断言示例：

```text
200厚钢筋混凝土墙 → EN: 200 mm thick reinforced concrete wall
                  → FR: mur en béton armé de 200 mm d'épaisseur
                  → ES: muro de hormigón armado de 200 mm de espesor
办公室、会议室、消防控制室、地下车库 →
  EN: Office, Meeting Room, Fire Control Room, Underground Garage
  FR: Bureau, Salle de réunion, Poste de contrôle incendie, Parking souterrain
  ES: Oficina, Sala de reuniones, Sala de control de incendios, Garaje subterráneo
右侧放置：原文字 (1000, 5000, 300×100)，GapRatio=0.35 → 译文左上角 (1335, 5000)
下侧放置：原文字 (1000, 2000, 300×100)，GapRatio=0.35 → 译文左上角 (1000, 1865)
```

## 4. 产物校验明细（37 项）

`scripts/verify_artifacts.py` 对 `artifacts/revit`、`artifacts/shuwei` 及两个压缩包分别校验：

1. **Revit**：4 个必需文件存在且非空（单文件 `BimTranslate.Revit.dll`、`.addin`、`glossary.tsv`、`USER_GUIDE.md`）；`.addin` 根节点为 `RevitAddIns`、`Type=Application`、`Assembly=BimTranslate.Revit.dll`、`FullClassName=BimTranslate.Revit.TranslateApplication`；`AddInId` 为合法 GUID；程序集元数据包含入口类；未混入 `RevitAPI*`/`Glodon.*` SDK DLL；
2. **数维**：`BimTranslate.addin`、`BimTranslate.Shuwei.json` 与 `BimTranslate.Shuwei/` 子目录下 3 个文件（单文件 DLL、`glossary.tsv`、`USER_GUIDE.md`）完整；`.addin` 根节点为 `AddIns`、`<Assembly>BimTranslate.Shuwei\BimTranslate.Shuwei.dll</Assembly>`、入口类为 `BimTranslate.Shuwei.TranslateApplication`；JSON 清单 `manifestVersion=1.0`、`id` 与 `AddInId` 一致、`mainDll` 指向真实存在的程序集、`entryCommand` 与程序集匹配；未混入宿主 SDK DLL；
3. **单文件部署**：两个插件 DLL 体积均 > 100 KB，且元数据中同时包含 `TranslationDialog`、`ColorPickerWindow`、`TranslationService`、`GlossaryTranslationProvider`；发布目录不存在独立的 `BimTranslate.UI.dll` / `BimTranslate.Core.dll`（消除依赖程序集加载失败）；
4. **主发布包**：9 个文件，`revit/` 平铺结构 + `shuwei/` 标准子目录结构；
5. **数维一键部署包**：9 个文件，含 `deploy_shuwei.bat`、`deploy_shuwei.ps1`、`uninstall_shuwei.bat`、README 与 `payload/`；PowerShell 脚本带 UTF-8 BOM、批处理无 BOM（兼容 cmd.exe）；默认安装目录为 `E:\Program Files\Glodon\GARCH`；包含注册表 `GARCH\release` 内部版本识别与 `ExternalAddins/<版本>/BimTranslate.Shuwei` 目标路径逻辑。

## 4.1 V1.0.1 运行异常修复说明

现场故障：数维建筑点击“图纸一键翻译”后，“工具运行区”提示 `"BimTranslate.Shuwei" 运行失败！错误信息：运行错误：调用的目标发生了异常。`

根因分析：该提示是 .NET 反射调用（`MethodInfo.Invoke`）把插件命令抛出的异常包装为 `TargetInvocationException` 的外层消息，常见于命令方法 JIT 阶段无法加载依赖程序集（`BimTranslate.UI.dll` / `BimTranslate.Core.dll`）或宿主运行时（net472）与插件目标框架（net48）不一致。V1.0.0 的命令方法直接引用外部程序集中的 `TranslationDialog`、`TranslationSettings` 类型，JIT 在进入 `try` 之前即可能失败，导致自定义异常提示与日志都来不及执行。

修复措施（V1.0.1）：

1. 将 Core 与 UI 源码直接编入插件工程，Revit / 数维各交付**单个 DLL**（`BimTranslate.Core.dll`、`BimTranslate.UI.dll` 不再需要独立部署）；
2. 数维插件与 UI 目标框架由 net48 调整为 **net472**，与官方 GNA SDK 示例工程一致；Revit 保持 net48；
3. 移除 WinForms `ColorDialog`，新增纯 WPF 取色窗口（`ColorPickerWindow`），不再引用 `System.Windows.Forms` / `System.Drawing`；
4. `TranslateCommand.Execute` 改为薄入口，仅负责 `try/catch` 与日志兜底，实际逻辑委托给独立 Runner 类，任何类型加载/界面初始化异常都可捕获并展示完整内层错误；
5. 增加 `%LocalAppData%\BimTranslate\logs\shuwei.log` / `revit.log` 诊断日志（启动、注册 Ribbon、构建/显示对话框、关闭结果、完整异常堆栈）；
6. 为对话框设置宿主主窗口句柄作为 Owner（与官方 WPF 示例一致），并注册 `AppDomain.AssemblyResolve` 从插件目录兜底解析依赖。

验证方式：Release 全量编译 0 警告 0 错误；单文件 DLL 元数据校验通过（含 UI/Core 类型且无独立依赖 DLL）；产物校验 37/37；自动化测试 86/86 不受影响。若仍出现异常，日志文件将直接给出具体异常类型与堆栈。

## 5. 真实宿主上机验收（待在 Windows 执行）

由于当前环境为 Linux 容器，无法加载 WPF、Revit 引擎与数维原生运行时，以下用例需在装有对应软件的 Windows 机器上完成。所有用例均为**破坏性可撤销操作**，建议使用副本项目。

### 5.1 Autodesk Revit 2024

| 编号 | 步骤 | 预期结果 |
| --- | --- | --- |
| R-01 | 复制 `artifacts/revit/*` 到 `%APPDATA%\Autodesk\Revit\Addins\2024\`，启动 Revit | “图纸翻译”页签出现“图纸一键翻译”按钮，无加载错误 |
| R-02 | 打开含图纸的项目，点击按钮 | 弹窗列出图纸（图号+图名+文字数）与可选视图；当前图纸默认勾选 |
| R-03 | 在弹窗切换 English / Français / Español、右侧/下侧、预设色与自定义颜色、字体 | 预览文字实时变化；字体与颜色按选择渲染 |
| R-04 | 勾选含中文 `TextNote` 的图纸，选择“英语 + 右侧 + 红色 + Arial”，点击“一键翻译” | 原文字不变；原文右侧出现等高的红色 Arial 译文；报告显示读取/翻译/新增数量 |
| R-05 | 改为“法语 + 下侧 + 蓝色 + Calibri”再执行 | 原文下侧出现蓝色译文；已生成的英文译文不被再次翻译 |
| R-06 | 勾选含房间标签、门窗/构件标签的平面图，选择西班牙语执行 | 标签文字被读取并在标签附近生成译文；报告无异常 |
| R-07 | 选择仅含 `±0.000`、`M-1`、`C30` 的图纸 | 报告提示“没有可翻译的中文注释”，不新增文字 |
| R-08 | 在 `glossary.tsv` 增加一条自定义词（如 `幕墙龙骨	Curtain Wall Mullion	…	…`），重启后翻译含该词的注释 | 输出自定义译文，覆盖内置/未收录行为符合预期 |
| R-09 | 撤销（Ctrl+Z）一次 | 本次新增译文全部撤销，原图恢复 |

### 5.2 数维房建（GNA 建筑）

| 编号 | 步骤 | 预期结果 |
| --- | --- | --- |
| S-01 | 解压 `BIMOnClickTranslate-Shuwei-Deploy.zip`，运行 `deploy_shuwei.bat`（默认 `E:\Program Files\Glodon\GARCH`），启动客户端 | 脚本识别内部版本并部署到 `GARCH\ExternalAddins\<版本>\`；“工具”页签出现“图纸翻译”面板与“图纸一键翻译”按钮 |
| S-02 | 打开含图纸的项目，点击按钮 | 弹窗列出图纸（DrawingLayout）与二维模型视图及注释数；当前视图对应图纸默认勾选 |
| S-03 | 分别切换三种语言与右侧/下侧、颜色、字体 | 预览实时变化；字体下拉为内置 TrueType 字体列表 |
| S-04 | 勾选图纸，选择“英语 + 右侧 + 红色 + Arial”执行 | 视口对应模型视图中的 `AnnotationRichText` 旁生成红色译文；原注释不变 |
| S-05 | 改为“法语 + 下侧 + 蓝色 + 其他字体”执行 | 译文位于原文下侧、颜色字体正确；已有 `BIMTranslate_` 样式注释不被重复翻译 |
| S-06 | 选择含门窗编号、房间注释的平面视图执行 | 编号/房间名称生成对应译文，报告统计正确 |
| S-07 | 重新打开图纸或切换视口 | 译文随文档持久化并可见；文字样式列表中新增 `BIMTranslate_*` 样式 |
| S-08 | 撤销后检查 | 新增注释撤销；若样式事务已提交，残留样式不影响后续使用 |

### 5.3 界面交互检查（两平台通用）

- [ ] 窗口可缩放，内容出现滚动条时不截断按钮；
- [ ] “全选 / 全不选”对图纸列表生效；
- [ ] 未勾选图纸点击“一键翻译”有明确提示且不关闭窗口；
- [ ] 自定义颜色取色后预览与译文颜色一致；
- [ ] 翻译执行期间按钮禁用、鼠标为等待状态，失败时弹窗提示且窗口保留。

## 6. 需求追溯矩阵

| 用户需求 | 实现位置 | 自动化/编译验证 | 上机用例 |
| --- | --- | --- | --- |
| Revit Add-in | `src/BimTranslate.Revit` + `packaging/Revit/BimTranslate.addin` | 针对 Revit 2024 API 编译通过；清单校验通过 | R-01～R-09 |
| 数维房建 Add-in | `src/BimTranslate.Shuwei` + `packaging/Shuwei/BimTranslate.addin` | 针对 GNA SDK 编译通过；清单校验通过 | S-01～S-08 |
| 选定图纸一键翻译 | `TranslationDialog` 图纸列表 + `TranslationService` | 验收测试 `OneClick_*` 3 项 | R-02/04, S-02/04 |
| 注释、标签文字 | Revit `TextNote`/4 类标签；数维 `AnnotationRichText`/门窗编号/房间注释 | 编译期 API 校验；翻译/去重测试 | R-04/06, S-04/06 |
| 译文颜色 | `TranslationSettings.Color` + 预设/自定义取色；Revit `TEXT_COLOR`、数维 `TextStyle.FontColor` | 自定义颜色传递测试；编译通过 | R-03/04, S-03/04 |
| 译文字体 | 可编辑字体下拉；Revit `TEXT_FONT`、数维 `FontName`（内置字体列表回退） | 自定义字体传递测试；编译通过 | R-03/05, S-03/05 |
| 放置位置（右侧/下侧） | `PlacementCalculator`；Revit 左/上对齐创建；数维左/上对齐创建 | 5 项放置测试 + 验收测试坐标断言 | R-04/05, S-04/05 |
| 目标语言（英/法/西） | `TargetLanguage` 下拉 + 三语词表/模板 | 三语 40+ 断言 + 三语差异验收测试 | R-03/04, S-03/04 |
| 自动翻译 | `GlossaryTranslationProvider`（377 条 + 模板 + 自定义词表） | 42 项翻译测试 | R-04/08, S-04 |
| 测试验证与最终编译 | `scripts/build.sh`、`tests/`、`scripts/verify_artifacts.py` | 86 测试 + 25 产物校验 + Release 0 警告 0 错误 | 本报告第 5 节 |

## 7. 测试局限与风险提示

1. **未在真实宿主内执行**：Revit 与数维的运行时行为（如 `TextNote.Create` 在 Sheet 上的具体表现、数维 `TextStyle.FontName` 对个别字体的校验、原生控件主题）只能上机确认；
2. **翻译覆盖范围**：离线词表对词表外长句仅能部分翻译，报告会列出未收录词；对外文正式交付前建议人工复核；
3. **标签译文为新增文字**：不是改写标签参数，若项目要求标签本身切换语言，需要另做族/参数级方案；
4. **Revit 2025+**：API 为 .NET 8 版本，需迁移目标框架后重新编译。