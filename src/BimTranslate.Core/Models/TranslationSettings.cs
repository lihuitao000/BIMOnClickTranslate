using System;
using System.Collections.Generic;

namespace BimTranslate.Core.Models
{
    /// <summary>一次翻译任务的用户设置。</summary>
    public sealed class TranslationSettings
    {
        public TranslationSettings()
        {
            Language = TargetLanguage.English;
            Placement = TranslationPlacement.Right;
            Color = TextColor.Parse("#D32F2F");
            FontName = "Arial";
            FontHeightMillimeters = 3.5;
            GapRatio = 0.35;
        }

        /// <summary>目标语言。</summary>
        public TargetLanguage Language { get; set; }

        /// <summary>译文放置位置：右侧或下侧。</summary>
        public TranslationPlacement Placement { get; set; }

        /// <summary>译文颜色。</summary>
        public TextColor Color { get; set; }

        /// <summary>译文 TrueType 字体名称。</summary>
        public string FontName { get; set; }

        /// <summary>译文文字高度（毫米，数维使用；Revit 沿用原文字样式高度）。</summary>
        public double FontHeightMillimeters { get; set; }

        /// <summary>译文与原文的间距系数，实际间距 = 原文高度 × GapRatio。</summary>
        public double GapRatio { get; set; }

        /// <summary>校验设置，不合法时抛出 ArgumentException。</summary>
        public void Validate()
        {
            if (!Enum.IsDefined(typeof(TargetLanguage), Language))
            {
                throw new ArgumentException("不支持的目标语言。", nameof(Language));
            }

            if (!Enum.IsDefined(typeof(TranslationPlacement), Placement))
            {
                throw new ArgumentException("不支持的放置位置。", nameof(Placement));
            }

            if (string.IsNullOrWhiteSpace(FontName))
            {
                throw new ArgumentException("字体名称不能为空。", nameof(FontName));
            }

            if (double.IsNaN(GapRatio) || double.IsInfinity(GapRatio) || GapRatio < 0 || GapRatio > 10)
            {
                throw new ArgumentException("间距系数必须在 0 到 10 之间。", nameof(GapRatio));
            }

            if (double.IsNaN(FontHeightMillimeters) || double.IsInfinity(FontHeightMillimeters)
                || FontHeightMillimeters < 0.5 || FontHeightMillimeters > 500)
            {
                throw new ArgumentException("文字高度必须在 0.5 到 500 毫米之间。", nameof(FontHeightMillimeters));
            }
        }
    }

    /// <summary>界面可选的颜色预设。</summary>
    public sealed class ColorPreset
    {
        public ColorPreset(string name, string hex)
        {
            Name = name;
            Color = TextColor.Parse(hex);
        }

        public string Name { get; }
        public TextColor Color { get; }

        public static IReadOnlyList<ColorPreset> Defaults
        {
            get
            {
                return new[]
                {
                    new ColorPreset("红色", "#D32F2F"),
                    new ColorPreset("蓝色", "#1565C0"),
                    new ColorPreset("绿色", "#2E7D32"),
                    new ColorPreset("橙色", "#EF6C00"),
                    new ColorPreset("紫色", "#6A1B9A"),
                    new ColorPreset("青色", "#00838F"),
                    new ColorPreset("黑色", "#000000"),
                    new ColorPreset("灰色", "#616161")
                };
            }
        }
    }
}
