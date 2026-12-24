using System;
using System.IO;
using System.Windows.Interop;
using BimTranslate.Core.Diagnostics;
using BimTranslate.Core.Models;
using BimTranslate.Core.Translation;
using BimTranslate.UI;
using Glodon.Gap.DB;
using Glodon.Gap.UI;

namespace BimTranslate.Shuwei
{
    /// <summary>
    /// 数维房建外部命令入口。
    /// Execute 仅做最外层异常兜底并委托给 Runner：即使 Runner 内部类型加载或界面初始化失败，
    /// 也会写入日志并通过消息框给出可定位的错误信息，而不是把 TargetInvocationException 抛给宿主。
    /// </summary>
    public sealed class TranslateCommand : IExternalCommand
    {
        static TranslateCommand()
        {
            PluginAssemblyResolver.Register();
        }

        public Result Execute(UIDocument uiDocument)
        {
            try
            {
                return TranslateCommandRunner.Run(uiDocument);
            }
            catch (Exception ex)
            {
                var logPath = ErrorLog.Write("shuwei", "执行命令失败", ex);
                var message = "图纸一键翻译运行失败：" + ErrorLog.Describe(ex);
                if (!string.IsNullOrEmpty(logPath))
                {
                    message += "\n\n日志文件：" + logPath;
                }

                try
                {
                    MessageBoard.Show(message, "图纸一键翻译");
                }
                catch (Exception)
                {
                    // 消息框不可用时忽略，异常已写入日志。
                }

                return Result.Failed;
            }
        }
    }

    internal static class TranslateCommandRunner
    {
        public static Result Run(UIDocument uiDocument)
        {
            ErrorLog.Write("shuwei", "开始执行图纸一键翻译命令", null);

            if (uiDocument == null || uiDocument.Document == null)
            {
                MessageBoard.Show("请先打开一个数维房建项目文档。", "图纸一键翻译");
                return Result.Cancelled;
            }

            ElementId activeViewId = null;
            try
            {
                var currentView = uiDocument.CurrentUIView;
                if (currentView != null)
                {
                    activeViewId = currentView.ModelViewId;
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Write("shuwei", "读取当前视图失败（使用全部图纸默认选中）", ex);
            }

            ErrorLog.Write("shuwei", "文档=" + (uiDocument.Document.Title ?? "") + "，活动视图=" + (activeViewId == null ? "无" : activeViewId.Int64Value.ToString()), null);

            var host = new ShuweiTranslationHost(uiDocument.Document, activeViewId);
            var provider = CreateProvider();

            ErrorLog.Write("shuwei", "开始构建翻译对话框", null);
            var dialog = new TranslationDialog(host, CreateInitialSettings(), provider);
            try
            {
                var parentHandle = new IntPtr((long)UIApplication.Get().GetApplicationWindowId());
                new WindowInteropHelper(dialog) { Owner = parentHandle };
            }
            catch (Exception ex)
            {
                ErrorLog.Write("shuwei", "设置对话框 Owner 失败（忽略，继续居中显示）", ex);
            }

            ErrorLog.Write("shuwei", "显示对话框", null);
            var dialogResult = dialog.ShowDialog();
            ErrorLog.Write("shuwei", "对话框已关闭，DialogResult=" + (dialogResult == true ? "true" : "false"), null);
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
                ErrorLog.Write("shuwei", "加载自定义词表失败（回退内置词表）", ex);
            }

            return new GlossaryTranslationProvider();
        }
    }
}