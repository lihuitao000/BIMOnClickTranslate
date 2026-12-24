namespace BimTranslate.Core.Models
{
    /// <summary>可被用户勾选的图纸/视图摘要。</summary>
    public sealed class DrawingInfo
    {
        public DrawingInfo(string id, string name, string kind, int textCount, bool isActive)
        {
            Id = id;
            Name = name;
            Kind = kind;
            TextCount = textCount;
            IsActive = isActive;
        }

        /// <summary>图纸/视图的不透明标识，由宿主适配器解释。</summary>
        public string Id { get; }

        /// <summary>显示名称（图纸编号 + 名称，或视图名称）。</summary>
        public string Name { get; }

        /// <summary>类型说明，例如“图纸”“平面图”。</summary>
        public string Kind { get; }

        /// <summary>可翻译文字数量；未知时为 -1。</summary>
        public int TextCount { get; }

        /// <summary>是否为当前激活的图纸/视图。</summary>
        public bool IsActive { get; }

        public string DisplayName
        {
            get
            {
                var count = TextCount >= 0 ? " · " + TextCount + " 条文字" : string.Empty;
                var active = IsActive ? "（当前）" : string.Empty;
                return "[" + Kind + "] " + Name + active + count;
            }
        }
    }
}