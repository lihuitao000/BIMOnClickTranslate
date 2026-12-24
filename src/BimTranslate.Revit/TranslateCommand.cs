using System;
using System.IO;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimTranslate.Core.Diagnostics;
using BimTranslate.Core.Models;
using BimTranslate.Core.Translation;
using BimTranslate.UI;

namespace BimTranslate.Revit
{
    /// <summary>
    /// Revit 外部命令入口。Execute 仅做异常兜底并委托 Runner，
    /// 避免依赖加载或界面初始化异常穿透到宿主。
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public sealed class TranslateCommand : IExternalCommand
    {
        static TranslateCommand()
        {
            PluginAssemblyResolver.Register();
        }

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                return TranslateCommandRunner.Run(commandData, ref message);
            }
            catch (Exception ex)
            {
                var logPath = ErrorLog.Write("revit", "执行命令失败", ex);
                message = "图纸一键翻译运行失败：" + ErrorLog.Describe(ex);
                if (!string.IsNullOrEmpty(logPath))
                {
                    message += "（日志：" + logPath + "）";
                }

                try
                {
                    TaskDialog.Show("图纸一键翻译", message);
                }
                catch (Exception)
                {
                    // 忽略消息框异常，错误已写入日志并回传 message。
                }

                return Result.Failed;
            }
        }
    }

    internal static class TranslateCommandRunner
    {
        public static Result Run(ExternalCommandData commandData, ref string message)
        {
            ErrorLog.Write("revit", "开始执行图纸一键翻译命令", null);

            var uiApplication = commandData == null ? null : commandData.Application;
            var uiDocument = uiApplication == null ? null : uiApplication.ActiveUIDocument;
            if (uiDocument == null || uiDocument.Document == null)
            {
                message = "请先打开一个 Revit 项目文档。";
                return Result.Cancelled;
            }

            var host = new RevitTranslationHost(uiDocument.Document, uiDocument.ActiveView);
            var provider = CreateProvider();
            var dialog = new TranslationDialog(host, CreateInitialSettings(), provider);
            try
            {
                new WindowInteropHelper(dialog) { Owner = uiApplication.MainWindowHandle };
            }
            catch (Exception ex)
            {
                ErrorLog.Write("revit", "设置对话框 Owner 失败（忽略，继续居中显示）", ex);
            }

            var dialogResult = dialog.ShowDialog();
            ErrorLog.Write("revit", "对话框已关闭，DialogResult=" + (dialogResult == true ? "true" : "false"), null);
            return dialogResult == true ? Result.Succeeded : Result.Cancelled;
        }

        private static TranslationSettings CreateInitialSettings()
        {
            return new TranslationSettings
            {
                Language = TargetLanguage.English,
                Placement = TranslationPlacement.Right,
                Color = TextColor.Parse("#D32F2F"),
                FontName = "Arial",
                FontHeightMillimeters = 3.5,
                GapRatio = 0.35
            };
        }

        private static GlossaryTranslationProvider CreateProvider()
        {
            try
            {
                var directory = Path.GetDirectoryName(typeof(TranslateCommand).Assembly.Location);
                if (!string.IsNullOrEmpty(directory))
                {
                    var customPath = Path.Combine(directory, "glossary.tsv");
                    return new GlossaryTranslationProvider(GlossaryFileLoader.MergeWithDefault(customPath));
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Write("revit", "加载自定义词表失败（回退内置词表）", ex);
            }

            return new GlossaryTranslationProvider();
        }
    }
}