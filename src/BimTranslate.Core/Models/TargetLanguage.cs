using System;

namespace BimTranslate.Core.Models
{
    /// <summary>目标翻译语言。</summary>
    public enum TargetLanguage
    {
        English = 0,
        French = 1,
        Spanish = 2
    }

    public static class TargetLanguageExtensions
    {
        /// <summary>语言的中文显示名（用于界面与报告）。</summary>
        public static string GetChineseName(this TargetLanguage language)
        {
            switch (language)
            {
                case TargetLanguage.English: return "英语";
                case TargetLanguage.French: return "法语";
                case TargetLanguage.Spanish: return "西班牙语";
                default: throw new ArgumentOutOfRangeException(nameof(language));
            }
        }

        /// <summary>语言的自称（用于界面选项）。</summary>
        public static string GetNativeName(this TargetLanguage language)
        {
            switch (language)
            {
                case TargetLanguage.English: return "English";
                case TargetLanguage.French: return "Français";
                case TargetLanguage.Spanish: return "Español";
                default: throw new ArgumentOutOfRangeException(nameof(language));
            }
        }

        /// <summary>语言代码，用于样式命名与文件命名。</summary>
        public static string GetCode(this TargetLanguage language)
        {
            switch (language)
            {
                case TargetLanguage.English: return "EN";
                case TargetLanguage.French: return "FR";
                case TargetLanguage.Spanish: return "ES";
                default: throw new ArgumentOutOfRangeException(nameof(language));
            }
        }

        /// <summary>预览示例词，用于界面实时预览。</summary>
        public static string GetPreviewWord(this TargetLanguage language)
        {
            switch (language)
            {
                case TargetLanguage.English: return "Office";
                case TargetLanguage.French: return "Bureau";
                case TargetLanguage.Spanish: return "Oficina";
                default: throw new ArgumentOutOfRangeException(nameof(language));
            }
        }
    }
}
