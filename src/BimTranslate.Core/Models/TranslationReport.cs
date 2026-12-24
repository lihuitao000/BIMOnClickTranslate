using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace BimTranslate.Core.Models
{
    /// <summary>一次一键翻译的执行报告。</summary>
    public sealed class TranslationReport
    {
        public TranslationReport()
        {
            Warnings = new List<string>();
            Errors = new List<string>();
        }

        public int DrawingsSelected { get; set; }
        public int TextsFound { get; set; }
        public int TextsTranslated { get; set; }
        public int TextsSkippedUntranslated { get; set; }
        public int TranslationsCreated { get; set; }
        public int FailedCount { get; set; }
        public IList<string> Warnings { get; }
        public IList<string> Errors { get; }

        /// <summary>生成便于界面展示的中文摘要。</summary>
        public string BuildSummary(string platformName, TargetLanguage language, TranslationPlacement placement)
        {
            var builder = new StringBuilder();
            builder.AppendLine("图纸翻译完成（" + platformName + "）");
            builder.AppendLine("目标语言：" + language.GetChineseName() + " / " + language.GetNativeName()
                               + "    放置位置：" + placement.GetDisplayName());
            builder.AppendLine("选中图纸/视图：" + DrawingsSelected);
            builder.AppendLine("读取文字：" + TextsFound);
            builder.AppendLine("已翻译文字：" + TextsTranslated);
            builder.AppendLine("跳过（无需翻译或无法翻译）：" + TextsSkippedUntranslated);
            builder.AppendLine("新增译文文字：" + TranslationsCreated);
            if (FailedCount > 0)
            {
                builder.AppendLine("创建失败：" + FailedCount);
            }

            if (Warnings.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("提示：");
                foreach (var warning in Warnings.Take(8))
                {
                    builder.AppendLine("• " + warning);
                }

                if (Warnings.Count > 8)
                {
                    builder.AppendLine("• …… 另有 " + (Warnings.Count - 8) + " 条提示");
                }
            }

            if (Errors.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("失败详情：");
                foreach (var error in Errors.Take(5))
                {
                    builder.AppendLine("• " + error);
                }

                if (Errors.Count > 5)
                {
                    builder.AppendLine("• …… 另有 " + (Errors.Count - 5) + " 条失败");
                }
            }

            return builder.ToString().TrimEnd();
        }
    }
}