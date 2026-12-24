using System;
using System.Collections.Generic;
using System.Linq;
using BimTranslate.Core.Host;
using BimTranslate.Core.Models;
using BimTranslate.Core.Services;
using BimTranslate.Core.Translation;
using Xunit;

namespace BimTranslate.Core.Tests
{
    public class TranslationServiceTests
    {
        private sealed class FakeHost : ITranslationHost
        {
            public FakeHost()
            {
                TextsByDrawing = new Dictionary<string, List<TranslatableText>>();
                Drawings = new List<DrawingInfo>();
                Defaults = new List<string>();
                Fonts = new List<string> { "Arial" };
            }

            public string PlatformName { get { return "FakeHost"; } }
            public List<DrawingInfo> Drawings { get; }
            public List<string> Defaults { get; }
            public List<string> Fonts { get; }
            public Dictionary<string, List<TranslatableText>> TextsByDrawing { get; }
            public List<string> ReadRequestedIds { get; private set; }
            public List<TranslationItem> AppliedItems { get; private set; }
            public TranslationSettings AppliedSettings { get; private set; }
            public int ApplyCalls { get; private set; }
            public Func<IReadOnlyList<TranslationItem>, TranslationApplyResult> ApplyBehavior { get; set; }

            public IReadOnlyList<DrawingInfo> GetDrawings() { return Drawings; }
            public IReadOnlyList<string> GetDefaultDrawingIds() { return Defaults; }
            public IReadOnlyList<string> GetAvailableFonts() { return Fonts; }

            public IReadOnlyList<TranslatableText> ReadTexts(IReadOnlyList<string> drawingIds)
            {
                ReadRequestedIds = drawingIds.ToList();
                var result = new List<TranslatableText>();
                foreach (var id in drawingIds)
                {
                    List<TranslatableText> list;
                    if (TextsByDrawing.TryGetValue(id, out list))
                    {
                        result.AddRange(list);
                    }
                }

                return result;
            }

            public TranslationApplyResult Apply(IReadOnlyList<TranslationItem> items, TranslationSettings settings)
            {
                ApplyCalls++;
                AppliedItems = items.ToList();
                AppliedSettings = settings;
                if (ApplyBehavior != null)
                {
                    return ApplyBehavior(items);
                }

                return new TranslationApplyResult { CreatedCount = items.Count };
            }
        }

        private sealed class CountingProvider : ITranslationProvider
        {
            private readonly ITranslationProvider _inner = new GlossaryTranslationProvider();
            public int Calls { get; private set; }

            public TextTranslation Translate(string text, TargetLanguage language)
            {
                Calls++;
                return _inner.Translate(text, language);
            }
        }

        private static TranslatableText T(string id, string view, string text, double x = 0, double y = 0, double w = 10, double h = 4)
        {
            return new TranslatableText(id, view, text, x, y, w, h, 3.5);
        }

        [Fact]
        public void Execute_TranslatesSelectedDrawingsAndCreatesTranslations()
        {
            var host = new FakeHost();
            host.TextsByDrawing["d1"] = new List<TranslatableText>
            {
                T("1", "v1", "办公室", 100, 200, 20, 5),
                T("2", "v1", "±0.000", 10, 20, 30, 5)
            };
            host.TextsByDrawing["d2"] = new List<TranslatableText>
            {
                T("3", "v2", "会议室", 50, 60, 20, 5)
            };

            var settings = new TranslationSettings
            {
                Language = TargetLanguage.French,
                Placement = TranslationPlacement.Right,
                Color = TextColor.Parse("#1565C0"),
                FontName = "Calibri",
                GapRatio = 0.4
            };

            var report = new TranslationService().Execute(host, new[] { "d1" }, settings);

            Assert.Equal(new[] { "d1" }, host.ReadRequestedIds);
            Assert.Equal(1, report.DrawingsSelected);
            Assert.Equal(2, report.TextsFound);
            Assert.Equal(1, report.TextsTranslated);
            Assert.Equal(1, report.TextsSkippedUntranslated);
            Assert.Equal(1, report.TranslationsCreated);
            Assert.Equal(0, report.FailedCount);
            Assert.Equal(1, host.ApplyCalls);
            Assert.Same(settings, host.AppliedSettings);
            var item = Assert.Single(host.AppliedItems);
            Assert.Equal("Bureau", item.TranslatedText);
            Assert.Equal("1", item.Source.ElementId);
            Assert.Equal(122, item.TargetX, 6); // 100 + 20 + 5 * 0.4
            Assert.Equal(200, item.TargetY, 6);
        }

        [Fact]
        public void Execute_BelowPlacement_UsesSourceHeightAndGap()
        {
            var host = new FakeHost();
            host.TextsByDrawing["d1"] = new List<TranslatableText> { T("1", "v1", "办公室", 100, 200, 20, 5) };
            var settings = new TranslationSettings { Language = TargetLanguage.Spanish, Placement = TranslationPlacement.Below, GapRatio = 0.5 };

            new TranslationService().Execute(host, new[] { "d1" }, settings);

            var item = Assert.Single(host.AppliedItems);
            Assert.Equal("Oficina", item.TranslatedText);
            Assert.Equal(100, item.TargetX, 6);
            Assert.Equal(192.5, item.TargetY, 6); // 200 - 5 - 2.5
        }

        [Fact]
        public void Execute_HostSilentlyDropsItems_MissingCountsAreReportedAsFailures()
        {
            var host = new FakeHost();
            host.TextsByDrawing["d1"] = new List<TranslatableText>
            {
                T("1", "v1", "办公室"),
                T("2", "v1", "会议室")
            };
            host.ApplyBehavior = items => new TranslationApplyResult { CreatedCount = 1, FailedCount = 0 };

            var report = new TranslationService().Execute(host, new[] { "d1" }, new TranslationSettings());

            Assert.Equal(1, report.TranslationsCreated);
            Assert.Equal(1, report.FailedCount);
        }

        [Fact]
        public void Execute_DuplicateTexts_AreTranslatedOnceAndPlacedIndividually()
        {
            var host = new FakeHost();
            host.TextsByDrawing["d1"] = new List<TranslatableText>
            {
                T("1", "v1", "办公室", 0, 0, 20, 5),
                T("2", "v1", "办公室", 100, 0, 20, 5),
                T("3", "v2", "办公室", 200, 0, 20, 5)
            };
            var provider = new CountingProvider();

            var report = new TranslationService(provider).Execute(host, new[] { "d1" }, new TranslationSettings());

            Assert.Equal(1, provider.Calls);
            Assert.Equal(3, report.TranslationsCreated);
            Assert.Equal(new[] { 21.75, 121.75, 221.75 }, host.AppliedItems.Select(i => Math.Round(i.TargetX, 3)).ToArray());
        }

        [Fact]
        public void Execute_PartialTranslation_CreatesItemAndAddsWarning()
        {
            var host = new FakeHost();
            host.TextsByDrawing["d1"] = new List<TranslatableText> { T("1", "v1", "超长办公室") };

            var report = new TranslationService().Execute(host, new[] { "d1" }, new TranslationSettings());

            Assert.Equal(1, report.TextsTranslated);
            Assert.Single(report.Warnings);
            Assert.Contains("超长", report.Warnings[0]);
            Assert.Equal("超长 Office", Assert.Single(host.AppliedItems).TranslatedText);
        }

        [Fact]
        public void Execute_NoTranslatableTexts_DoesNotCallApplyAndAddsWarning()
        {
            var host = new FakeHost();
            host.TextsByDrawing["d1"] = new List<TranslatableText> { T("1", "v1", "±0.000"), T("2", "v1", "A-101") };

            var report = new TranslationService().Execute(host, new[] { "d1" }, new TranslationSettings());

            Assert.Equal(0, host.ApplyCalls);
            Assert.Equal(0, report.TextsTranslated);
            Assert.Equal(0, report.TranslationsCreated);
            Assert.Contains(report.Warnings, w => w.Contains("没有可翻译"));
        }

        [Fact]
        public void Execute_ApplyFailures_AreReportedInCountsAndErrors()
        {
            var host = new FakeHost();
            host.TextsByDrawing["d1"] = new List<TranslatableText>
            {
                T("1", "v1", "办公室"),
                T("2", "v1", "会议室")
            };
            host.ApplyBehavior = items =>
            {
                var result = new TranslationApplyResult { CreatedCount = 1, FailedCount = 1 };
                result.Errors.Add("创建失败：房间标签不可用");
                return result;
            };

            var report = new TranslationService().Execute(host, new[] { "d1" }, new TranslationSettings());

            Assert.Equal(1, report.TranslationsCreated);
            Assert.Equal(1, report.FailedCount);
            Assert.Single(report.Errors);
            Assert.Contains("创建失败", report.Errors[0]);
        }

        [Fact]
        public void Execute_DeduplicatesDrawingIdsAndPassesOnlyNonEmptyIds()
        {
            var host = new FakeHost();
            host.TextsByDrawing["d1"] = new List<TranslatableText> { T("1", "v1", "办公室") };

            var report = new TranslationService().Execute(host, new[] { "d1", "", "d1", null }, new TranslationSettings());

            Assert.Equal(new[] { "d1" }, host.ReadRequestedIds);
            Assert.Equal(1, report.DrawingsSelected);
        }

        [Fact]
        public void Execute_EmptySelection_Throws()
        {
            var host = new FakeHost();
            Assert.Throws<ArgumentException>(() => new TranslationService().Execute(host, new string[0], new TranslationSettings()));
            Assert.Throws<ArgumentException>(() => new TranslationService().Execute(host, null, new TranslationSettings()));
            Assert.Throws<ArgumentException>(() => new TranslationService().Execute(host, new[] { " " }, new TranslationSettings()));
        }

        [Fact]
        public void Execute_InvalidSettings_ThrowsBeforeReading()
        {
            var host = new FakeHost();
            var settings = new TranslationSettings { FontName = "  " };

            Assert.Throws<ArgumentException>(() => new TranslationService().Execute(host, new[] { "d1" }, settings));
            Assert.Null(host.ReadRequestedIds);
        }

        [Fact]
        public void Execute_InvalidHostOrSettings_Throws()
        {
            var service = new TranslationService();
            Assert.Throws<ArgumentNullException>(() => service.Execute(null, new[] { "d1" }, new TranslationSettings()));
            Assert.Throws<ArgumentNullException>(() => service.Execute(new FakeHost(), new[] { "d1" }, null));
        }

        [Fact]
        public void ReportSummary_ContainsCountsLanguageAndPlacement()
        {
            var host = new FakeHost();
            host.TextsByDrawing["d1"] = new List<TranslatableText> { T("1", "v1", "办公室") };
            var settings = new TranslationSettings { Language = TargetLanguage.Spanish, Placement = TranslationPlacement.Below };

            var report = new TranslationService().Execute(host, new[] { "d1" }, settings);
            var summary = report.BuildSummary("FakeHost", settings.Language, settings.Placement);

            Assert.Contains("FakeHost", summary);
            Assert.Contains("西班牙语", summary);
            Assert.Contains("Español", summary);
            Assert.Contains("下侧", summary);
            Assert.Contains("新增译文文字：1", summary);
        }

        [Fact]
        public void TranslationSettings_DefaultValues_AreValid()
        {
            var settings = new TranslationSettings();
            settings.Validate();
            Assert.Equal(TargetLanguage.English, settings.Language);
            Assert.Equal(TranslationPlacement.Right, settings.Placement);
            Assert.Equal("Arial", settings.FontName);
            Assert.Equal(0.35, settings.GapRatio, 6);
        }

        [Theory]
        [InlineData(-1.0, 3.5)]
        [InlineData(11.0, 3.5)]
        [InlineData(0.3, 0.1)]
        [InlineData(0.3, 1000.0)]
        public void TranslationSettings_InvalidNumbers_Throw(double gapRatio, double fontHeight)
        {
            var settings = new TranslationSettings { GapRatio = gapRatio, FontHeightMillimeters = fontHeight };
            Assert.Throws<ArgumentException>(() => settings.Validate());
        }

        [Fact]
        public void TranslationSettings_InvalidEnumAndNullFont_Throw()
        {
            Assert.Throws<ArgumentException>(() => new TranslationSettings { Language = (TargetLanguage)99 }.Validate());
            Assert.Throws<ArgumentException>(() => new TranslationSettings { Placement = (TranslationPlacement)99 }.Validate());
            Assert.Throws<ArgumentException>(() => new TranslationSettings { FontName = null }.Validate());
        }
    }
}