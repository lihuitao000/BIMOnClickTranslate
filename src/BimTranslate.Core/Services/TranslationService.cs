using System;
using System.Collections.Generic;
using System.Linq;
using BimTranslate.Core.Host;
using BimTranslate.Core.Models;
using BimTranslate.Core.Placement;
using BimTranslate.Core.Translation;

namespace BimTranslate.Core.Services
{
    /// <summary>
    /// 一键翻译编排服务：读取所选图纸文字 → 翻译（带去重缓存）→ 计算放置点 → 批量写入宿主 → 生成报告。
    /// 与宿主无关，Revit 与数维插件共用。
    /// </summary>
    public sealed class TranslationService
    {
        private readonly ITranslationProvider _provider;

        public TranslationService()
            : this(new GlossaryTranslationProvider())
        {
        }

        public TranslationService(ITranslationProvider provider)
        {
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        public TranslationReport Execute(ITranslationHost host, IReadOnlyList<string> drawingIds, TranslationSettings settings)
        {
            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            if (drawingIds == null || drawingIds.Count == 0)
            {
                throw new ArgumentException("请至少选择一张图纸或一个视图。", nameof(drawingIds));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            settings.Validate();

            var selectedIds = drawingIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToList();
            if (selectedIds.Count == 0)
            {
                throw new ArgumentException("请至少选择一张图纸或一个视图。", nameof(drawingIds));
            }

            var report = new TranslationReport
            {
                DrawingsSelected = selectedIds.Count
            };

            var texts = host.ReadTexts(selectedIds) ?? new List<TranslatableText>();
            report.TextsFound = texts.Count;

            var cache = new Dictionary<string, TextTranslation>(StringComparer.Ordinal);
            var items = new List<TranslationItem>();
            var untranslatedTerms = new HashSet<string>(StringComparer.Ordinal);
            var partialCount = 0;
            var skippedEmpty = 0;
            var skippedNotTranslated = 0;

            foreach (var text in texts)
            {
                if (text == null)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(text.Text))
                {
                    skippedEmpty++;
                    continue;
                }

                TextTranslation translation;
                if (!cache.TryGetValue(text.Text, out translation))
                {
                    translation = _provider.Translate(text.Text, settings.Language);
                    cache[text.Text] = translation;
                }

                if (!translation.IsTranslated || string.IsNullOrWhiteSpace(translation.TranslatedText))
                {
                    skippedNotTranslated++;
                    continue;
                }

                if (!translation.IsComplete)
                {
                    partialCount++;
                    foreach (var segment in translation.UntranslatedSegments)
                    {
                        untranslatedTerms.Add(segment);
                    }
                }

                var target = PlacementCalculator.Calculate(text, settings);
                items.Add(new TranslationItem(text, translation.TranslatedText, target.X, target.Y));
            }

            report.TextsTranslated = items.Count;
            report.TextsSkippedUntranslated = skippedNotTranslated + skippedEmpty;

            if (partialCount > 0)
            {
                report.Warnings.Add(partialCount + " 条译文包含未收录词汇（保留原文）："
                                    + string.Join("、", untranslatedTerms.Take(12))
                                    + (untranslatedTerms.Count > 12 ? " 等" : string.Empty));
            }

            if (items.Count == 0)
            {
                report.Warnings.Add("所选图纸中没有可翻译的中文注释；请确认选择正确，或检查文字是否位于可编辑的注释中。");
                return report;
            }

            var applyResult = host.Apply(items, settings) ?? new TranslationApplyResult();
            report.TranslationsCreated = applyResult.CreatedCount;
            report.FailedCount = applyResult.FailedCount;
            foreach (var error in applyResult.Errors)
            {
                report.Errors.Add(error);
            }

            if (applyResult.CreatedCount + applyResult.FailedCount < items.Count)
            {
                // 宿主未逐条回报的条目按失败计，避免出现“读取 N 条、新增+失败 < N”的静默丢失。
                report.FailedCount += items.Count - applyResult.CreatedCount - applyResult.FailedCount;
            }

            return report;
        }
    }
}