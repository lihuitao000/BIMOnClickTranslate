using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BimTranslate.Core.Translation
{
    /// <summary>
    /// 读取自定义词表。文件为 UTF-8 文本，每行四列，以制表符分隔：
    /// 中文原文 \t English \t Français \t Español；以 # 开头的行和空行会被忽略。
    /// 自定义词条会覆盖内置词条中的同名词条。
    /// </summary>
    public static class GlossaryFileLoader
    {
        public static IList<GlossaryEntry> Load(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return new List<GlossaryEntry>();
            }

            return Parse(File.ReadAllLines(path, Encoding.UTF8));
        }

        public static IList<GlossaryEntry> Parse(IEnumerable<string> lines)
        {
            var result = new List<GlossaryEntry>();
            foreach (var rawLine in lines)
            {
                if (rawLine == null)
                {
                    continue;
                }

                var line = rawLine.Trim().TrimStart('﻿');
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                var columns = line.Split('\t');
                if (columns.Length < 4)
                {
                    continue;
                }

                var source = columns[0].Trim();
                var english = columns[1].Trim();
                var french = columns[2].Trim();
                var spanish = columns[3].Trim();
                if (source.Length == 0 || english.Length == 0 || french.Length == 0 || spanish.Length == 0)
                {
                    continue;
                }

                result.Add(new GlossaryEntry(source, english, french, spanish));
            }

            return result;
        }

        /// <summary>内置词表 + 自定义词表合并（自定义覆盖内置）。</summary>
        public static IList<GlossaryEntry> MergeWithDefault(string customGlossaryPath)
        {
            var merged = new List<GlossaryEntry>(DefaultGlossary.CreateEntries());
            var custom = Load(customGlossaryPath);
            if (custom.Count == 0)
            {
                return merged;
            }

            var customSources = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in custom)
            {
                customSources.Add(entry.Source);
            }

            merged.RemoveAll(e => customSources.Contains(e.Source));
            merged.AddRange(custom);
            return merged;
        }
    }
}