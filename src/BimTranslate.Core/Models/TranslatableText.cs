namespace BimTranslate.Core.Models
{
    /// <summary>
    /// 从宿主图纸中读取到的一条待翻译文字。
    /// 坐标系：X 向右、Y 向上；X/Y 为原文文本区域左上角，Width/Height 为文本区域尺寸（宿主内部单位）。
    /// </summary>
    public sealed class TranslatableText
    {
        public TranslatableText(string elementId, string viewId, string text, double x, double y, double width, double height, double fontHeight)
        {
            ElementId = elementId;
            ViewId = viewId;
            Text = text;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            FontHeight = fontHeight;
        }

        /// <summary>宿主文字图元标识（不透明字符串）。</summary>
        public string ElementId { get; }

        /// <summary>文字所属视图/图纸标识（不透明字符串）。</summary>
        public string ViewId { get; }

        /// <summary>原文文字。</summary>
        public string Text { get; }

        /// <summary>原文文本区域左上角 X。</summary>
        public double X { get; }

        /// <summary>原文文本区域左上角 Y。</summary>
        public double Y { get; }

        /// <summary>原文文本区域宽度。</summary>
        public double Width { get; }

        /// <summary>原文文本区域高度。</summary>
        public double Height { get; }

        /// <summary>原文字高（宿主单位，可能为 0 表示未知）。</summary>
        public double FontHeight { get; }
    }
}