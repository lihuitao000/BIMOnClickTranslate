using BimTranslate.Core.Models;
using BimTranslate.Core.Translation;
using Xunit;

namespace BimTranslate.Core.Tests
{
    public class GlossaryTranslationProviderTests
    {
        private readonly GlossaryTranslationProvider _provider = new GlossaryTranslationProvider();

        [Theory]
        [InlineData("办公室", TargetLanguage.English, "Office")]
        [InlineData("办公室", TargetLanguage.French, "Bureau")]
        [InlineData("办公室", TargetLanguage.Spanish, "Oficina")]
        [InlineData("会议室", TargetLanguage.English, "Meeting Room")]
        [InlineData("会议室", TargetLanguage.French, "Salle de réunion")]
        [InlineData("会议室", TargetLanguage.Spanish, "Sala de reuniones")]
        [InlineData("一层平面图", TargetLanguage.English, "First Floor Plan")]
        [InlineData("一层平面图", TargetLanguage.French, "Plan du premier étage")]
        [InlineData("一层平面图", TargetLanguage.Spanish, "Plano de primera planta")]
        public void ExactMatch_ReturnsExpectedTranslation(string source, TargetLanguage language, string expected)
        {
            var result = _provider.Translate(source, language);

            Assert.True(result.IsTranslated);
            Assert.True(result.IsComplete);
            Assert.Equal(expected, result.TranslatedText);
        }

        [Theory]
        [InlineData(TargetLanguage.English, "200 mm thick reinforced concrete wall")]
        [InlineData(TargetLanguage.French, "mur en béton armé de 200 mm d'épaisseur")]
        [InlineData(TargetLanguage.Spanish, "muro de hormigón armado de 200 mm de espesor")]
        public void ThicknessPattern_TranslatesAllLanguages(TargetLanguage language, string expected)
        {
            var result = _provider.Translate("200厚钢筋混凝土墙", language);

            Assert.True(result.IsTranslated);
            Assert.True(result.IsComplete);
            Assert.Equal(expected, result.TranslatedText);
        }

        [Fact]
        public void ThicknessPattern_RespectsExplicitUnitAndDecimals()
        {
            var result = _provider.Translate("0.2m厚混凝土墙", TargetLanguage.English);
            Assert.Equal("0.2 m thick concrete wall", result.TranslatedText);

            var french = _provider.Translate("120mm厚砌体墙", TargetLanguage.French);
            Assert.Equal("mur en maçonnerie de 120 mm d'épaisseur", french.TranslatedText);
        }

        [Theory]
        [InlineData(TargetLanguage.English, "C30 concrete")]
        [InlineData(TargetLanguage.French, "béton C30")]
        [InlineData(TargetLanguage.Spanish, "hormigón C30")]
        public void GradePattern_TranslatesAllLanguages(TargetLanguage language, string expected)
        {
            var result = _provider.Translate("C30混凝土", language);

            Assert.True(result.IsTranslated);
            Assert.True(result.IsComplete);
            Assert.Equal(expected, result.TranslatedText);
        }

        [Theory]
        [InlineData(TargetLanguage.English, "2% slope")]
        [InlineData(TargetLanguage.French, "pente de 2 %")]
        [InlineData(TargetLanguage.Spanish, "pendiente del 2 %")]
        public void PercentPattern_TranslatesAllLanguages(TargetLanguage language, string expected)
        {
            var result = _provider.Translate("2%坡度", language);

            Assert.True(result.IsTranslated);
            Assert.True(result.IsComplete);
            Assert.Equal(expected, result.TranslatedText);
        }

        [Fact]
        public void SeePattern_TranslatesKeywordAndKeepsDrawingReference()
        {
            var english = _provider.Translate("详见建施-01", TargetLanguage.English);
            Assert.True(english.IsTranslated);
            Assert.Equal("See Architectural-01", english.TranslatedText);

            var french = _provider.Translate("参见结施-12", TargetLanguage.French);
            Assert.Equal("Voir Structure-12", french.TranslatedText);

            var spanish = _provider.Translate("详见A-101", TargetLanguage.Spanish);
            Assert.Equal("Ver A-101", spanish.TranslatedText);
        }

        [Fact]
        public void LongestMatch_TranslatesCombinedLabelsAndKeepsPunctuation()
        {
            var result = _provider.Translate("办公室、会议室、卫生间", TargetLanguage.English);

            Assert.True(result.IsTranslated);
            Assert.True(result.IsComplete);
            Assert.Equal("Office, Meeting Room, Toilet", result.TranslatedText);
        }

        [Fact]
        public void LongestMatch_PrefersCompoundTermOverSingleCharacters()
        {
            var result = _provider.Translate("钢筋混凝土墙", TargetLanguage.English);

            Assert.Equal("Reinforced Concrete Wall", result.TranslatedText);
            Assert.Empty(result.UntranslatedSegments);
        }

        [Fact]
        public void LongestMatch_PreservesNumbersUnitsAndParentheses()
        {
            var result = _provider.Translate("楼梯间（1号）", TargetLanguage.English);

            Assert.Equal("Stairwell (1号)", result.TranslatedText);
            Assert.Equal(new[] { "号" }, result.UntranslatedSegments);
            Assert.False(result.IsComplete);
        }

        [Fact]
        public void UnknownWord_IsPartiallyTranslatedAndReported()
        {
            var result = _provider.Translate("超长办公室", TargetLanguage.English);

            Assert.True(result.IsTranslated);
            Assert.Equal("超长 Office", result.TranslatedText);
            Assert.Contains("超长", result.UntranslatedSegments);
            Assert.False(result.IsComplete);
        }

        [Theory]
        [InlineData("±0.000")]
        [InlineData("C30")]
        [InlineData("M-1")]
        [InlineData("A-101")]
        [InlineData("3600")]
        [InlineData("200x300")]
        public void NonChineseText_IsNotTranslated(string source)
        {
            var result = _provider.Translate(source, TargetLanguage.English);

            Assert.False(result.IsTranslated);
            Assert.Equal(source, result.TranslatedText);
        }

        [Fact]
        public void EmptyOrWhitespace_ReturnsUnchangedNotTranslated()
        {
            Assert.False(_provider.Translate("", TargetLanguage.English).IsTranslated);
            Assert.False(_provider.Translate("   ", TargetLanguage.French).IsTranslated);
        }

        [Fact]
        public void UnknownChinese_IsNotTranslatedWhenNoTermMatches()
        {
            var result = _provider.Translate("龘靐齉", TargetLanguage.English);

            Assert.False(result.IsTranslated);
            Assert.Equal("龘靐齉", result.TranslatedText);
        }

        [Fact]
        public void MultiLine_TranslatesEachLineAndKeepsLineBreaks()
        {
            var result = _provider.Translate("办公室\n\n会议室", TargetLanguage.English);

            Assert.True(result.IsTranslated);
            Assert.Equal("Office\n\nMeeting Room", result.TranslatedText);
        }

        [Fact]
        public void FullWidthSpacesAndSpacesBetweenChinese_AreNormalized()
        {
            var spaced = _provider.Translate("办 公 室", TargetLanguage.English);
            Assert.Equal("Office", spaced.TranslatedText);

            var fullWidth = _provider.Translate("办公室　会议室", TargetLanguage.English);
            Assert.Equal("Office Meeting Room", fullWidth.TranslatedText);
        }

        [Fact]
        public void SuffixPatterns_TranslateCommonSiteInstructions()
        {
            var english = _provider.Translate("石材颜色由甲方确定", TargetLanguage.English);
            Assert.Equal("stone color — to be determined by the client", english.TranslatedText);

            var french = _provider.Translate("幕墙由专业厂家深化", TargetLanguage.French);
            Assert.Equal("mur-rideau — à détailler par un fournisseur spécialisé", french.TranslatedText);

            var spanish = _provider.Translate("栏杆样式现场确定", TargetLanguage.Spanish);
            Assert.Equal("barandilla estilo — a confirmar en obra", spanish.TranslatedText);
        }

        [Fact]
        public void TranslationCandidate_ExposesCompletenessAndUnknownSegments()
        {
            var complete = _provider.Translate("办公室", TargetLanguage.Spanish);
            Assert.True(complete.IsComplete);
            Assert.Empty(complete.UntranslatedSegments);

            var partial = _provider.Translate("办公室夹层", TargetLanguage.Spanish);
            Assert.False(partial.IsComplete);
            Assert.Single(partial.UntranslatedSegments);
            Assert.Equal("夹层", partial.UntranslatedSegments[0]);
        }

        [Theory]
        [InlineData("一层", "First Floor")]
        [InlineData("二层平面图", "Second Floor Plan")]
        [InlineData("地下车库", "Underground Garage")]
        [InlineData("消防控制室", "Fire Control Room")]
        [InlineData("自动喷水灭火系统", "Automatic Sprinkler System")]
        [InlineData("难燃", "难燃")]
        public void AdditionalTerms_AreCovered(string source, string expectedEnglish)
        {
            var result = _provider.Translate(source, TargetLanguage.English);
            if (source == expectedEnglish)
            {
                Assert.False(result.IsTranslated);
            }
            else
            {
                Assert.Equal(expectedEnglish, result.TranslatedText);
            }
        }
    }
}