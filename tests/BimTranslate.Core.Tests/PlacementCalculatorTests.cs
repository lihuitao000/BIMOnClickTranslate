using BimTranslate.Core.Models;
using BimTranslate.Core.Placement;
using Xunit;

namespace BimTranslate.Core.Tests
{
    public class PlacementCalculatorTests
    {
        private static TranslatableText Text(double x, double y, double width, double height)
        {
            return new TranslatableText("1", "v1", "办公室", x, y, width, height, 3.5);
        }

        [Fact]
        public void RightPlacement_AddsWidthAndGapAtSameTop()
        {
            var settings = new TranslationSettings { Placement = TranslationPlacement.Right, GapRatio = 0.5 };

            var point = PlacementCalculator.Calculate(Text(100, 80, 40, 10), settings);

            Assert.Equal(145, point.X, 6);
            Assert.Equal(80, point.Y, 6);
        }

        [Fact]
        public void BelowPlacement_MovesDownByHeightAndGapAtSameLeft()
        {
            var settings = new TranslationSettings { Placement = TranslationPlacement.Below, GapRatio = 0.5 };

            var point = PlacementCalculator.Calculate(Text(100, 80, 40, 10), settings);

            Assert.Equal(100, point.X, 6);
            Assert.Equal(65, point.Y, 6);
        }

        [Fact]
        public void NegativeCoordinates_AreHandledConsistently()
        {
            var right = new TranslationSettings { Placement = TranslationPlacement.Right, GapRatio = 0.2 };
            var below = new TranslationSettings { Placement = TranslationPlacement.Below, GapRatio = 0.2 };

            var rightPoint = PlacementCalculator.Calculate(Text(-50, -20, 10, 10), right);
            var belowPoint = PlacementCalculator.Calculate(Text(-50, -20, 10, 10), below);

            Assert.Equal(-38, rightPoint.X, 6);
            Assert.Equal(-20, rightPoint.Y, 6);
            Assert.Equal(-50, belowPoint.X, 6);
            Assert.Equal(-32, belowPoint.Y, 6);
        }

        [Fact]
        public void ZeroOrNegativeBounds_AreClampedWithoutMovingUnexpectedly()
        {
            var settings = new TranslationSettings { Placement = TranslationPlacement.Right, GapRatio = 1.0 };

            var point = PlacementCalculator.Calculate(Text(10, 20, -5, -5), settings);

            Assert.Equal(10, point.X, 6);
            Assert.Equal(20, point.Y, 6);
        }

        [Fact]
        public void ZeroGapRatio_PlacesAdjacentWithoutGap()
        {
            var settings = new TranslationSettings { Placement = TranslationPlacement.Right, GapRatio = 0 };

            var point = PlacementCalculator.Calculate(Text(0, 0, 25, 5), settings);

            Assert.Equal(25, point.X, 6);
            Assert.Equal(0, point.Y, 6);
        }
    }
}