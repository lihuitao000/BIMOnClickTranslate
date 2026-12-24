namespace BimTranslate.Core.Models
{
    /// <summary>一条待写入宿主的译文（包含计算后的放置点）。</summary>
    public sealed class TranslationItem
    {
        public TranslationItem(TranslatableText source, string translatedText, double targetX, double targetY)
        {
            Source = source;
            TranslatedText = translatedText;
            TargetX = targetX;
            TargetY = targetY;
        }

        /// <summary>对应的原文条目。</summary>
        public TranslatableText Source { get; }

        /// <summary>译文内容。</summary>
        public string TranslatedText { get; }

        /// <summary>译文文本区域左上角目标 X。</summary>
        public double TargetX { get; }

        /// <summary>译文文本区域左上角目标 Y。</summary>
        public double TargetY { get; }
    }
}