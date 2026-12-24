# 架构设计 · BIM On-Click Translate

## 1. 分层与依赖

```text
┌──────────────────────────────┐   ┌──────────────────────────────┐
│  BimTranslate.Revit (net48)  │   │ BimTranslate.Shuwei (net48)  │
│  TranslateApplication        │   │ TranslateApplication         │
│  TranslateCommand            │   │ TranslateCommand             │
│  RevitTranslationHost ───────┼───┤ ShuweiTranslationHost        │
│  (Revit 2024 API)            │   │ (Glodon.Gap.DB / UI)         │
└──────────────┬───────────────┘   └───────────────┬──────────────┘
               │        project reference          │
               ▼                                   ▼
        ┌──────────────────────────────────────────────────┐
        │             BimTranslate.UI (net48 WPF)          │
        │  TranslationDialog：图纸勾选 / 语言 / 位置 /      │
        │  字体 / 颜色 / 实时预览 / 一键执行 / 报告弹窗     │
        └───────────────────────┬──────────────────────────┘
                                ▼
        ┌──────────────────────────────────────────────────┐
        │           BimTranslate.Core (netstandard2.0)     │
        │  Models · PlacementCalculator · TranslationService│
        │  ITranslationHost · GlossaryTranslationProvider  │
        │  DefaultGlossary (377 条) · GlossaryFileLoader   │
        └──────────────────────────────────────────────────┘
```

源码依赖方向严格单向：Revit / Shuwei → UI → Core；Core 不引用任何宿主 SDK 或 WPF 类型，可在 net8.0 上直接运行测试。

构建时通过 `<Compile Include>` 将 Core 与 UI 源码直接链接编入两个插件工程，最终每个平台只输出**单个插件 DLL**（Revit 目标 net48，数维目标 net472），不再需要随包分发 `BimTranslate.UI.dll` / `BimTranslate.Core.dll`；同时 `TranslateCommand.Execute` 仅作薄入口，实际逻辑位于 Runner 类中，确保任何异常均可捕获并写入诊断日志。

## 2. 核心数据流

```text
用户打开命令
  → 适配器构造 Host（持有 Document / 当前视图）
  → TranslationDialog 调用 Host.GetDrawings() 列出图纸/视图及文字数
  → 用户勾选图纸，选择语言、颜色、字体、位置
  → 点击“一键翻译”
  → TranslationService.Execute(host, selectedIds, settings)
       1. settings.Validate()
       2. host.ReadTexts(selectedIds)           // 读取原文 + 左上角包围盒
       3. ITranslationProvider.Translate(...)   // 同文本去重缓存
       4. PlacementCalculator.Calculate(...)    // 右侧 / 下侧
       5. host.Apply(items, settings)           // 宿主事务内样式 + 新建文字
       6. 生成 TranslationReport → 弹窗展示
```

### 2.1 与宿主无关的模型

| 类型 | 作用 |
| --- | --- |
| `DrawingInfo` | 图纸/视图标识、名称、类别、文字数、是否当前 |
| `TranslatableText` | 原文字符串 + 所属视图 + 左上角 `(X,Y)` + `Width/Height` + 字高 |
| `TranslationItem` | 原文条目 + 译文 + 计算后的目标左上角 `(TargetX, TargetY)` |
| `TranslationSettings` | 目标语言、位置、颜色、字体、字高（数维 mm）、间距系数（默认 0.35） |
| `TranslationReport` | 统计、警告、失败详情与中文摘要 |

坐标约定：**X 向右、Y 向上**；`X/Y` 表示文本区域**左上角**。两个平台均满足该约定（Revit 模型/图纸坐标 Y 向上；数维世界坐标 Y 向上）。

### 2.2 放置算法（`PlacementCalculator`）

```text
gap = max(0, Height) × GapRatio              (GapRatio 默认 0.35)
右侧：TargetX = X + max(0, Width) + gap      TargetY = Y
下侧：TargetX = X                            TargetY = Y − max(0, Height) − gap
```

- 右侧：译文左上角放在原文右上角的右边，与原文顶边对齐；
- 下侧：译文左上角放在原文左下角的下方，与原文左边对齐；
- Revit 适配器将 `TextNote.Width/Height`（图纸单位）乘以 `view.Scale` 换算为模型单位；数维适配器直接使用 `TextRegionWidth/Height`（mm）。

## 3. 翻译引擎

`GlossaryTranslationProvider` 实现 `ITranslationProvider`，采用四级策略：

1. **整句精确匹配**：如“办公室”“一层平面图”“钢筋混凝土墙”直接返回内置地道译文；
2. **标注模板**：
   - `200厚钢筋混凝土墙` → `200 mm thick reinforced concrete wall` / `mur en béton armé de 200 mm d'épaisseur` / `muro de hormigón armado de 200 mm de espesor`
   - `C30混凝土` → `C30 concrete` / `béton C30` / `hormigón C30`
   - `2%坡度` → `2% slope` / `pente de 2 %` / `pendiente del 2 %`
   - `详见建施-01` → `See Architectural-01` / `Voir Architecture-01` / `Ver Arquitectura-01`
   - `…由甲方确定` / `…由专业厂家深化` / `…现场确定` 后缀句式
3. **最长词条匹配**：按词条长度降序在当前位置匹配，数字、拉丁字母、编号、标高、括号内容原样保留，中文标点转为目标语言标点；
4. **未收录词回退**：中文片段保留原文并进入 `UntranslatedSegments`，报告中提示具体词汇，用户可在 `glossary.tsv` 补充。

文本预处理：去掉中文之间的空格（“办 公 室”→“办公室”）、全角空格转半角、多行逐行翻译并保留换行。

### 自定义词表

插件目录下 `glossary.tsv`（UTF-8，制表符分隔 4 列）：

```text
中文原文<TAB>English<TAB>Français<TAB>Español
```

`#` 开头为注释；同名词条覆盖内置；词表损坏时自动回退内置词表。

### 扩展在线翻译

实现 `ITranslationProvider`：

```csharp
public interface ITranslationProvider
{
    TextTranslation Translate(string text, TargetLanguage language);
}
```

然后在 `TranslateCommand.CreateProvider()` 中替换即可；`TranslationService`、UI 与两个宿主适配器无需改动。

## 4. Revit 适配器（`RevitTranslationHost`）

### 4.1 图纸与视图枚举

- **图纸**：`FilteredElementCollector.OfClass(typeof(ViewSheet))`，排除 placeholder，显示 `图号 图名`；其视图集合 = `ViewSheet.GetAllPlacedViews()` + 图纸自身；
- **视图**：`OfClass(typeof(View))`（排除模板），仅保留 `FloorPlan / CeilingPlan / EngineeringPlan / AreaPlan / Section / Detail / Elevation / DraftingView`；
- 默认勾选：当前活动图纸（若为 Sheet）或当前活动可选视图。

### 4.2 文字读取

| 来源 | 读取方式 | 包围盒 |
| --- | --- | --- |
| `TextNote` | `FilteredElementCollector(doc, viewId).OfClass(typeof(TextNote))`，跳过样式名以 `BIMTranslate_` 开头的译文 | `Coord` + `Width/Height × view.Scale`，按水平/垂直对齐换算左上角；失败回退 `get_BoundingBox(view)` |
| `IndependentTag` | `.OfClass(typeof(IndependentTag))`，取 `TagText` | `TagHeadPosition` + 估算字宽 |
| `RoomTag` / `AreaTag` / `SpaceTag` | 分别 `.OfClass(...)`，取 `TagText` | `TagHeadPosition` + 估算字宽 |

标签的译文以新建 `TextNote` 形式放在标签头附近，不尝试改写标签自身文字（Revit 标签文字由族参数驱动，直接改写不可行且会破坏关联）。

### 4.3 译文写入

1. 计算样式名 `BIMTranslate_<EN|FR|ES>_<字体>_<RRGGBB>`；
2. 若已存在同名 `TextNoteType` 则复用，否则复制一个非插件 `TextNoteType` 并设置：
   - `BuiltInParameter.TEXT_FONT` = 用户字体名；
   - `BuiltInParameter.TEXT_COLOR` = Revit 颜色整数 `0x00BBGGRR`；
3. 开启 `Transaction("BIM 一键翻译 - 写入译文")`，逐条调用：

```csharp
var options = new TextNoteOptions {
    TypeId = typeId,
    HorizontalAlignment = HorizontalTextAlignment.Left,
    VerticalAlignment = VerticalTextAlignment.Top,
    Rotation = 0
};
TextNote.Create(doc, viewId, new XYZ(targetX, targetY, z), translatedText, options);
```

- 使用左/上对齐时创建点即文本区域左上角，与 `TargetX/TargetY` 语义一致；
- `z` 保留原文的 Z 坐标（剖面/立面视图中的注释位于真实三维平面）；
- 单条失败记录错误并继续；事务级失败整体回滚并标记全部失败。

### 4.4 Ribbon 与清单

- `TranslateApplication`：创建“图纸翻译”页签 → “BIM 一键翻译”面板 → “图纸一键翻译”按钮；
- `packaging/Revit/BimTranslate.addin`：`RevitAddIns/AddIn Type="Application"`，入口 `BimTranslate.Revit.TranslateApplication`；
- 目标版本：Revit 2024（`Revit_API_x64 2024.0.2`，net48 x64，单文件输出）。Revit 2025+ 需将目标框架调整为 net8.0-windows 并重新引用对应 API。

## 5. 数维房建适配器（`ShuweiTranslationHost`）

### 5.1 图纸与视图枚举

- **图纸**：`ElementCollector.OfClass(typeof(DrawingLayout))`；视图集合 = `GetAllViewports()` 中每个 `DrawingViewport.ModelViewId` + 图纸自身 `ModelViewId`；
- **视图**：`OfClass(typeof(ModelView))` 中 `ViewType == ModelViewType.TwoDimensional` 的视图；
- 默认勾选：当前 `UIDocument.CurrentUIView.ModelViewId` 所属图纸或该二维视图。

### 5.2 文字读取（构造时建立索引）

| 来源 | 读取方式 | 位置与尺寸 |
| --- | --- | --- |
| `AnnotationRichText` | `.OfClass(typeof(AnnotationRichText))`，取 `Text`（去除 `\A1;`、`\f...;` 等 CAD 富文本控制码），跳过样式名 `BIMTranslate_` 开头者 | `AnchorPosition` + `TextRegionWidth/Height`，按水平/垂直对齐换算左上角；`CharHeight` 为字高 |
| `DoorWindowNumberAnnotation` | 取 `TextContent` | `AnnotationPosition` + 3.5 mm 估算字宽 |
| `RoomAnnotation` | 取 `RoomName` | `AnnotationPosition` + 3.5 mm 估算字宽 |

### 5.3 译文写入

1. 计算样式名 `BIMTranslate_<EN|FR|ES>_<字体>_<RRGGBB>`；
2. 已存在同名 `TextStyle` 则复用；否则在独立事务中创建：

```csharp
var style = TextStyle.Create(doc, styleName, false, false, false);
style.UseSmartColor = false;                          // 关闭智能色，FontColor 生效
style.FontColor = new Color(r, g, b);
style.FontHeight = settings.FontHeightMillimeters;    // 默认 3.5 mm
style.IsMultiShxFont = false;
style.FontName = resolvedFont;                        // 仅使用 BuiltInTrueTypeFonts 中存在的字体
```

3. 在新事务中逐条创建：

```csharp
var options = AnnotationTextOptions.Create(styleId, TextHorizontalAlignmentType.Left, TextVerticalAlignmentType.Top);
AnnotationRichText.Create(doc, viewId, new Vector3d(targetX, targetY, z), translatedText, options);
```

- 字体解析顺序：用户输入在 `RichTextFontsConfig.Get().BuiltInTrueTypeFonts` 中忽略大小写精确匹配 → `Arial` → 列表首个 → 用户输入；
- 单条失败记录并继续；事务级失败回滚。

### 5.4 Ribbon 与清单

- `TranslateApplication`：`UIApplication.Get()` → “工具”页签 → “图纸翻译”面板 → “图纸一键翻译”按钮（`PushButtonData`）；
- `packaging/Shuwei/BimTranslate.addin`：`AddIns/AddIn Type="Application"`，入口 `BimTranslate.Shuwei.TranslateApplication`，`<Assembly>` 指向子目录 `BimTranslate.Shuwei\BimTranslate.Shuwei.dll`；
- `packaging/Shuwei/BimTranslate.Shuwei.json`：新版插件清单（`manifestVersion 1.0`、`id` 与 `AddInId` 一致、`mainDll`、`entryCommand`）；
- 部署结构遵循官方示例：`.addin` 与 `.json` 位于 `ExternalAddins\<内部版本号>\`，程序集与依赖位于同名子目录 `BimTranslate.Shuwei\`；
- `packaging/Shuwei/deploy/`：Windows 一键部署/卸载脚本，自动读取注册表 `HKLM\SOFTWARE\Glodon\GARCH\release\0.x` 的 `Version` 计算内部版本号（如 `0.41.0000.0003` → `410000`）；
- 目标：数维建筑 GNA（`Glodon.Gap.DB.dll` / `Glodon.Gap.UI.dll`），net472 x64，单文件输出；与官方 GNA 示例目标框架一致。

## 6. WPF 交互界面（`TranslationDialog`）

纯代码构建（无 XAML），避免跨平台 XAML 编译差异；视觉为浅色卡片式布局：

1. **选择图纸/视图**：复选列表，显示 `[类别] 名称（当前）· N 条文字`，支持全选/全不选；
2. **翻译设置**：目标语言、放置位置（右侧/下侧）、字体（可编辑下拉）、颜色（预设 + 纯 WPF 自定义取色窗口 `ColorPickerWindow`，RGB 滑块与十六进制输入）；
3. **效果预览**：按所选语言、字体、颜色实时显示示例词（Office / Bureau / Oficina）；
4. **底部操作栏**：状态提示、“取消”、“一键翻译”（默认按钮，回车触发）。

执行期间显示等待光标并禁用按钮；完成后以 `MessageBox` 展示报告并关闭窗口；异常时保留窗口并提示错误。宿主 API 全部在 UI 主线程调用，满足 Revit / 数维的线程要求。

## 7. 错误处理与边界

- 未选中任何图纸 → 界面拦截并提示；
- 字体为空 → 界面拦截并提示；
- 纯数字/英文/符号（`±0.000`、`C30`、`M-1`）→ 跳过并计入“无需翻译”；
- 选中图纸没有文字 → 不开启写入事务，报告友好提示；
- 未收录中文 → 保留原文、生成部分译文并在报告列出最多 12 个未收录词；
- 同一视图被图纸与视图重复选中 → 宿主按元素 ID 去重，同一原文跨位置只调用一次翻译；
- 插件再次运行 → 通过 `BIMTranslate_` 样式前缀跳过旧译文，不产生嵌套翻译；
- 自定义词表缺失/损坏 → 自动回退内置词表。

## 8. 已知限制与演进

| 限制 | 说明 / 演进 |
| --- | --- |
| 翻译为离线词表 | 对词表外长句只能部分翻译；可扩展 `ITranslationProvider` 接入在线翻译或大模型 |
| Revit 标签不可直接改写 | 标签文字由族参数与项目参数生成；当前以新建译文文字呈现，保留原标签关联 |
| Revit 族文档不支持 | `TextNote` 不能存在于族文档中，仅支持项目文档 |
| 旋转文字/旋转视图 | 位置按视图坐标系水平排布，未按文字旋转角旋转译文 |
| 数维 `RoomAnnotation` | 只读取房间名称生成译文；面积、编号等派生字段不翻译 |
| Revit 2025+ | 需迁移至 .NET 8 并替换 API 引用 |