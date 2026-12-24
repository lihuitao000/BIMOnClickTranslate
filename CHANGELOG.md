# 更新记录

## V1.0.1（2026-12-24）

- 修复数维 GARCH 运行时报“调用的目标发生了异常”：
  - 将 Core 与 UI 源码直接编入 Revit / 数维插件，交付单文件 DLL，消除宿主加载 `BimTranslate.UI.dll` / `BimTranslate.Core.dll` 依赖失败；
  - 数维插件目标框架改为 net472（与官方 GNA 示例一致），提升宿主运行时兼容性；
  - 移除 WinForms `ColorDialog`，改用纯 WPF 自定义 RGB 取色窗口，减少宿主程序集依赖；
  - `Execute` 改为薄入口 + Runner，关键阶段记录 `%LocalAppData%\BimTranslate\logs\shuwei.log`，异常时显示详细原因而非泛化错误；
  - 为对话框设置宿主主窗口 Owner，注册程序集解析兜底。

## V1.0.0（2026-12-24）

- 首个版本：Autodesk Revit 2024 与数维房建（GNA 建筑）双平台 Add-in；
- 支持选择图纸/视图，一键翻译注释与标签文字为英语、法语、西班牙语；
- 支持交互选择译文颜色（预设 + 自定义）、字体与放置位置（右侧、下侧）；
- 内置 377 条建筑三语词表、6 类标注模板与 `glossary.tsv` 自定义词表；
- 译文以专用样式新建文字，不修改原文，重复执行不递归翻译；
- 数维插件采用官方 `ExternalAddins/<内部版本>/` 子目录结构，附带 JSON 清单与 Windows 一键部署/卸载脚本；
- 86 项自动化测试、38 项产物校验全部通过，Release 编译 0 警告 0 错误。