using System;
using BimTranslate.Core.Models;

namespace BimTranslate.Core.Placement
{
    /// <summary>译文左上角坐标。</summary>
    public struct Point2D
    {
        public Point2D(double x, double y)
        {
            X = x;
            Y = y;
        }

        public double X { get; }
        public double Y { get; }
    }

    /// <summary>
    /// 译文放置计算。坐标系约定：X 向右、Y 向上；原文位置以“文本区域左上角”表达。
    /// - 右侧：译文左上角 = (x + width + gap, y)
    /// - 下侧：译文左上角 = (x, y - height - gap)
    /// 其中 gap = max(0, 原文高度) × GapRatio。
    /// 两个平台（Revit 模型坐标、数维图纸坐标）都遵循 Y 轴向上的约定。
    /// </summary>
    public static class PlacementCalculator
    {
        public static Point2D Calculate(TranslatableText text, TranslationSettings settings)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            var width = Math.Max(0, text.Width);
            var height = Math.Max(0, text.Height);
            var gap = height * Math.Max(0, settings.GapRatio);

            if (settings.Placement == TranslationPlacement.Right)
            {
                return new Point2D(text.X + width + gap, text.Y);
            }

            return new Point2D(text.X, text.Y - height - gap);
        }
    }
}