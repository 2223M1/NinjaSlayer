using NinjaSlayer.Code.Combat;

namespace NinjaSlayer.LogicTests;

public sealed class FacingScaleMathTests
{
    [Theory]
    [InlineData(0.5f, false, 0.5f)]
    [InlineData(-0.5f, false, 0.5f)]
    [InlineData(0.5f, true, -0.5f)]
    [InlineData(-0.5f, true, -0.5f)]
    public void WithFacingPreservesMagnitude(float input, bool faceLeft, float expected)
    {
        Assert.Equal(expected, FacingScaleMath.WithFacing(input, faceLeft));
    }

    [Fact]
    public void WithFacingUsesFallbackForCollapsedScale()
    {
        Assert.Equal(-0.75f, FacingScaleMath.WithFacing(0f, faceLeft: true, 0.75f));
    }

    [Theory]
    [InlineData(-1f, false, true)]
    [InlineData(1f, true, false)]
    [InlineData(0f, true, true)]
    public void IsFacingLeftUsesFallbackOnlyForCollapsedScale(
        float input,
        bool fallback,
        bool expected)
    {
        Assert.Equal(expected, FacingScaleMath.IsFacingLeft(input, fallback));
    }

    [Theory]
    [InlineData(true, false, false, true, -1f)]   // Dark Ninja / Forest Sawatari default spawn facing left
    [InlineData(true, true, false, false, 1f)]    // Left-authored sprite flipped right via FlipH
    [InlineData(true, false, true, false, 1f)]    // Left-authored sprite mirrored right via negative scale
    [InlineData(true, true, true, true, -1f)]     // Double flip restores left facing
    [InlineData(false, false, false, false, 1f)]  // Right-authored body facing right
    [InlineData(false, true, false, false, 1f)]   // Right-authored body ignores FlipH
    [InlineData(false, false, true, true, -1f)]   // Right-authored body mirrored left via negative scale
    [InlineData(false, true, true, true, -1f)]
    public void BowFacingSignMatchesAuthoredDirectionAndMirroring(
        bool authoredLeft,
        bool flipH,
        bool mirroredTransform,
        bool expectedFacingLeft,
        float expectedSign)
    {
        Assert.Equal(
            expectedFacingLeft,
            FacingScaleMath.IsBodyFacingLeft(authoredLeft, flipH, mirroredTransform));
        Assert.Equal(
            expectedSign,
            FacingScaleMath.BowFacingSign(authoredLeft, flipH, mirroredTransform));
    }
}
