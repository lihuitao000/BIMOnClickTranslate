using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BimTranslate.Core.Models;
using BimTranslate.Core.Translation;
using Xunit;

namespace BimTranslate.Core.Tests
{
    public class GlossaryTests
    {
        [Fact]
        public void BuiltInGlossary_HasUniqueSourcesAndNonEmptyTranslations()
        {
            var entries = DefaultGlossary.CreateEntries();
            Assert.True(entries.Count >= 200, "内置词条应不少于 200 条，实际 " + entries.Count);

            var duplicates = entries.GroupBy(e => e.Source).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.Empty(duplicates);

            foreach (var entry in entries)
            {
                Assert.False(string.IsNullOrWhiteSpace(entry.English), entry.Source);
                Assert.False(string.IsNullOrWhiteSpace(entry.French), entry.Source);
                Assert.False(string.IsNullOrWhiteSpace(entry.Spanish), entry.Source);
            }
        }

        [Fact]
        public void BuiltInGlossary_AllSourcesContainChinese()
        {
            foreach (var entry in DefaultGlossary.CreateEntries())
            {
                Assert.True(Regex.IsMatch(entry.Source, @"[一-鿿]"), "词条原文应包含中文：" + entry.Source);
            }
        }

        [Fact]
        public void CustomGlossaryLoader_ParsesTsvAndIgnoresCommentsAndInvalidLines()
        {
            var lines = new[]
            {
                "# 注释",
                "",
                "幕墙龙骨\tCurtain Wall Mullion\tOssature de mur-rideau\tPerfil de muro cortina",
                "坏行\t只有两列",
                " \tEmpty\tVide\tVacío",
                "电动开启扇\tMotorized Awning Window\tChâssis ouvrant motorisé\tVentana proyectante motorizada"
            };

            var entries = GlossaryFileLoader.Parse(lines);

            Assert.Equal(2, entries.Count);
            Assert.Equal("Curtain Wall Mullion", entries[0].English);
            Assert.Equal("Perfil de muro cortina", entries[0].Spanish);
            Assert.Equal("Châssis ouvrant motorisé", entries[1].French);
        }

        [Fact]
        public void CustomGlossary_OverridesBuiltInTranslation()
        {
            var custom = new[]
            {
                new GlossaryEntry("办公室", "Staff Office", "Bureau du personnel", "Oficina del personal")
            };
            var provider = new GlossaryTranslationProvider(custom);

            var result = provider.Translate("办公室", TargetLanguage.English);

            Assert.True(result.IsTranslated);
            Assert.Equal("Staff Office", result.TranslatedText);
            Assert.True(result.IsComplete);
        }

        [Fact]
        public void EntryCount_ReflectsMergedGlossary()
        {
            var provider = new GlossaryTranslationProvider(new[]
            {
                new GlossaryEntry("测试构件", "Test Component", "Composant de test", "Componente de prueba")
            });
            Assert.Equal(1, provider.EntryCount);
        }
    }
}