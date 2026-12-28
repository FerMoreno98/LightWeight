using LightWeight.Training.Application.Queries.Landmarks.GetVolumeLandmarks;
using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Reference;
using LightWeight.Training.Domain.ValueObjects;

namespace LightWeight.Training.UnitTests.Application;

public class VolumeLandmarksTests
{
    [Fact]
    public void Reference_CoversEveryGroupExceptAdductors()
    {
        IEnumerable<MuscleGroups> without = Enum.GetValues<MuscleGroups>().Where(g => IsraetelVolumeLandmarks.For(g) is null);
        Assert.Equal(new[] { MuscleGroups.Adductors }, without);
    }

    [Fact]
    public void Reference_HasThePublishedValues()
    {
        MuscleVolumeLandmarks quads = IsraetelVolumeLandmarks.For(MuscleGroups.Quads)!;
        Assert.Equal(VolumeRange.Create(2, 4), quads.MV);
        Assert.Equal(VolumeRange.Create(4, 6), quads.MEV);
        Assert.Equal(VolumeRange.Create(6, 14), quads.MAV);
        Assert.Equal(VolumeRange.Create(14, 18), quads.MRV);
        Assert.Equal(VolumeRange.Create(10, 18), quads.PriorityMAV);
        Assert.Equal(VolumeRange.Create(18, 24), quads.PriorityMRV);
    }

    [Fact]
    public async Task GetVolumeLandmarks_ReturnsEveryGroupAndListsTheOnesWithoutValues()
    {
        // Act
        GetVolumeLandmarksResponse response = await new GetVolumeLandmarksQueryHandler().HandleAsync(new GetVolumeLandmarksQuery());
        // Assert
        Assert.Equal(14, response.Muscles.Count);
        Assert.Equal(new[] { "Adductors" }, response.MusclesWithoutLandmarks);
        MuscleLandmarksResponse chest = response.Muscles.Single(m => m.MuscleGroup == "Chest");
        Assert.Equal(new VolumeRangeResponse(6, 16), chest.MAV);
        Assert.Equal(new VolumeRangeResponse(24, 32), chest.PriorityMRV);
    }
}
