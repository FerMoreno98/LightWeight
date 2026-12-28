using LightWeight.shared.Mediator;
using LightWeight.Training.Application.Utils;
using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Reference;
using LightWeight.Training.Domain.ValueObjects;

namespace LightWeight.Training.Application.Queries.Landmarks.GetVolumeLandmarks;

public sealed class GetVolumeLandmarksQueryHandler : IQueryHandler<GetVolumeLandmarksQuery, GetVolumeLandmarksResponse>
{
    public Task<GetVolumeLandmarksResponse> HandleAsync(GetVolumeLandmarksQuery query, CancellationToken ct = default)
    {
        var muscles = new List<MuscleLandmarksResponse>();
        var without = new List<string>();
        foreach(var group in Enum.GetValues<MuscleGroups>())
        {
            string name = Converters.MapMuscleGroup(group);
            if(IsraetelVolumeLandmarks.For(group) is not { } landmarks)
            {
                without.Add(name);
                continue;
            }
            muscles.Add(new MuscleLandmarksResponse
            (
                name,
                Map(landmarks.MV),
                Map(landmarks.MEV),
                Map(landmarks.MAV),
                Map(landmarks.MRV),
                Map(landmarks.PriorityMAV),
                Map(landmarks.PriorityMRV)
            ));
        }
        return Task.FromResult(new GetVolumeLandmarksResponse(muscles, without));
    }

    private static VolumeRangeResponse Map(VolumeRange range) => new(range.Min, range.Max);
}
