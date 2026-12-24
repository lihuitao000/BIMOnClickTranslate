using System.Collections.Generic;
using BimTranslate.Core.Models;

namespace BimTranslate.Core.Host
{
    /// <summary>宿主批量写入译文后的结果。</summary>
    public sealed class TranslationApplyResult
    {
        public TranslationApplyResult()
        {
            Errors = new List<string>();
        }

        public int CreatedCount { get; set; }
        public int FailedCount { get; set; }
        public IList<string> Errors { get; }
    }

    /// <summary>
    /// 宿主适配接口。Core 只通过该接口读写图纸文字，不依赖 Revit 或数维 SDK，
    /// 便于在两个平台复用同一套翻译、放置与报告逻辑，也便于用假宿主做自动化测试。
    /// </summary>
    public interface ITranslationHost
    {
        /// <summary>宿主平台名称（例如“Autodesk Revit 2024”“数维建筑 GNA”）。</summary>
        string PlatformName { get; }

        /// <summary>列出当前文档中可选图纸/视图。</summary>
        IReadOnlyList<DrawingInfo> GetDrawings();

        /// <summary>默认勾选的图纸/视图标识。</summary>
        IReadOnlyList<string> GetDefaultDrawingIds();

        /// <summary>读取所选图纸/视图中可翻译的文字。</summary>
        IReadOnlyList<TranslatableText> ReadTexts(IReadOnlyList<string> drawingIds);

        /// <summary>获取宿主可用的字体名称。</summary>
        IReadOnlyList<string> GetAvailableFonts();

        /// <summary>将译文批量写入图纸（由适配器负责事务、样式创建与错误隔离）。</summary>
        TranslationApplyResult Apply(IReadOnlyList<TranslationItem> items, TranslationSettings settings);
    }
}