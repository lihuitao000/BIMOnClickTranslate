using System;
using System.Globalization;

namespace BimTranslate.Core.Models
{
    /// <summary>与宿主无关的 RGB 颜色。</summary>
    public struct TextColor : IEquatable<TextColor>
    {
        public TextColor(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }

        public byte R { get; }
        public byte G { get; }
        public byte B { get; }

        public string Hex
        {
            get { return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", R, G, B); }
        }

        /// <summary>解析 #RRGGBB 或 RRGGBB 格式的颜色。</summary>
        public static TextColor Parse(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex))
            {
                throw new FormatException("颜色值不能为空。");
            }

            var value = hex.Trim();
            if (value[0] == '#')
            {
                value = value.Substring(1);
            }

            if (value.Length != 6)
            {
                throw new FormatException("颜色值必须是 #RRGGBB 格式：" + hex);
            }

            byte r;
            byte g;
            byte b;
            if (!byte.TryParse(value.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)
                || !byte.TryParse(value.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)
                || !byte.TryParse(value.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b))
            {
                throw new FormatException("颜色值必须是 #RRGGBB 格式：" + hex);
            }

            return new TextColor(r, g, b);
        }

        public bool Equals(TextColor other)
        {
            return R == other.R && G == other.G && B == other.B;
        }

        public override bool Equals(object obj)
        {
            return obj is TextColor && Equals((TextColor)obj);
        }

        public override int GetHashCode()
        {
            return (R << 16) | (G << 8) | B;
        }

        public override string ToString()
        {
            return Hex;
        }
    }
}
