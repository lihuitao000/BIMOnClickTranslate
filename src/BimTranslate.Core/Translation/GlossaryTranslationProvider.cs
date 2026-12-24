using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using BimTranslate.Core.Models;

namespace BimTranslate.Core.Translation
{
    /// <summary>
    /// 离线建筑词汇翻译器（中 → 英/法/西）。
    /// 采用“完整短语优先 + 最长词条匹配 + 常见标注模板”的策略：
    /// 1) 整条文字命中词条时直接返回地道译文；
    /// 2) “200厚混凝土墙”“C30混凝土”“2%坡度”“详见建施-01”等常见工程标注按模板生成；
    /// 3) 其余文字按最长词条切分，数字、拉丁字母、标点原样保留；
    /// 4) 未收录的中文片段保留原文，并在结果中报告，便于通过自定义词表补全。
    /// </summary>
    public sealed class GlossaryTranslationProvider : ITranslationProvider
    {
        private static readonly Regex ThicknessPattern = new Regex(
            @"^(\d+(?:\.\d+)?)\s*(mm|cm|m)?\s*厚\s*(.+)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex GradePattern = new Regex(
            @"^([CM]|MU)(\d+)\s*(.+)$",
            RegexOptions.CultureInvariant);

        private static readonly Regex PercentPattern = new Regex(
            @"^(\d+(?:\.\d+)?)\s*[%％]\s*(.+)$",
            RegexOptions.CultureInvariant);

        private static readonly Regex SeePattern = new Regex(
            @"^(详见|参见|见)\s*(.+)$",
            RegexOptions.CultureInvariant);

        private static readonly Regex ClientDeterminedPattern = new Regex(
            @"^(.+?)\s*由(?:甲方|业主)确定$",
            RegexOptions.CultureInvariant);

        private static readonly Regex SupplierDetailedPattern = new Regex(
            @"^(.+?)\s*由专业厂家深化$",
            RegexOptions.CultureInvariant);

        private static readonly Regex OnSitePattern = new Regex(
            @"^(.+?)\s*现场确定$",
            RegexOptions.CultureInvariant);

        private readonly Dictionary<string, GlossaryEntry> _entries;
        private readonly Dictionary<string, string>[] _termLookup;
        private readonly int _maxKeyLength;

        public GlossaryTranslationProvider()
            : this(DefaultGlossary.CreateEntries())
        {
        }

        public GlossaryTranslationProvider(IEnumerable<GlossaryEntry> entries)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            _entries = new Dictionary<string, GlossaryEntry>(StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                if (entry == null)
                {
                    continue;
                }

                var key = NormalizeKey(entry.Source);
                if (key.Length == 0)
                {
                    continue;
                }

                _entries[key] = entry;
                if (key.Length > _maxKeyLength)
                {
                    _maxKeyLength = key.Length;
                }
            }

            _termLookup = new Dictionary<string, string>[3];
            for (var i = 0; i < _termLookup.Length; i++)
            {
                _termLookup[i] = new Dictionary<string, string>(StringComparer.Ordinal);
            }

            foreach (var pair in _entries)
            {
                _termLookup[(int)TargetLanguage.English][pair.Key] = pair.Value.English;
                _termLookup[(int)TargetLanguage.French][pair.Key] = pair.Value.French;
                _termLookup[(int)TargetLanguage.Spanish][pair.Key] = pair.Value.Spanish;
            }
        }

        public int EntryCount
        {
            get { return _entries.Count; }
        }

        public TextTranslation Translate(string text, TargetLanguage language)
        {
            if (!Enum.IsDefined(typeof(TargetLanguage), language))
            {
                throw new ArgumentOutOfRangeException(nameof(language));
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                return new TextTranslation(text ?? string.Empty, text ?? string.Empty, false, new string[0]);
            }

            var normalizedNewlines = text.Replace("\r\n", "\n").Replace('\r', '\n');
            var lines = normalizedNewlines.Split('\n');
            var outputLines = new string[lines.Length];
            var unknown = new List<string>();
            var anyTranslated = false;

            for (var i = 0; i < lines.Length; i++)
            {
                var line = NormalizeLine(lines[i]).Trim();
                if (line.Length == 0)
                {
                    outputLines[i] = string.Empty;
                    continue;
                }

                var lineUnknown = new List<string>();
                var lineTranslated = TranslateLine(line, language, lineUnknown, out var result);
                outputLines[i] = result;
                if (lineTranslated)
                {
                    anyTranslated = true;
                    foreach (var segment in lineUnknown)
                    {
                        unknown.Add(segment);
                    }
                }
            }

            var translatedText = string.Join("\n", outputLines);
            return anyTranslated
                ? new TextTranslation(text, translatedText, true, Deduplicate(unknown))
                : new TextTranslation(text, text, false, new string[0]);
        }

        private bool TranslateLine(string line, TargetLanguage language, List<string> unknown, out string result)
        {
            GlossaryEntry exact;
            if (_entries.TryGetValue(NormalizeKey(line), out exact))
            {
                result = exact.Get(language);
                return true;
            }

            if (TryTranslatePattern(line, language, unknown, out result))
            {
                return true;
            }

            return TranslateByLongestMatch(line, language, unknown, out result);
        }

        private bool TryTranslatePattern(string line, TargetLanguage language, List<string> unknown, out string result)
        {
            Match match = ThicknessPattern.Match(line);
            if (match.Success)
            {
                var rest = TranslateRemainder(match.Groups[3].Value, language, unknown);
                var unit = match.Groups[2].Success ? match.Groups[2].Value.ToLowerInvariant() : "mm";
                var measure = match.Groups[1].Value + " " + unit;
                if (language == TargetLanguage.English)
                {
                    result = measure + " thick " + SentenceCase(rest);
                }
                else if (language == TargetLanguage.French)
                {
                    result = SentenceCase(rest) + " de " + measure + " d'épaisseur";
                }
                else
                {
                    result = SentenceCase(rest) + " de " + measure + " de espesor";
                }

                return true;
            }

            match = GradePattern.Match(line);
            if (match.Success && ContainsCjk(match.Groups[3].Value))
            {
                var restUnknown = new List<string>();
                var restTranslation = TranslateByLongestMatch(NormalizeLine(match.Groups[3].Value).Trim(), language, restUnknown, out var restText);
                if (restTranslation)
                {
                    unknown.AddRange(restUnknown);
                    var grade = match.Groups[1].Value + match.Groups[2].Value;
                    result = language == TargetLanguage.English
                        ? grade + " " + SentenceCase(restText)
                        : SentenceCase(restText) + " " + grade;
                    return true;
                }
            }

            match = PercentPattern.Match(line);
            if (match.Success && ContainsCjk(match.Groups[2].Value))
            {
                var restUnknown = new List<string>();
                var restTranslation = TranslateByLongestMatch(NormalizeLine(match.Groups[2].Value).Trim(), language, restUnknown, out var restText);
                if (restTranslation)
                {
                    unknown.AddRange(restUnknown);
                    var number = match.Groups[1].Value + "%";
                    if (language == TargetLanguage.English)
                    {
                        result = number + " " + SentenceCase(restText);
                    }
                    else if (language == TargetLanguage.French)
                    {
                        result = SentenceCase(restText) + " de " + match.Groups[1].Value + " %";
                    }
                    else
                    {
                        result = SentenceCase(restText) + " del " + match.Groups[1].Value + " %";
                    }

                    return true;
                }
            }

            match = SeePattern.Match(line);
            if (match.Success)
            {
                var restUnknown = new List<string>();
                var restNormalized = NormalizeLine(match.Groups[2].Value).Trim();
                var restTranslation = TranslateLine(restNormalized, language, restUnknown, out var restText);
                var target = restTranslation ? restText : restNormalized;
                if (restTranslation)
                {
                    unknown.AddRange(restUnknown);
                }
                else
                {
                    unknown.AddRange(CollectUnknownRuns(restNormalized));
                }

                var prefix = language == TargetLanguage.English ? "See" : (language == TargetLanguage.French ? "Voir" : "Ver");
                result = CleanupOutput(prefix + " " + target);
                return true;
            }

            match = ClientDeterminedPattern.Match(line);
            if (match.Success)
            {
                var restUnknown = new List<string>();
                if (TranslateByLongestMatch(NormalizeLine(match.Groups[1].Value).Trim(), language, restUnknown, out var restText))
                {
                    unknown.AddRange(restUnknown);
                    var suffix = language == TargetLanguage.English
                        ? "to be determined by the client"
                        : (language == TargetLanguage.French ? "à définir par le client" : "a definir por el cliente");
                    result = SentenceCase(restText).TrimEnd('.') + " — " + suffix;
                    return true;
                }
            }

            match = SupplierDetailedPattern.Match(line);
            if (match.Success)
            {
                var restUnknown = new List<string>();
                if (TranslateByLongestMatch(NormalizeLine(match.Groups[1].Value).Trim(), language, restUnknown, out var restText))
                {
                    unknown.AddRange(restUnknown);
                    var suffix = language == TargetLanguage.English
                        ? "to be detailed by specialist supplier"
                        : (language == TargetLanguage.French ? "à détailler par un fournisseur spécialisé" : "a detallar por proveedor especializado");
                    result = SentenceCase(restText).TrimEnd('.') + " — " + suffix;
                    return true;
                }
            }

            match = OnSitePattern.Match(line);
            if (match.Success)
            {
                var restUnknown = new List<string>();
                if (TranslateByLongestMatch(NormalizeLine(match.Groups[1].Value).Trim(), language, restUnknown, out var restText))
                {
                    unknown.AddRange(restUnknown);
                    var suffix = language == TargetLanguage.English
                        ? "to be confirmed on site"
                        : (language == TargetLanguage.French ? "à confirmer sur site" : "a confirmar en obra");
                    result = SentenceCase(restText).TrimEnd('.') + " — " + suffix;
                    return true;
                }
            }

            result = null;
            return false;
        }

        private string TranslateRemainder(string source, TargetLanguage language, List<string> unknown)
        {
            var normalized = NormalizeLine(source).Trim();
            var restUnknown = new List<string>();
            if (TranslateLine(normalized, language, restUnknown, out var translated))
            {
                unknown.AddRange(restUnknown);
                return translated;
            }

            unknown.AddRange(CollectUnknownRuns(normalized));
            return normalized;
        }

        private bool TranslateByLongestMatch(string line, TargetLanguage language, List<string> unknown, out string result)
        {
            if (!ContainsCjk(line) || _maxKeyLength == 0)
            {
                result = line;
                return false;
            }

            var lookup = _termLookup[(int)language];
            var builder = new StringBuilder(line.Length * 2);
            var anyTranslated = false;
            var index = 0;

            while (index < line.Length)
            {
                var c = line[index];
                if (IsCjk(c))
                {
                    string translation;
                    var matchLength = FindLongestMatch(line, index, lookup, out translation);
                    if (matchLength > 0)
                    {
                        builder.Append(' ').Append(translation).Append(' ');
                        anyTranslated = true;
                        index += matchLength;
                        continue;
                    }

                    var start = index;
                    index++;
                    while (index < line.Length && IsCjk(line[index])
                           && FindLongestMatch(line, index, lookup, out translation) == 0)
                    {
                        index++;
                    }

                    var segment = line.Substring(start, index - start);
                    unknown.Add(segment);
                    builder.Append(' ').Append(segment).Append(' ');
                    continue;
                }

                if (TryMapPunctuation(c, out var mapped))
                {
                    builder.Append(mapped);
                    index++;
                    continue;
                }

                var runStart = index;
                while (index < line.Length && !IsCjk(line[index]) && !TryMapPunctuation(line[index], out _))
                {
                    index++;
                }

                builder.Append(' ').Append(line, runStart, index - runStart);
            }

            if (!anyTranslated)
            {
                result = line;
                return false;
            }

            result = CleanupOutput(builder.ToString());
            return true;
        }

        private int FindLongestMatch(string line, int index, Dictionary<string, string> lookup, out string translation)
        {
            var max = Math.Min(_maxKeyLength, line.Length - index);
            for (var length = max; length >= 1; length--)
            {
                var key = line.Substring(index, length);
                if (lookup.TryGetValue(key, out translation))
                {
                    return length;
                }
            }

            translation = null;
            return 0;
        }

        private static List<string> CollectUnknownRuns(string line)
        {
            var result = new List<string>();
            var start = -1;
            for (var i = 0; i <= line.Length; i++)
            {
                var isCjk = i < line.Length && IsCjk(line[i]);
                if (isCjk && start < 0)
                {
                    start = i;
                }
                else if (!isCjk && start >= 0)
                {
                    result.Add(line.Substring(start, i - start));
                    start = -1;
                }
            }

            return result;
        }

        private static IReadOnlyList<string> Deduplicate(List<string> values)
        {
            if (values.Count == 0)
            {
                return new string[0];
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = new List<string>();
            foreach (var value in values)
            {
                if (!string.IsNullOrWhiteSpace(value) && seen.Add(value))
                {
                    result.Add(value);
                }
            }

            return result;
        }

        private static string SentenceCase(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            var chars = value.Trim().ToCharArray();
            var index = 0;
            while (index < chars.Length)
            {
                if (!char.IsLetter(chars[index]))
                {
                    index++;
                    continue;
                }

                var start = index;
                var letterCount = 0;
                var allUpper = true;
                while (index < chars.Length && char.IsLetter(chars[index]))
                {
                    if (char.IsUpper(chars[index]))
                    {
                        letterCount++;
                    }
                    else
                    {
                        allUpper = false;
                    }

                    index++;
                }

                // 保留全大写缩写（如 XPS、PMR、HVAC），其余单词转小写形成句内短语。
                if (!(allUpper && letterCount >= 2))
                {
                    for (var i = start; i < index; i++)
                    {
                        chars[i] = char.ToLowerInvariant(chars[i]);
                    }
                }
            }

            return new string(chars);
        }

        private static string LowerFirst(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            var trimmed = value.TrimStart();
            if (trimmed.Length == 0)
            {
                return value;
            }

            var first = trimmed[0];
            if (!char.IsUpper(first))
            {
                return trimmed;
            }

            var allUpper = true;
            for (var i = 1; i < trimmed.Length; i++)
            {
                if (char.IsLetter(trimmed[i]) && char.IsLower(trimmed[i]))
                {
                    allUpper = false;
                    break;
                }
            }

            if (allUpper && trimmed.Length > 1)
            {
                return trimmed;
            }

            return char.ToLowerInvariant(first) + trimmed.Substring(1);
        }

        private static string CleanupOutput(string value)
        {
            var result = Regex.Replace(value, @"\s+", " ");
            result = Regex.Replace(result, @"\s+([,.;:!?)\]}%])", "$1");
            result = Regex.Replace(result, @"([(\[])\s+", "$1");
            result = Regex.Replace(result, @"([,;:])(?=[A-Za-z0-9À-ɏ])", "$1 ");
            // 图号/编号连字符：如 “Architectural -01”“M - 1” 收紧为 “Architectural-01”“M-1”。
            result = Regex.Replace(result, @"\s+-", "-");
            result = Regex.Replace(result, @"(?<=[A-Za-z0-9])-(?=\d)", "-");
            result = Regex.Replace(result, @"-\s+(?=\d)", "-");
            result = Regex.Replace(result, @"(?<=[0-9])\s+(?=[\u3400-\u9fff])", string.Empty);
            return result.Trim();
        }

        private static string NormalizeLine(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return string.Empty;
            }

            line = line.Replace('　', ' ').Replace('\t', ' ');
            var builder = new StringBuilder(line.Length);
            var pendingSpace = false;
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (char.IsWhiteSpace(c))
                {
                    pendingSpace = builder.Length > 0;
                    continue;
                }

                if (pendingSpace)
                {
                    var previous = builder.Length > 0 ? builder[builder.Length - 1] : '\0';
                    if (!(IsCjk(previous) && IsCjk(c)))
                    {
                        builder.Append(' ');
                    }

                    pendingSpace = false;
                }

                builder.Append(c);
            }

            return builder.ToString();
        }

        private static string NormalizeKey(string value)
        {
            return NormalizeLine(value ?? string.Empty).Replace(" ", string.Empty);
        }

        private static bool TryMapPunctuation(char c, out string mapped)
        {
            switch (c)
            {
                case '、':
                case '，': mapped = ", "; return true;
                case '；': mapped = "; "; return true;
                case '：': mapped = ": "; return true;
                case '。': mapped = ". "; return true;
                case '（': mapped = " ("; return true;
                case '）': mapped = ")"; return true;
                case '【': mapped = " ["; return true;
                case '】': mapped = "]"; return true;
                case '？': mapped = "?"; return true;
                case '！': mapped = "!"; return true;
                case '～': mapped = "~"; return true;
                default: mapped = null; return false;
            }
        }

        internal static bool ContainsCjk(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            for (var i = 0; i < value.Length; i++)
            {
                if (IsCjk(value[i]))
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool IsCjk(char c)
        {
            return (c >= '一' && c <= '鿿')
                   || (c >= '㐀' && c <= '䶿')
                   || (c >= '豈' && c <= '﫿');
        }
    }
}