using System;
using System.Collections.Generic;
using System.Linq;
using BimTranslate.Core.Host;
using BimTranslate.Core.Models;
using BimTranslate.Core.Services;
using Xunit;

namespace BimTranslate.Core.Tests
{
    /// <summary>
    /// 面向用户需求的验收测试：覆盖“选定图纸 → 一键翻译 → 三语 → 颜色/字体/放置位置（右侧、下侧）”。
    /// 使用与两个宿主适配器相同语义的假宿主，验证翻译服务产生的写入指令完全符合用户设置。
    /// </summary>
    public class AcceptanceTests
    {
        private sealed class RecordingHost : ITranslationHost
        {
            private readonly Dictionary<string, List<TranslatableText>> _texts = new Dictionary<string, List<TranslatableText>>();

            public string PlatformName { get; set; }
            public TranslationSettings CapturedSettings { get; private set; }
            public IReadOnlyList<TranslationItem> CapturedItems { get; private set; }
            public IReadOnlyList<string> RequestedDrawings { get; private set; }

            public RecordingHost Add(string drawingId, params TranslatableText[] texts)
            {
                _texts[drawingId] = texts.ToList();
                return this;
            }

            public IReadOnlyList<DrawingInfo> GetDrawings()
            {
                return _texts.Keys.Select(k => new DrawingInfo(k, k, "图纸", _texts[k].Count, false)).ToList();
            }

            public IReadOnlyList<string> GetDefaultDrawingIds()
            {
                return new List<string>();
            }

            public IReadOnlyList<TranslatableText> ReadTexts(IReadOnlyList<string> drawingIds)
            {
                RequestedDrawings = drawingIds.ToList();
                var result = new List<TranslatableText>();
                foreach (var id in drawingIds)
                {
                    List<TranslatableText> list;
                    if (_texts.TryGetValue(id, out list))
                    {
                        result.AddRange(list);
                    }
                }

                return result;
            }

            public IReadOnlyList<string> GetAvailableFonts()
            {
                return new[] { "Arial", "Calibri", "Times New Roman" };
            }

            public TranslationApplyResult Apply(IReadOnlyList<TranslationItem> items, TranslationSettings settings)
            {
                CapturedItems = items.ToList();
                CapturedSettings = settings;
                return new TranslationApplyResult { CreatedCount = items.Count };
            }
        }

        private static TranslatableText Text(string id, string view, string text, double x, double y, double w, double h)
        {
            return new TranslatableText(id, view, text, x, y, w, h, h);
        }

        [Fact]
        public void OneClick_English_Right_Red_Arial_OnSelectedDrawing()
        {
            var host = new RecordingHost { PlatformName = "Autodesk Revit 2024" }
                .Add("sheet-1",
                    Text("1", "v1", "办公室", 1000, 5000, 300, 100),
                    Text("2", "v1", "200厚钢筋混凝土墙", 2000, 3000, 450, 100),
                    Text("3", "v1", "详见建施-01", 2500, 3000, 200, 100),
                    Text("4", "v1", "±0.000", 0, 0, 100, 100))
                .Add("sheet-2", Text("5", "v2", "会议室", 0, 0, 300, 100));

            var settings = new TranslationSettings
            {
                Language = TargetLanguage.English,
                Placement = TranslationPlacement.Right,
                Color = TextColor.Parse("#D32F2F"),
                FontName = "Arial"
            };

            var report = new TranslationService().Execute(host, new[] { "sheet-1" }, settings);

            Assert.Equal("Autodesk Revit 2024", host.PlatformName);
            Assert.Equal(1, report.DrawingsSelected);
            Assert.Equal(4, report.TextsFound);
            Assert.Equal(3, report.TextsTranslated);
            Assert.Equal(1, report.TextsSkippedUntranslated);
            Assert.Equal(3, report.TranslationsCreated);
            Assert.Equal(0, report.FailedCount);
            Assert.Equal(new[] { "sheet-1" }, host.RequestedDrawings);

            Assert.Equal(TargetLanguage.English, host.CapturedSettings.Language);
            Assert.Equal(TranslationPlacement.Right, host.CapturedSettings.Placement);
            Assert.Equal(new TextColor(0xD3, 0x2F, 0x2F), host.CapturedSettings.Color);
            Assert.Equal("Arial", host.CapturedSettings.FontName);

            Assert.Equal(
                new[] { "Office", "200 mm thick reinforced concrete wall", "See Architectural-01" },
                host.CapturedItems.Select(i => i.TranslatedText).ToArray());

            // 右侧：X 增加原文宽度 + 35% 间距；Y 保持原文顶部。
            Assert.Equal(1000 + 300 + 35, host.CapturedItems[0].TargetX, 6);
            Assert.Equal(5000, host.CapturedItems[0].TargetY, 6);
            Assert.Equal(2000 + 450 + 35, host.CapturedItems[1].TargetX, 6);
            Assert.Equal(3000, host.CapturedItems[1].TargetY, 6);
        }

        [Fact]
        public void OneClick_French_Below_Blue_Calibri_OnShuweiStyleDrawing()
        {
            var host = new RecordingHost { PlatformName = "数维房建（GNA 建筑）" }
                .Add("drawing-1",
                    Text("1", "m1", "会议室", 1000, 2000, 300, 100),
                    Text("2", "m1", "防火分区", 5000, 6000, 400, 100));

            var settings = new TranslationSettings
            {
                Language = TargetLanguage.French,
                Placement = TranslationPlacement.Below,
                Color = TextColor.Parse("#1565C0"),
                FontName = "Calibri",
                GapRatio = 0.35
            };

            var report = new TranslationService().Execute(host, new[] { "drawing-1" }, settings);

            Assert.Equal(2, report.TranslationsCreated);
            Assert.Equal(new[] { "Salle de réunion", "Compartiment coupe-feu" },
                host.CapturedItems.Select(i => i.TranslatedText).ToArray());

            // 下侧：X 保持原文左侧；Y 下移原文高度 + 35% 间距。
            Assert.Equal(1000, host.CapturedItems[0].TargetX, 6);
            Assert.Equal(2000 - 100 - 35, host.CapturedItems[0].TargetY, 6);
            Assert.Equal(5000, host.CapturedItems[1].TargetX, 6);
            Assert.Equal(6000 - 100 - 35, host.CapturedItems[1].TargetY, 6);
            Assert.Equal(TargetLanguage.French, host.CapturedSettings.Language);
            Assert.Equal(TranslationPlacement.Below, host.CapturedSettings.Placement);
            Assert.Equal(new TextColor(0x15, 0x65, 0xC0), host.CapturedSettings.Color);
            Assert.Equal("Calibri", host.CapturedSettings.FontName);
        }

        [Fact]
        public void OneClick_Spanish_MultipleDrawings_AggregatesAllSelected()
        {
            var host = new RecordingHost { PlatformName = "数维房建（GNA 建筑）" }
                .Add("d1", Text("1", "v1", "办公室", 0, 100, 200, 50), Text("2", "v1", "楼梯间", 300, 100, 200, 50))
                .Add("d2", Text("3", "v2", "电梯厅", 0, 100, 200, 50))
                .Add("d3", Text("9", "v3", "厨房", 0, 100, 200, 50));

            var settings = new TranslationSettings
            {
                Language = TargetLanguage.Spanish,
                Placement = TranslationPlacement.Right,
                Color = TextColor.Parse("#2E7D32"),
                FontName = "Times New Roman"
            };

            var report = new TranslationService().Execute(host, new[] { "d1", "d2" }, settings);

            Assert.Equal(2, report.DrawingsSelected);
            Assert.Equal(new[] { "d1", "d2" }, host.RequestedDrawings);
            Assert.Equal(3, report.TranslationsCreated);
            Assert.Equal(new[] { "Oficina", "Caja de escalera", "Vestíbulo de ascensores" },
                host.CapturedItems.Select(i => i.TranslatedText).ToArray());
            Assert.DoesNotContain(host.CapturedItems, i => i.Source.Text == "厨房");
            Assert.True(host.CapturedItems.All(i => i.TargetX > 200));
        }

        [Fact]
        public void TargetLanguage_CanBeManuallySelectedAndChangesEveryOutput()
        {
            var source = "办公室、会议室、消防控制室、地下车库";
            var provider = new BimTranslate.Core.Translation.GlossaryTranslationProvider();

            var english = provider.Translate(source, TargetLanguage.English).TranslatedText;
            var french = provider.Translate(source, TargetLanguage.French).TranslatedText;
            var spanish = provider.Translate(source, TargetLanguage.Spanish).TranslatedText;

            Assert.Equal("Office, Meeting Room, Fire Control Room, Underground Garage", english);
            Assert.Equal("Bureau, Salle de réunion, Poste de contrôle incendie, Parking souterrain", french);
            Assert.Equal("Oficina, Sala de reuniones, Sala de control de incendios, Garaje subterráneo", spanish);
            Assert.NotEqual(english, french);
            Assert.NotEqual(english, spanish);
            Assert.NotEqual(french, spanish);
        }

        [Fact]
        public void CustomColorAndFont_ArePassedThroughUnchangedToHost()
        {
            var host = new RecordingHost().Add("d1", Text("1", "v1", "办公室", 0, 0, 100, 40));
            var color = new TextColor(0x12, 0x34, 0x56);
            var settings = new TranslationSettings
            {
                Language = TargetLanguage.English,
                Placement = TranslationPlacement.Below,
                Color = color,
                FontName = "Verdana"
            };

            new TranslationService().Execute(host, new[] { "d1" }, settings);

            Assert.Equal(color, host.CapturedSettings.Color);
            Assert.Equal("#123456", host.CapturedSettings.Color.Hex);
            Assert.Equal("Verdana", host.CapturedSettings.FontName);
            Assert.Equal(3.5, host.CapturedSettings.FontHeightMillimeters, 6);
        }

        [Fact]
        public void EmptyDrawing_ReturnsFriendlyReportWithoutError()
        {
            var host = new RecordingHost { PlatformName = "Autodesk Revit 2024" }.Add("empty");

            var report = new TranslationService().Execute(host, new[] { "empty" }, new TranslationSettings());

            Assert.Equal(0, report.TextsFound);
            Assert.Equal(0, report.TranslationsCreated);
            Assert.Equal(0, report.FailedCount);
            Assert.Contains(report.Warnings, w => w.Contains("没有可翻译"));
            Assert.Null(host.CapturedItems);
            var summary = report.BuildSummary("Autodesk Revit 2024", TargetLanguage.English, TranslationPlacement.Right);
            Assert.Contains("没有可翻译", summary);
        }
    }
}