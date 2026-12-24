using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using BimTranslate.Core.Host;
using BimTranslate.Core.Models;
using Glodon.Gap.DB;

namespace BimTranslate.Shuwei
{
    /// <summary>
    /// 数维房建（GNA）宿主适配器：读取所选图纸视口对应模型视图中的富文本注释、门窗编号与房间注释，
    /// 通过专用文字样式在原文右侧或下侧创建新的 AnnotationRichText 译文。
    /// </summary>
    public sealed class ShuweiTranslationHost : ITranslationHost
    {
        private const string StylePrefix = "BIMTranslate_";
        private const double DefaultTextHeightMillimeters = 3.5;

        private readonly Document _doc;
        private readonly ElementId _activeModelViewId;
        private Dictionary<long, List<RawAnnotation>> _annotationsByView;

        public ShuweiTranslationHost(Document document, ElementId activeModelViewId)
        {
            _doc = document ?? throw new ArgumentNullException(nameof(document));
            _activeModelViewId = activeModelViewId;
        }

        public string PlatformName
        {
            get { return "数维房建（GNA 建筑）"; }
        }

        public IReadOnlyList<DrawingInfo> GetDrawings()
        {
            EnsureIndex();
            var result = new List<DrawingInfo>();
            var activeId = IsValidId(_activeModelViewId) ? _activeModelViewId.Int64Value : long.MinValue;

            var layouts = GetLayouts();
            foreach (var layout in layouts)
            {
                var viewIds = ResolveSheetViewIds(layout);
                var count = viewIds.Sum(CountAnnotations);
                var isActive = activeId != long.MinValue && viewIds.Contains(activeId);
                var name = layout.Name ?? "未命名图纸";
                result.Add(new DrawingInfo(SheetKey(layout.Id), name, "图纸", count, isActive));
            }

            foreach (var view in GetTwoDimensionalViews())
            {
                var count = CountAnnotations(view.Id.Int64Value);
                var isActive = activeId != long.MinValue && view.Id.Int64Value == activeId;
                result.Add(new DrawingInfo(ViewKey(view.Id), view.Name ?? "未命名视图", "视图", count, isActive));
            }

            return result;
        }

        public IReadOnlyList<string> GetDefaultDrawingIds()
        {
            if (!IsValidId(_activeModelViewId))
            {
                return new List<string>();
            }

            var active = _activeModelViewId.Int64Value;
            foreach (var layout in GetLayouts())
            {
                if (ResolveSheetViewIds(layout).Contains(active))
                {
                    return new List<string> { SheetKey(layout.Id) };
                }
            }

            var element = _doc.GetElement(_activeModelViewId) as ModelView;
            if (element != null && element.ViewType == ModelViewType.TwoDimensional)
            {
                return new List<string> { ViewKey(_activeModelViewId) };
            }

            return new List<string>();
        }

        public IReadOnlyList<TranslatableText> ReadTexts(IReadOnlyList<string> drawingIds)
        {
            EnsureIndex();
            var result = new List<TranslatableText>();
            if (drawingIds == null || drawingIds.Count == 0)
            {
                return result;
            }

            var viewIds = new List<long>();
            var seenViews = new HashSet<long>();
            foreach (var drawingId in drawingIds)
            {
                foreach (var viewId in ResolveDrawingViewIds(drawingId))
                {
                    if (seenViews.Add(viewId))
                    {
                        viewIds.Add(viewId);
                    }
                }
            }

            var seenElements = new HashSet<long>();
            foreach (var viewId in viewIds)
            {
                List<RawAnnotation> annotations;
                if (!_annotationsByView.TryGetValue(viewId, out annotations))
                {
                    continue;
                }

                foreach (var annotation in annotations)
                {
                    if (!seenElements.Add(annotation.ElementId))
                    {
                        continue;
                    }

                    result.Add(new TranslatableText(
                        annotation.ElementId.ToString(CultureInfo.InvariantCulture),
                        viewId.ToString(CultureInfo.InvariantCulture),
                        annotation.Text,
                        annotation.X,
                        annotation.Y,
                        annotation.Width,
                        annotation.Height,
                        annotation.FontHeight));
                }
            }

            return result;
        }

        public IReadOnlyList<string> GetAvailableFonts()
        {
            var fonts = new List<string>();
            try
            {
                var config = RichTextFontsConfig.Get();
                if (config != null && config.BuiltInTrueTypeFonts != null)
                {
                    foreach (var font in config.BuiltInTrueTypeFonts)
                    {
                        if (!string.IsNullOrWhiteSpace(font) && !fonts.Contains(font, StringComparer.OrdinalIgnoreCase))
                        {
                            fonts.Add(font.Trim());
                        }
                    }
                }
            }
            catch (Exception)
            {
                // 字体配置不可用时使用通用回退列表。
            }

            if (fonts.Count == 0)
            {
                fonts.AddRange(new[] { "Arial", "Calibri", "Times New Roman", "Verdana" });
            }

            fonts.Sort(StringComparer.OrdinalIgnoreCase);
            return fonts;
        }

        public TranslationApplyResult Apply(IReadOnlyList<TranslationItem> items, TranslationSettings settings)
        {
            EnsureIndex();
            var result = new TranslationApplyResult();
            if (items == null || items.Count == 0)
            {
                return result;
            }

            ElementId styleId;
            try
            {
                styleId = EnsureTextStyle(settings);
            }
            catch (Exception ex)
            {
                result.FailedCount = items.Count;
                result.Errors.Add("创建译文文字样式失败：" + ex.Message);
                return result;
            }

            if (!IsValidId(styleId))
            {
                result.FailedCount = items.Count;
                result.Errors.Add("无法创建译文文字样式。");
                return result;
            }

            Transaction transaction = null;
            try
            {
                transaction = new Transaction(_doc, "BIM 图纸一键翻译 - 写入译文");
                transaction.Start();

                foreach (var item in items)
                {
                    try
                    {
                        ElementId viewId;
                        if (!TryParseId(item.Source.ViewId, out viewId) || !(_doc.GetElement(viewId) is ModelView))
                        {
                            result.FailedCount++;
                            result.Errors.Add("写入失败（" + Shorten(item.Source.Text) + "）：找不到目标模型视图。");
                            continue;
                        }

                        var z = 0.0;
                        List<RawAnnotation> annotations;
                        long sourceId;
                        if (long.TryParse(item.Source.ElementId, NumberStyles.Integer, CultureInfo.InvariantCulture, out sourceId)
                            && _annotationsByView.TryGetValue(viewId.Int64Value, out annotations))
                        {
                            var source = annotations.FirstOrDefault(a => a.ElementId == sourceId);
                            if (source != null)
                            {
                                z = source.Z;
                            }
                        }

                        var point = new Vector3d(item.TargetX, item.TargetY, z);
                        var options = AnnotationTextOptions.Create(styleId, TextHorizontalAlignmentType.Left, TextVerticalAlignmentType.Top);
                        var created = AnnotationRichText.Create(_doc, viewId, point, item.TranslatedText, options);
                        if (created == null)
                        {
                            result.FailedCount++;
                            result.Errors.Add("写入失败（" + Shorten(item.Source.Text) + "）：宿主未返回新注释。");
                        }
                        else
                        {
                            result.CreatedCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        result.FailedCount++;
                        result.Errors.Add("写入失败（" + Shorten(item.Source.Text) + "）：" + ex.Message);
                    }
                }

                transaction.Commit();
                return result;
            }
            catch (Exception ex)
            {
                try
                {
                    if (transaction != null)
                    {
                        transaction.RollBack();
                    }
                }
                catch (Exception)
                {
                    // 保留原始错误信息。
                }

                result.CreatedCount = 0;
                result.FailedCount = items.Count;
                result.Errors.Add("写入事务失败，已回滚：" + ex.Message);
                return result;
            }
        }

        private ElementId EnsureTextStyle(TranslationSettings settings)
        {
            var styleName = BuildStyleName(settings);
            var existing = new ElementCollector(_doc)
                .OfClass(typeof(TextStyle))
                .ToElements()
                .OfType<TextStyle>()
                .FirstOrDefault(s => string.Equals(s.Name, styleName, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                return existing.Id;
            }

            var fontName = ResolveFontName(settings.FontName);
            Transaction transaction = null;
            try
            {
                transaction = new Transaction(_doc, "BIM 图纸一键翻译 - 创建文字样式");
                transaction.Start();
                var style = TextStyle.Create(_doc, styleName, false, false, false);
                style.UseSmartColor = false;
                style.FontColor = new Color(settings.Color.R, settings.Color.G, settings.Color.B);
                style.FontHeight = settings.FontHeightMillimeters;
                style.IsMultiShxFont = false;
                if (!string.IsNullOrEmpty(fontName))
                {
                    style.FontName = fontName;
                }

                transaction.Commit();
                return style.Id;
            }
            catch (Exception)
            {
                if (transaction != null)
                {
                    try
                    {
                        transaction.RollBack();
                    }
                    catch (Exception)
                    {
                        // 忽略回滚异常。
                    }
                }

                throw;
            }
        }

        private string ResolveFontName(string requested)
        {
            var fonts = GetAvailableFonts();
            if (!string.IsNullOrWhiteSpace(requested))
            {
                var match = fonts.FirstOrDefault(f => string.Equals(f, requested.Trim(), StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    return match;
                }
            }

            var arial = fonts.FirstOrDefault(f => string.Equals(f, "Arial", StringComparison.OrdinalIgnoreCase));
            return arial ?? (fonts.Count > 0 ? fonts[0] : requested);
        }

        private static string BuildStyleName(TranslationSettings settings)
        {
            var font = new string((settings.FontName ?? "Arial").Where(c => char.IsLetterOrDigit(c)).ToArray());
            if (font.Length > 24)
            {
                font = font.Substring(0, 24);
            }

            if (font.Length == 0)
            {
                font = "Arial";
            }

            return StylePrefix + settings.Language.GetCode() + "_" + font + "_" + settings.Color.Hex.TrimStart('#');
        }

        private void EnsureIndex()
        {
            if (_annotationsByView != null)
            {
                return;
            }

            var index = new Dictionary<long, List<RawAnnotation>>();
            try
            {
                var richTexts = new ElementCollector(_doc).OfClass(typeof(AnnotationRichText)).ToElements();
                if (richTexts != null)
                {
                    foreach (var element in richTexts)
                    {
                        var annotation = element as AnnotationRichText;
                        if (annotation == null || IsGeneratedStyle(annotation.TextStyleId) || !IsValidId(annotation.ModelViewId))
                        {
                            continue;
                        }

                        var text = StripAcadMarkup(annotation.Text);
                        var anchor = annotation.AnchorPosition;
                        if (string.IsNullOrWhiteSpace(text) || anchor == null)
                        {
                            continue;
                        }

                        var fontHeight = annotation.CharHeight > 0 ? annotation.CharHeight : DefaultTextHeightMillimeters;
                        var width = annotation.TextRegionWidth > 0 ? annotation.TextRegionWidth : EstimateWidth(text, fontHeight);
                        var height = annotation.TextRegionHeight > 0 ? annotation.TextRegionHeight : fontHeight;
                        var left = anchor.X;
                        var top = anchor.Y;
                        switch (annotation.TextHorizontalAlignment)
                        {
                            case TextHorizontalAlignmentType.Center:
                                left -= width / 2.0;
                                break;
                            case TextHorizontalAlignmentType.Right:
                                left -= width;
                                break;
                        }

                        switch (annotation.TextVerticalAlignment)
                        {
                            case TextVerticalAlignmentType.Center:
                                top += height / 2.0;
                                break;
                            case TextVerticalAlignmentType.Bottom:
                                top += height;
                                break;
                        }

                        AddRaw(index, new RawAnnotation
                        {
                            ElementId = annotation.Id.Int64Value,
                            ViewId = annotation.ModelViewId.Int64Value,
                            Text = text,
                            X = left,
                            Y = top,
                            Width = width,
                            Height = height,
                            Z = anchor.Z,
                            FontHeight = fontHeight
                        });
                    }
                }
            }
            catch (Exception)
            {
                // 富文本注释读取失败时继续尝试标签类注释。
            }

            try
            {
                var doorWindowTags = new ElementCollector(_doc).OfClass(typeof(DoorWindowNumberAnnotation)).ToElements();
                if (doorWindowTags != null)
                {
                    foreach (var element in doorWindowTags)
                    {
                        var tag = element as DoorWindowNumberAnnotation;
                        if (tag == null || string.IsNullOrWhiteSpace(tag.TextContent) || !IsValidId(tag.ModelViewId))
                        {
                            continue;
                        }

                        var position = tag.AnnotationPosition;
                        if (position == null)
                        {
                            continue;
                        }

                        var height = DefaultTextHeightMillimeters;
                        AddRaw(index, new RawAnnotation
                        {
                            ElementId = tag.Id.Int64Value,
                            ViewId = tag.ModelViewId.Int64Value,
                            Text = tag.TextContent,
                            X = position.X,
                            Y = position.Y + height / 2.0,
                            Width = EstimateWidth(tag.TextContent, height),
                            Height = height,
                            Z = position.Z,
                            FontHeight = height
                        });
                    }
                }
            }
            catch (Exception)
            {
                // 门窗编号读取失败时忽略该类型。
            }

            try
            {
                var roomAnnotations = new ElementCollector(_doc).OfClass(typeof(RoomAnnotation)).ToElements();
                if (roomAnnotations != null)
                {
                    foreach (var element in roomAnnotations)
                    {
                        var annotation = element as RoomAnnotation;
                        if (annotation == null || string.IsNullOrWhiteSpace(annotation.RoomName) || !IsValidId(annotation.ModelViewId))
                        {
                            continue;
                        }

                        var position = annotation.AnnotationPosition;
                        if (position == null)
                        {
                            continue;
                        }

                        var height = DefaultTextHeightMillimeters;
                        AddRaw(index, new RawAnnotation
                        {
                            ElementId = annotation.Id.Int64Value,
                            ViewId = annotation.ModelViewId.Int64Value,
                            Text = annotation.RoomName,
                            X = position.X,
                            Y = position.Y + height / 2.0,
                            Width = EstimateWidth(annotation.RoomName, height),
                            Height = height,
                            Z = position.Z,
                            FontHeight = height
                        });
                    }
                }
            }
            catch (Exception)
            {
                // 房间注释读取失败时忽略该类型。
            }

            _annotationsByView = index;
        }

        private static void AddRaw(Dictionary<long, List<RawAnnotation>> index, RawAnnotation annotation)
        {
            List<RawAnnotation> list;
            if (!index.TryGetValue(annotation.ViewId, out list))
            {
                list = new List<RawAnnotation>();
                index[annotation.ViewId] = list;
            }

            list.Add(annotation);
        }

        private bool IsGeneratedStyle(ElementId styleId)
        {
            if (!IsValidId(styleId))
            {
                return false;
            }

            try
            {
                var style = _doc.GetElement(styleId) as TextStyle;
                return style != null && style.Name != null && style.Name.StartsWith(StylePrefix, StringComparison.Ordinal);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private List<DrawingLayout> GetLayouts()
        {
            try
            {
                return new ElementCollector(_doc)
                    .OfClass(typeof(DrawingLayout))
                    .ToElements()
                    .OfType<DrawingLayout>()
                    .OrderBy(l => l.Name ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception)
            {
                return new List<DrawingLayout>();
            }
        }

        private List<ModelView> GetTwoDimensionalViews()
        {
            try
            {
                return new ElementCollector(_doc)
                    .OfClass(typeof(ModelView))
                    .ToElements()
                    .OfType<ModelView>()
                    .Where(v => v.ViewType == ModelViewType.TwoDimensional)
                    .OrderBy(v => v.Name ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception)
            {
                return new List<ModelView>();
            }
        }

        private List<long> ResolveSheetViewIds(DrawingLayout layout)
        {
            var result = new List<long>();
            if (layout == null)
            {
                return result;
            }

            try
            {
                var viewports = layout.GetAllViewports();
                if (viewports != null)
                {
                    foreach (var viewport in viewports)
                    {
                        if (viewport != null && IsValidId(viewport.ModelViewId))
                        {
                            AddDistinct(result, viewport.ModelViewId.Int64Value);
                        }
                    }
                }
            }
            catch (Exception)
            {
                // 忽略单个图纸视口读取异常。
            }

            if (IsValidId(layout.ModelViewId))
            {
                AddDistinct(result, layout.ModelViewId.Int64Value);
            }

            return result;
        }

        private List<long> ResolveDrawingViewIds(string drawingId)
        {
            var result = new List<long>();
            if (string.IsNullOrWhiteSpace(drawingId))
            {
                return result;
            }

            try
            {
                if (drawingId.StartsWith("sheet:", StringComparison.Ordinal))
                {
                    ElementId id;
                    if (TryParseId(drawingId.Substring(6), out id))
                    {
                        var layout = _doc.GetElement(id) as DrawingLayout;
                        if (layout != null)
                        {
                            result.AddRange(ResolveSheetViewIds(layout));
                        }
                    }
                }
                else if (drawingId.StartsWith("view:", StringComparison.Ordinal))
                {
                    ElementId id;
                    if (TryParseId(drawingId.Substring(5), out id) && _doc.GetElement(id) is ModelView)
                    {
                        result.Add(id.Int64Value);
                    }
                }
            }
            catch (Exception)
            {
                // 无效标识返回空集合。
            }

            return result;
        }

        private int CountAnnotations(long viewId)
        {
            List<RawAnnotation> list;
            return _annotationsByView.TryGetValue(viewId, out list) ? list.Count : 0;
        }

        private static void AddDistinct(List<long> list, long value)
        {
            if (!list.Contains(value))
            {
                list.Add(value);
            }
        }

        private static bool IsValidId(ElementId id)
        {
            return id != null && id.IsValid();
        }

        private static bool TryParseId(string value, out ElementId id)
        {
            long raw;
            if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out raw))
            {
                id = new ElementId(raw);
                return true;
            }

            id = null;
            return false;
        }

        /// <summary>去掉 CAD 富文本控制码（如 \A1;、\fSimSun|b0|i0|c134|p2;），只保留可翻译的纯文本。</summary>
        private static string StripAcadMarkup(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            if (text.IndexOf('\\') < 0 && text.IndexOf('{') < 0 && text.IndexOf('}') < 0)
            {
                return text;
            }

            var value = text.Replace("\\P", "\n").Replace("\\~", " ");
            value = Regex.Replace(value, @"\\[A-Za-z][^;]*;", string.Empty);
            value = value.Replace("{", string.Empty).Replace("}", string.Empty);
            return value.Trim();
        }

        private static double EstimateWidth(string text, double fontHeight)
        {
            var longest = 1;
            if (!string.IsNullOrEmpty(text))
            {
                foreach (var line in text.Split('\n'))
                {
                    if (line.Length > longest)
                    {
                        longest = line.Length;
                    }
                }
            }

            return longest * fontHeight * 0.6;
        }

        private static string Shorten(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var singleLine = text.Replace("\r", " ").Replace("\n", " ").Trim();
            return singleLine.Length <= 16 ? singleLine : singleLine.Substring(0, 16) + "…";
        }

        private static string SheetKey(ElementId id)
        {
            return "sheet:" + id.Int64Value.ToString(CultureInfo.InvariantCulture);
        }

        private static string ViewKey(ElementId id)
        {
            return "view:" + id.Int64Value.ToString(CultureInfo.InvariantCulture);
        }

        private sealed class RawAnnotation
        {
            public long ElementId;
            public long ViewId;
            public string Text;
            public double X;
            public double Y;
            public double Width;
            public double Height;
            public double Z;
            public double FontHeight;
        }
    }
}