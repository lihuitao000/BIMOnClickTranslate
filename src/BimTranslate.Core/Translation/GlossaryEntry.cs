using System;
using BimTranslate.Core.Models;

namespace BimTranslate.Core.Translation
{
    /// <summary>一条三语对照词条。</summary>
    public sealed class GlossaryEntry
    {
        public GlossaryEntry(string source, string english, string french, string spanish)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                throw new ArgumentException("词条原文不能为空。", nameof(source));
            }

            if (string.IsNullOrWhiteSpace(english) || string.IsNullOrWhiteSpace(french) || string.IsNullOrWhiteSpace(spanish))
            {
                throw new ArgumentException("词条的英/法/西译文均不能为空：" + source, nameof(source));
            }

            Source = source.Trim();
            English = english.Trim();
            French = french.Trim();
            Spanish = spanish.Trim();
        }

        public string Source { get; }
        public string English { get; }
        public string French { get; }
        public string Spanish { get; }

        public string Get(TargetLanguage language)
        {
            switch (language)
            {
                case TargetLanguage.English: return English;
                case TargetLanguage.French: return French;
                case TargetLanguage.Spanish: return Spanish;
                default: throw new ArgumentOutOfRangeException(nameof(language));
            }
        }
    }
}