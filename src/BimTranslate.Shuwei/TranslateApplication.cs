using System;
using System.Linq;
using BimTranslate.Core.Diagnostics;
using Glodon.Gap.UI;

namespace BimTranslate.Shuwei
{
    /// <summary>数维房建应用级入口：在“工具”页签注册“图纸翻译”面板与“图纸一键翻译”按钮。</summary>
    public sealed class TranslateApplication : IExternalApplication
    {
        private const string TabName = "工具";
        private const string BlockName = "图纸翻译";
        private const string ButtonName = "BimTranslateShuweiButton";

        static TranslateApplication()
        {
            PluginAssemblyResolver.Register();
        }

        public Result OnStartup()
        {
            try
            {
                ErrorLog.Write("shuwei", "OnStartup 开始注册 Ribbon", null);
                var commandType = typeof(TranslateCommand);
                var assemblyPath = commandType.Assembly.Location;
                var uiApp = UIApplication.Get();
                var workspaceBar = uiApp.GetWorkspaceBar();
                if (workspaceBar.GetTabs().FirstOrDefault(t => t.Name == TabName) == null)
                {
                    workspaceBar.AddTab(TabName, TabName);
                }

                workspaceBar.SetCurrentTabName(TabName);
                var toolbar = uiApp.GetMainToolBar();
                var block = toolbar.GetBlocks(TabName).FirstOrDefault(b => b.Name == BlockName)
                            ?? toolbar.AddBlock(TabName, BlockName, BlockName);
                var data = new PushButtonData(ButtonName, "图纸一键翻译", assemblyPath, commandType.FullName);
                data.Tooltip = new Tooltip(
                    "图纸一键翻译",
                    "选择图纸后，将注释、标签等文字自动翻译为英语、法语或西班牙语；可交互设置译文颜色、字体，并选择将译文放在原文右侧或下侧。");
                block.AddItem(data);
                ErrorLog.Write("shuwei", "OnStartup 注册 Ribbon 完成，程序集=" + assemblyPath, null);
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                ErrorLog.Write("shuwei", "OnStartup 注册 Ribbon 失败", ex);
                return Result.Failed;
            }
        }

        public Result OnShutdown()
        {
            return Result.Succeeded;
        }
    }
}