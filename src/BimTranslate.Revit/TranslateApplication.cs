using System;
using Autodesk.Revit.UI;
using BimTranslate.Core.Diagnostics;

namespace BimTranslate.Revit
{
    /// <summary>Revit 应用级入口：在“图纸翻译”页签注册“图纸一键翻译”按钮。</summary>
    public sealed class TranslateApplication : IExternalApplication
    {
        private const string TabName = "图纸翻译";
        private const string PanelName = "BIM 一键翻译";
        private const string ButtonName = "BimTranslateButton";

        static TranslateApplication()
        {
            PluginAssemblyResolver.Register();
        }

        public Result OnStartup(UIControlledApplication application)
        {
            try
            {
                try
                {
                    application.CreateRibbonTab(TabName);
                }
                catch (Exception)
                {
                    // 页签已存在（例如同一会话多次加载）时继续创建面板。
                }

                var panel = application.CreateRibbonPanel(TabName, PanelName);
                var assemblyPath = typeof(TranslateCommand).Assembly.Location;
                var buttonData = new PushButtonData(
                    ButtonName,
                    "图纸一键翻译",
                    assemblyPath,
                    typeof(TranslateCommand).FullName)
                {
                    ToolTip = "一键翻译图纸注释与标签",
                    LongDescription = "选择图纸后，将注释、标签等文字自动翻译为英语、法语或西班牙语；"
                                      + "可交互设置译文颜色、字体，并选择将译文放在原文右侧或下侧。"
                };

                panel.AddItem(buttonData);
                ErrorLog.Write("revit", "OnStartup 注册 Ribbon 完成", null);
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                ErrorLog.Write("revit", "OnStartup 注册 Ribbon 失败", ex);
                return Result.Failed;
            }
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            return Result.Succeeded;
        }
    }
}