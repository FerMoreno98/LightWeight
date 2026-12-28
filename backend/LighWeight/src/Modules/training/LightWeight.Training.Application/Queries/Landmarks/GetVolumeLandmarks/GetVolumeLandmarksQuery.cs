using LightWeight.shared.Mediator;

namespace LightWeight.Training.Application.Queries.Landmarks.GetVolumeLandmarks;

/// <summary>Reference volume landmarks of every muscle group. They are the same for every user</summary>
public sealed record GetVolumeLandmarksQuery : IQuery<GetVolumeLandmarksResponse>;

/// <param name="MusclesWithoutLandmarks">Groups with no published values</param>
public sealed record GetVolumeLandmarksResponse
(
    IReadOnlyList<MuscleLandmarksResponse> Muscles,
    IReadOnlyList<string> MusclesWithoutLandmarks
);

/// <summary>Direct sets per week. The priority ones apply when the group is prioritized and the others are reduced</summary>
public sealed record MuscleLandmarksResponse
(
    string MuscleGroup,
    VolumeRangeResponse MV,
    VolumeRangeResponse MEV,
    VolumeRangeResponse MAV,
    VolumeRangeResponse MRV,
    VolumeRangeResponse PriorityMAV,
    VolumeRangeResponse PriorityMRV
);

public sealed record VolumeRangeResponse(int Min, int Max);
