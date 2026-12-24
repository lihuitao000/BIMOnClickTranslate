using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Mechanical;
using BimTranslate.Core.Host;
using BimTranslate.Core.Models;

namespace BimTranslate.Revit
{
    /// <summary>
    /// Revit 宿主适配器：读取图纸/视图中的 TextNote、独立标签与房间/面积/空间标签，
    /// 并通过专用文字类型（字体 + 颜色）在原文右侧或下侧创建译文 TextNote。
    /// </summary>
    public sealed class RevitTranslationHost : ITranslationHost
    {
        private const string StylePrefix = "BIMTranslate_";
        private const double MillimetersPerFoot = 304.8;
        private const double DefaultTagTextHeightMillimeters = 3.0;

        private readonly Document _doc;
        private readonly View _activeView;
        private readonly Dictionary<string, double> _zByElementId = new Dictionary<string, double>(StringComparer.Ordinal);

        public RevitTranslationHost(Document document, View activeView)
        {
            _doc = document ?? throw new ArgumentNullException(nameof(document));
            _activeView = activeView;
        }

        public string PlatformName
        {
            get { return "Autodesk Revit " + _doc.Application.VersionNumber; }
        }

        public IReadOnlyList<DrawingInfo> GetDrawings()
        {
            var result = new List<DrawingInfo>();
            var countCache = new Dictionary<long, int>();

            var sheets = new FilteredElementCollector(_doc)
                .OfClass(typeof(ViewSheet))
                .WhereElementIsNotElementType()
                .Cast<ViewSheet>()
                .Where(s => !s.IsPlaceholder)
                .OrderBy(s => s.SheetNumber, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase);

            foreach (var sheet in sheets)
            {
                var count = ResolveSheetViews(sheet).Sum(v => CountAnnotations(v, countCache));
                var name = (sheet.SheetNumber + " " + sheet.Name).Trim();
                var isActive = _activeView != null && _activeView.Id.Equals(sheet.Id);
                result.Add(new DrawingInfo(SheetKey(sheet.Id), name, "图纸", count, isActive));
            }

            var views = new FilteredElementCollector(_doc)
                .OfClass(typeof(View))
                .WhereElementIsNotElementType()
                .Cast<View>()
                .Where(IsSelectableView)
                .OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase);

            foreach (var view in views)
            {
                var count = CountAnnotations(view, countCache);
                var isActive = _activeView != null && _activeView.Id.Equals(view.Id);
                result.Add(new DrawingInfo(ViewKey(view.Id), view.Name, GetViewKind(view), count, isActive));
            }

            return result;
        }

        public IReadOnlyList<string> GetDefaultDrawingIds()
        {
            if (_activeView == null)
            {
                return new List<string>();
            }

            if (_activeView is ViewSheet && !((ViewSheet)_activeView).IsPlaceholder)
            {
                return new List<string> { SheetKey(_activeView.Id) };
            }

            if (IsSelectableView(_activeView))
            {
                return new List<string> { ViewKey(_activeView.Id) };
            }

            return new List<string>();
        }

        public IReadOnlyList<TranslatableText> ReadTexts(IReadOnlyList<string> drawingIds)
        {
            var result = new List<TranslatableText>();
            if (drawingIds == null || drawingIds.Count == 0)
            {
                return result;
            }

            var views = new List<View>();
            var seenViews = new HashSet<long>();
            foreach (var drawingId in drawingIds)
            {
                foreach (var view in ResolveDrawingViews(drawingId))
                {
                    if (view != null && seenViews.Add(view.Id.Value))
                    {
                        views.Add(view);
                    }
                }
            }

            var seenElements = new HashSet<string>(StringComparer.Ordinal);
            foreach (var view in views)
            {
                var viewId = view.Id.Value.ToString(CultureInfo.InvariantCulture);
                foreach (var annotation in CollectAnnotations(view))
                {
                    var key = viewId + ":" + annotation.ElementId;
                    if (!seenElements.Add(key))
                    {
                        continue;
                    }

                    _zByElementId[annotation.ElementId] = annotation.Z;
                    result.Add(new TranslatableText(
                        annotation.ElementId,
                        viewId,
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
            try
            {
                return System.Windows.Media.Fonts.SystemFontFamilies
                    .Select(f => f.Source)
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception)
            {
                return new[] { "Arial", "Calibri", "Times New Roman", "Segoe UI" };
            }
        }

        public TranslationApplyResult Apply(IReadOnlyList<TranslationItem> items, TranslationSettings settings)
        {
            var result = new TranslationApplyResult();
            if (items == null || items.Count == 0)
            {
                return result;
            }

            ElementId typeId;
            try
            {
                typeId = EnsureTextNoteType(settings);
            }
            catch (Exception ex)
            {
                result.FailedCount = items.Count;
                result.Errors.Add("创建译文文字样式失败：" + ex.Message);
                return result;
            }

            if (typeId == null || typeId == ElementId.InvalidElementId)
            {
                result.FailedCount = items.Count;
                result.Errors.Add("文档中缺少可用的文字类型（TextNoteType），无法创建译文。");
                return result;
            }

            Transaction transaction = null;
            try
            {
                transaction = new Transaction(_doc, "BIM 一键翻译 - 写入译文");
                transaction.Start();

                foreach (var item in items)
                {
                    try
                    {
                        var view = ResolveView(item.Source.ViewId);
                        if (view == null)
                        {
                            result.FailedCount++;
                            result.Errors.Add("写入失败（" + Shorten(item.Source.Text) + "）：找不到目标视图。");
                            continue;
                        }

                        double z;
                        if (!_zByElementId.TryGetValue(item.Source.ElementId, out z))
                        {
                            z = 0;
                        }

                        var point = new XYZ(item.TargetX, item.TargetY, z);
                        var options = new TextNoteOptions
                        {
                            TypeId = typeId,
                            HorizontalAlignment = HorizontalTextAlignment.Left,
                            VerticalAlignment = VerticalTextAlignment.Top,
                            Rotation = 0
                        };

                        var created = TextNote.Create(_doc, view.Id, point, item.TranslatedText, options);
                        if (created == null)
                        {
                            result.FailedCount++;
                            result.Errors.Add("写入失败（" + Shorten(item.Source.Text) + "）：宿主未返回新文字。");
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
                    if (transaction != null && transaction.GetStatus() == TransactionStatus.Started)
                    {
                        transaction.RollBack();
                    }
                }
                catch (Exception)
                {
                    // 忽略回滚异常，保留原始错误信息。
                }

                result.CreatedCount = 0;
                result.FailedCount = items.Count;
                result.Errors.Add("写入事务失败，已回滚：" + ex.Message);
                return result;
            }
        }

        private ElementId EnsureTextNoteType(TranslationSettings settings)
        {
            var styleName = BuildStyleName(settings);
            var allTypes = new FilteredElementCollector(_doc)
                .OfClass(typeof(TextNoteType))
                .WhereElementIsElementType()
                .Cast<TextNoteType>()
                .ToList();

            var existing = allTypes.FirstOrDefault(t => string.Equals(t.Name, styleName, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                return existing.Id;
            }

            var baseType = allTypes.FirstOrDefault(t => !t.Name.StartsWith(StylePrefix, StringComparison.Ordinal))
                           ?? allTypes.FirstOrDefault();
            if (baseType == null)
            {
                return ElementId.InvalidElementId;
            }

            Transaction transaction = null;
            try
            {
                transaction = new Transaction(_doc, "BIM 一键翻译 - 创建译文文字样式");
                transaction.Start();
                var newType = baseType.Duplicate(styleName) as TextNoteType;
                if (newType == null)
                {
                    throw new InvalidOperationException("无法复制文字类型：" + baseType.Name);
                }

                // 字体/颜色写入失败时保留基准文字类型的原值，避免因用户输入了宿主不识别的字体而整批失败。
                try
                {
                    var fontParameter = newType.get_Parameter(BuiltInParameter.TEXT_FONT);
                    if (fontParameter != null && !fontParameter.IsReadOnly)
                    {
                        fontParameter.Set(settings.FontName);
                    }
                }
                catch (Exception)
                {
                    // 回退为基准文字类型的字体。
                }

                try
                {
                    var colorParameter = newType.get_Parameter(BuiltInParameter.TEXT_COLOR);
                    if (colorParameter != null && !colorParameter.IsReadOnly)
                    {
                        colorParameter.Set(ToRevitColorValue(settings.Color));
                    }
                }
                catch (Exception)
                {
                    // 回退为基准文字类型的颜色。
                }

                transaction.Commit();
                return newType.Id;
            }
            catch (Exception)
            {
                if (transaction != null && transaction.GetStatus() == TransactionStatus.Started)
                {
                    transaction.RollBack();
                }

                throw;
            }
        }

        private static int ToRevitColorValue(TextColor color)
        {
            // Revit 颜色整数按 0x00BBGGRR 编码。
            return color.R | (color.G << 8) | (color.B << 16);
        }

        private static string BuildStyleName(TranslationSettings settings)
        {
            var font = new string((settings.FontName ?? "Arial")
                .Where(c => char.IsLetterOrDigit(c))
                .ToArray());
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

        private List<View> ResolveDrawingViews(string drawingId)
        {
            var result = new List<View>();
            if (string.IsNullOrWhiteSpace(drawingId))
            {
                return result;
            }

            try
            {
                if (drawingId.StartsWith("sheet:", StringComparison.Ordinal))
                {
                    var sheet = _doc.GetElement(ParseElementId(drawingId.Substring(6))) as ViewSheet;
                    if (sheet != null)
                    {
                        result.AddRange(ResolveSheetViews(sheet));
                    }
                }
                else if (drawingId.StartsWith("view:", StringComparison.Ordinal))
                {
                    var view = _doc.GetElement(ParseElementId(drawingId.Substring(5))) as View;
                    if (view != null && IsSelectableView(view))
                    {
                        result.Add(view);
                    }
                }
            }
            catch (Exception)
            {
                // 无效标识返回空列表，由上层报告“没有可翻译文字”。
            }

            return result;
        }

        private List<View> ResolveSheetViews(ViewSheet sheet)
        {
            var result = new List<View>();
            if (sheet == null)
            {
                return result;
            }

            try
            {
                foreach (var viewId in sheet.GetAllPlacedViews())
                {
                    var view = _doc.GetElement(viewId) as View;
                    if (view != null && !view.IsTemplate)
                    {
                        result.Add(view);
                    }
                }
            }
            catch (Exception)
            {
                // 部分占位图纸可能不提供视口集合。
            }

            // 图纸自身也可能直接承载文字注释。
            result.Add(sheet);
            return result;
        }

        private View ResolveView(string viewId)
        {
            try
            {
                return _doc.GetElement(ParseElementId(viewId)) as View;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static ElementId ParseElementId(string value)
        {
            long id;
            if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
            {
                return ElementId.InvalidElementId;
            }

            return new ElementId(id);
        }

        private static bool IsSelectableView(View view)
        {
            if (view == null || view.IsTemplate || view is ViewSheet)
            {
                return false;
            }

            switch (view.ViewType)
            {
                case ViewType.FloorPlan:
                case ViewType.CeilingPlan:
                case ViewType.EngineeringPlan:
                case ViewType.AreaPlan:
                case ViewType.Section:
                case ViewType.Detail:
                case ViewType.Elevation:
                case ViewType.DraftingView:
                    return true;
                default:
                    return false;
            }
        }

        private static string GetViewKind(View view)
        {
            switch (view.ViewType)
            {
                case ViewType.FloorPlan: return "平面图";
                case ViewType.CeilingPlan: return "天花平面";
                case ViewType.EngineeringPlan: return "工程平面";
                case ViewType.AreaPlan: return "面积平面";
                case ViewType.Section: return "剖面图";
                case ViewType.Detail: return "详图";
                case ViewType.Elevation: return "立面图";
                case ViewType.DraftingView: return "绘图视图";
                default: return "视图";
            }
        }

        private int CountAnnotations(View view, Dictionary<long, int> cache)
        {
            int count;
            if (!cache.TryGetValue(view.Id.Value, out count))
            {
                count = CollectAnnotations(view).Count;
                cache[view.Id.Value] = count;
            }

            return count;
        }

        private List<RawAnnotation> CollectAnnotations(View view)
        {
            var result = new List<RawAnnotation>();
            if (view == null || view.IsTemplate)
            {
                return result;
            }

            CollectTextNotes(view, result);

            try
            {
                foreach (var tag in new FilteredElementCollector(_doc, view.Id)
                             .OfClass(typeof(IndependentTag))
                             .WhereElementIsNotElementType()
                             .Cast<IndependentTag>())
                {
                    string text;
                    try
                    {
                        text = tag.TagText;
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    AddTagAnnotation(result, view, tag.Id, text, tag.TagHeadPosition);
                }
            }
            catch (Exception)
            {
                // 单个标签类别读取失败不影响其他注释。
            }

            try
            {
                foreach (var tag in new FilteredElementCollector(_doc, view.Id)
                             .OfClass(typeof(RoomTag))
                             .WhereElementIsNotElementType()
                             .Cast<SpatialElementTag>())
                {
                    AddSpatialTagAnnotation(result, view, tag);
                }

                foreach (var tag in new FilteredElementCollector(_doc, view.Id)
                             .OfClass(typeof(AreaTag))
                             .WhereElementIsNotElementType()
                             .Cast<SpatialElementTag>())
                {
                    AddSpatialTagAnnotation(result, view, tag);
                }

                foreach (var tag in new FilteredElementCollector(_doc, view.Id)
                             .OfClass(typeof(SpaceTag))
                             .WhereElementIsNotElementType()
                             .Cast<SpatialElementTag>())
                {
                    AddSpatialTagAnnotation(result, view, tag);
                }
            }
            catch (Exception)
            {
                // 房间/面积/空间标签读取失败时忽略该类别。
            }

            return result;
        }

        private void CollectTextNotes(View view, List<RawAnnotation> result)
        {
            IEnumerable<TextNote> notes;
            try
            {
                notes = new FilteredElementCollector(_doc, view.Id)
                    .OfClass(typeof(TextNote))
                    .WhereElementIsNotElementType()
                    .Cast<TextNote>();
            }
            catch (Exception)
            {
                return;
            }

            foreach (var note in notes)
            {
                string text;
                try
                {
                    text = note.Text;
                }
                catch (Exception)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(text) || IsGeneratedStyle(note.GetTypeId()))
                {
                    continue;
                }

                double x;
                double y;
                double width;
                double height;
                double z;
                double fontHeight;
                if (!TryGetTextNoteBounds(note, view, out x, out y, out width, out height, out z, out fontHeight))
                {
                    continue;
                }

                result.Add(new RawAnnotation
                {
                    ElementId = note.Id.Value.ToString(CultureInfo.InvariantCulture),
                    Text = text,
                    X = x,
                    Y = y,
                    Width = width,
                    Height = height,
                    Z = z,
                    FontHeight = fontHeight
                });
            }
        }

        private bool TryGetTextNoteBounds(TextNote note, View view, out double x, out double y, out double width, out double height, out double z, out double fontHeight)
        {
            x = y = width = height = z = fontHeight = 0;
            try
            {
                var scale = Math.Max(1, view.Scale);
                var coord = note.Coord;
                var paperWidth = note.Width;
                var paperHeight = note.Height;
                width = paperWidth * scale;
                height = paperHeight * scale;
                fontHeight = height;
                z = coord.Z;

                if (width > 0 && height > 0)
                {
                    switch (note.HorizontalAlignment)
                    {
                        case HorizontalTextAlignment.Center:
                            x = coord.X - width / 2.0;
                            break;
                        case HorizontalTextAlignment.Right:
                            x = coord.X - width;
                            break;
                        default:
                            x = coord.X;
                            break;
                    }

                    switch (note.VerticalAlignment)
                    {
                        case VerticalTextAlignment.Middle:
                            y = coord.Y + height / 2.0;
                            break;
                        case VerticalTextAlignment.Bottom:
                            y = coord.Y + height;
                            break;
                        default:
                            y = coord.Y;
                            break;
                    }

                    return true;
                }
            }
            catch (Exception)
            {
                // 继续尝试包围盒回退。
            }

            try
            {
                var box = note.get_BoundingBox(view);
                if (box != null)
                {
                    x = box.Min.X;
                    y = box.Max.Y;
                    width = box.Max.X - box.Min.X;
                    height = box.Max.Y - box.Min.Y;
                    z = (box.Min.Z + box.Max.Z) / 2.0;
                    fontHeight = height;
                    return width > 0 || height > 0;
                }
            }
            catch (Exception)
            {
                // 无法计算位置，跳过该文字。
            }

            return false;
        }

        private void AddSpatialTagAnnotation(List<RawAnnotation> result, View view, SpatialElementTag tag)
        {
            if (tag == null)
            {
                return;
            }

            try
            {
                AddTagAnnotation(result, view, tag.Id, tag.TagText, tag.TagHeadPosition);
            }
            catch (Exception)
            {
                // 孤立标签或链接标签可能无法读取文字。
            }
        }

        private void AddTagAnnotation(List<RawAnnotation> result, View view, ElementId elementId, string text, XYZ headPosition)
        {
            if (string.IsNullOrWhiteSpace(text) || headPosition == null)
            {
                return;
            }

            var scale = Math.Max(1, view.Scale);
            var height = DefaultTagTextHeightMillimeters / MillimetersPerFoot * scale;
            var width = Math.Max(1, text.Length) * height * 0.6;

            result.Add(new RawAnnotation
            {
                ElementId = elementId.Value.ToString(CultureInfo.InvariantCulture),
                Text = text,
                X = headPosition.X,
                Y = headPosition.Y + height / 2.0,
                Width = width,
                Height = height,
                Z = headPosition.Z,
                FontHeight = height
            });
        }

        private bool IsGeneratedStyle(ElementId typeId)
        {
            try
            {
                var type = _doc.GetElement(typeId) as ElementType;
                return type != null && type.Name != null && type.Name.StartsWith(StylePrefix, StringComparison.Ordinal);
            }
            catch (Exception)
            {
                return false;
            }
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
            return "sheet:" + id.Value.ToString(CultureInfo.InvariantCulture);
        }

        private static string ViewKey(ElementId id)
        {
            return "view:" + id.Value.ToString(CultureInfo.InvariantCulture);
        }

        private sealed class RawAnnotation
        {
            public string ElementId;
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