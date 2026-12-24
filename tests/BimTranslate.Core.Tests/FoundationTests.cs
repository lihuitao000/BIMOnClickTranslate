using System;
using System.IO;
using System.Text;
using BimTranslate.Core.Models;
using BimTranslate.Core.Translation;
using Xunit;

namespace BimTranslate.Core.Tests
{
    public class FoundationTests
    {
        [Fact]
        public void TextColor_ParseAndFormat_RoundTrips()
        {
            var color = TextColor.Parse("#D32F2F");
            Assert.Equal(0xD3, color.R);
            Assert.Equal(0x2F, color.G);
            Assert.Equal(0x2F, color.B);
            Assert.Equal("#D32F2F", color.Hex);
            Assert.Equal("#D32F2F", color.ToString());

            var noHash = TextColor.Parse("1a2b3c");
            Assert.Equal(new TextColor(0x1A, 0x2B, 0x3C), noHash);
            Assert.True(noHash.Equals((object)new TextColor(0x1A, 0x2B, 0x3C)));
            Assert.Equal(noHash.GetHashCode(), new TextColor(0x1A, 0x2B, 0x3C).GetHashCode());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("#FFF")]
        [InlineData("#GGGGGG")]
        [InlineData("#1234567")]
        public void TextColor_InvalidInput_Throws(string value)
        {
            Assert.Throws<FormatException>(() => TextColor.Parse(value));
        }

        [Fact]
        public void TargetLanguage_DisplayNamesAndCodes_AreStable()
        {
            Assert.Equal("英语", TargetLanguage.English.GetChineseName());
            Assert.Equal("法语", TargetLanguage.French.GetChineseName());
            Assert.Equal("西班牙语", TargetLanguage.Spanish.GetChineseName());
            Assert.Equal("English", TargetLanguage.English.GetNativeName());
            Assert.Equal("Français", TargetLanguage.French.GetNativeName());
            Assert.Equal("Español", TargetLanguage.Spanish.GetNativeName());
            Assert.Equal("EN", TargetLanguage.English.GetCode());
            Assert.Equal("FR", TargetLanguage.French.GetCode());
            Assert.Equal("ES", TargetLanguage.Spanish.GetCode());
            Assert.Equal("Office", TargetLanguage.English.GetPreviewWord());
            Assert.Equal("Bureau", TargetLanguage.French.GetPreviewWord());
            Assert.Equal("Oficina", TargetLanguage.Spanish.GetPreviewWord());
        }

        [Fact]
        public void Placement_DisplayNames_AreInChinese()
        {
            Assert.Contains("右侧", TranslationPlacement.Right.GetDisplayName());
            Assert.Contains("下侧", TranslationPlacement.Below.GetDisplayName());
        }

        [Fact]
        public void MergeWithDefault_OverridesBuiltInAndKeepsBuiltInCount()
        {
            var temp = Path.Combine(Path.GetTempPath(), "bimtranslate-test-" + Guid.NewGuid().ToString("N") + ".tsv");
            try
            {
                File.WriteAllText(temp,
                    "# 自定义词表\n办公室\tStaff Office\tBureau du personnel\tOficina del personal\n测试空间\tTest Space\tEspace test\tEspacio de prueba\n",
                    new UTF8Encoding(false));

                var merged = GlossaryFileLoader.MergeWithDefault(temp);
                var provider = new GlossaryTranslationProvider(merged);

                Assert.Equal(DefaultGlossary.CreateEntries().Count + 1, merged.Count);
                Assert.Equal("Staff Office", provider.Translate("办公室", TargetLanguage.English).TranslatedText);
                Assert.Equal("Espace test", provider.Translate("测试空间", TargetLanguage.French).TranslatedText);
                Assert.Equal("Meeting Room", provider.Translate("会议室", TargetLanguage.English).TranslatedText);
            }
            finally
            {
                if (File.Exists(temp))
                {
                    File.Delete(temp);
                }
            }
        }

        [Fact]
        public void MergeWithDefault_MissingFile_ReturnsBuiltInGlossary()
        {
            var merged = GlossaryFileLoader.MergeWithDefault(Path.Combine(Path.GetTempPath(), "not-exists-" + Guid.NewGuid().ToString("N") + ".tsv"));
            Assert.Equal(DefaultGlossary.CreateEntries().Count, merged.Count);
        }
    }
}