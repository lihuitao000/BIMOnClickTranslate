using System.Collections.Generic;

namespace BimTranslate.Core.Translation
{
    /// <summary>单条文字的翻译结果。</summary>
    public sealed class TextTranslation
    {
        public TextTranslation(string sourceText, string translatedText, bool isTranslated, IReadOnlyList<string> untranslatedSegments)
        {
            SourceText = sourceText;
            TranslatedText = translatedText;
            IsTranslated = isTranslated;
            UntranslatedSegments = untranslatedSegments ?? new string[0];
        }

        public string SourceText { get; }

        public string TranslatedText { get; }

        /// <summary>是否至少翻译了一个片段。</summary>
        public bool IsTranslated { get; }

        /// <summary>未能翻译而保留原文的中文片段。</summary>
        public IReadOnlyList<string> UntranslatedSegments { get; }

        /// <summary>整条文字是否全部翻译（无剩余未识别中文片段）。</summary>
        public bool IsComplete
        {
            get { return IsTranslated && UntranslatedSegments.Count == 0; }
        }
    }
}