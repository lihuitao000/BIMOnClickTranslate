using BimTranslate.Core.Models;

namespace BimTranslate.Core.Translation
{
    /// <summary>翻译提供者抽象，便于替换为在线翻译服务或大模型翻译。</summary>
    public interface ITranslationProvider
    {
        /// <summary>翻译单条文字。纯数字/英文/符号原样返回且 IsTranslated=false。</summary>
        TextTranslation Translate(string text, TargetLanguage language);
    }
}