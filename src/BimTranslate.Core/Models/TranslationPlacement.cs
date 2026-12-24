namespace BimTranslate.Core.Models
{
    /// <summary>译文相对原文的放置位置。</summary>
    public enum TranslationPlacement
    {
        /// <summary>放在原文右侧。</summary>
        Right = 0,

        /// <summary>放在原文下侧。</summary>
        Below = 1
    }

    public static class TranslationPlacementExtensions
    {
        public static string GetDisplayName(this TranslationPlacement placement)
        {
            return placement == TranslationPlacement.Right ? "右侧（Right）" : "下侧（Below）";
        }
    }
}
