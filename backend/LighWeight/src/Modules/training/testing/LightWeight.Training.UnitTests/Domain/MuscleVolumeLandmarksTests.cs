using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Exceptions;
using LightWeight.Training.Domain.ValueObjects;

namespace LightWeight.Training.UnitTests.Domain;

public class MuscleVolumeLandmarksTests
{
    // Made up ranges with the shapes the published ones have: shared limits (4, 6, 16) and a gap (10-14)
    private static readonly MuscleVolumeLandmarks SharedLimits = MuscleVolumeLandmarks.Create(
        VolumeRange.Create(2, 4), VolumeRange.Create(4, 6), VolumeRange.Create(6, 16), VolumeRange.Create(16, 24),
        VolumeRange.Create(16, 24), VolumeRange.Create(24, 32));
    private static readonly MuscleVolumeLandmarks WithGap = MuscleVolumeLandmarks.Create(
        VolumeRange.Create(6, 8), VolumeRange.Create(8, 10), VolumeRange.Create(14, 20), VolumeRange.Create(20, 26),
        VolumeRange.Create(20, 26), VolumeRange.Create(26, 35));

    [Theory]
    [InlineData(0, VolumeZone.BelowMV)]
    [InlineData(1.9, VolumeZone.BelowMV)]
    [InlineData(2, VolumeZone.MV)]
    [InlineData(5, VolumeZone.MEV)]
    [InlineData(15, VolumeZone.MAV)]
    [InlineData(20, VolumeZone.MRV)]
    [InlineData(24, VolumeZone.MRV)]
    [InlineData(24.1, VolumeZone.AboveMRV)]
    public void Classify_ReturnsTheZoneThatContainsTheWeeklySets(double sets, VolumeZone expected)
    {
        Assert.Equal(expected, SharedLimits.Classify((decimal)sets));
    }

    [Theory]
    [InlineData(4, VolumeZone.MV)]
    [InlineData(6, VolumeZone.MEV)]
    [InlineData(16, VolumeZone.MAV)]
    public void Classify_OnALimitSharedByTwoZones_ReturnsTheLowerOne(double sets, VolumeZone expected)
    {
        Assert.Equal(expected, SharedLimits.Classify((decimal)sets));
    }

    [Theory]
    [InlineData(10.5)]
    [InlineData(13)]
    public void Classify_BetweenTwoRanges_ReturnsTheLastOneReached(double sets)
    {
        Assert.Equal(VolumeZone.MEV, WithGap.Classify((decimal)sets));
    }

    [Theory]
    [InlineData(-1, 4)]
    [InlineData(6, 4)]
    public void VolumeRange_WithInvalidLimits_Throws(int min, int max)
    {
        Assert.Throws<InvalidVolumeRangeDomainException>(() => VolumeRange.Create(min, max));
    }

    [Fact]
    public void Create_WithLandmarksOutOfOrder_Throws()
    {
        VolumeRange low = VolumeRange.Create(2, 4);
        VolumeRange high = VolumeRange.Create(16, 24);
        Assert.Throws<InvalidVolumeRangeDomainException>(() => MuscleVolumeLandmarks.Create(low, high, low, high, high, high));
    }
}
