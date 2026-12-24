图纸一键翻译 · 数维房建（GNA）插件部署说明
================================================

适用安装目录：E:\Program Files\Glodon\GARCH

一、部署步骤
1. 先完全退出数维建筑软件（AppGarch.exe）。
2. 将本压缩包完整解压到一个文件夹（不要在压缩包内直接运行）。
3. 双击 deploy_shuwei.bat，按提示点击“是”授予管理员权限。
   脚本会自动读取注册表 HKLM\SOFTWARE\Glodon\GARCH\release\0.x
   中的 Version（例如 0.41.0000.0003 → 内部版本 410000），
   然后把插件部署到：
   E:\Program Files\Glodon\GARCH\ExternalAddins\<内部版本号>\
       BimTranslate.addin
       BimTranslate.Shuwei.json
       BimTranslate.Shuwei\
           BimTranslate.Shuwei.dll   （单文件，已内置界面与翻译核心）
           glossary.tsv
           USER_GUIDE.md
4. 看到“部署成功！”后，启动数维建筑，打开项目：
   顶部“工具”页签 → “图纸翻译”面板 → “图纸一键翻译”。

二、如果安装目录不是默认路径
在命令行中执行：
  powershell -ExecutionPolicy Bypass -File deploy_shuwei.ps1 -InstallDir "D:\你的路径\GARCH"
如脚本未能识别内部版本号，可追加 -Version 410000 指定。

三、卸载
完全退出数维建筑后，双击 uninstall_shuwei.bat 即可移除插件文件。

四、测试建议
1. 打开含中文注释与图纸的房建项目，点击“图纸一键翻译”；
2. 勾选图纸，分别测试 English / Français / Español、右侧 / 下侧、
   预设颜色 / 自定义颜色、不同字体；
3. 点击“一键翻译”，确认译文出现在原文旁且原文未被修改；
4. 再次执行，确认不会重复翻译已生成译文（样式名以 BIMTranslate_ 开头）；
5. 使用 Ctrl+Z 撤销本次新增译文（建议先在项目副本上测试）。

五、常见问题
- 启动后看不到按钮：确认部署路径为 ExternalAddins\<内部版本号>，
  且该目录下同时存在 BimTranslate.addin 与 BimTranslate.Shuwei 文件夹；
  确认部署前已完全退出数维建筑。
- 提示“检测到数维建筑正在运行”：关闭所有数维窗口后重新运行脚本。
- 提示“未找到安装目录”：检查路径，或使用 -InstallDir 参数指定。