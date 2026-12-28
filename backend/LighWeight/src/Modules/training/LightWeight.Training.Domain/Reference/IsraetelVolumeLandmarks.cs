using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.ValueObjects;

namespace LightWeight.Training.Domain.Reference;

/// <summary>
/// Volume landmarks published by Renaissance Periodization (Mike Israetel), in direct sets per week.
/// They are averages for lifters with 3-7 years of training: a beginner needs substantially less.
/// Copied in December 2026 from the guide of each muscle (rpstrength.com/blogs/articles/{muscle}-hypertrophy-training-tips).
/// Several last limits are open there ("24-32+")
/// </summary>
public static class IsraetelVolumeLandmarks
{
    private static readonly Dictionary<MuscleGroups, MuscleVolumeLandmarks> Landmarks = new()
    {
        //                               MV      MEV      MAV       MRV       MAV*P     MRV*P
        [MuscleGroups.Chest]      = Of((2, 4), (4, 6),  (6, 16),  (16, 24), (16, 24), (24, 32)),
        [MuscleGroups.Back]       = Of((2, 6), (6, 8),  (8, 20),  (20, 26), (20, 26), (26, 34)),
        [MuscleGroups.Traps]      = Of((0, 4), (0, 4),  (4, 12),  (12, 20), (16, 24), (24, 32)),
        [MuscleGroups.FrontDelts] = Of((0, 2), (0, 2),  (4, 8),   (8, 12),  (12, 16), (16, 20)),
        [MuscleGroups.SideDelts]  = Of((2, 6), (6, 8),  (8, 24),  (24, 30), (24, 30), (30, 40)),
        [MuscleGroups.RearDelts]  = Of((0, 4), (0, 4),  (4, 12),  (12, 20), (24, 30), (30, 40)),
        [MuscleGroups.Triceps]    = Of((0, 4), (4, 6),  (6, 16),  (16, 20), (16, 20), (20, 26)),
        [MuscleGroups.Biceps]     = Of((6, 8), (8, 10), (14, 20), (20, 26), (20, 26), (26, 35)),
        [MuscleGroups.Forearms]   = Of((0, 4), (0, 8),  (8, 24),  (24, 30), (24, 30), (30, 40)),
        [MuscleGroups.Abs]        = Of((0, 4), (0, 4),  (4, 12),  (12, 20), (16, 24), (24, 32)),
        [MuscleGroups.Glutes]     = Of((2, 6), (6, 8),  (8, 24),  (24, 30), (24, 30), (30, 40)),
        [MuscleGroups.Quads]      = Of((2, 4), (4, 6),  (6, 14),  (14, 18), (10, 18), (18, 24)),
        [MuscleGroups.Hamstring]  = Of((0, 2), (2, 4),  (2, 8),   (8, 14),  (8, 14),  (14, 20)),
        [MuscleGroups.Calves]     = Of((2, 4), (4, 6),  (6, 16),  (16, 24), (16, 24), (24, 32))
        // Adductors: no published values
    };

    /// <summary>Landmarks of a group (null when there are no published values for it)</summary>
    public static MuscleVolumeLandmarks? For(MuscleGroups muscleGroup) => Landmarks.GetValueOrDefault(muscleGroup);

    private static MuscleVolumeLandmarks Of
    (
        (int Min, int Max) mv,
        (int Min, int Max) mev,
        (int Min, int Max) mav,
        (int Min, int Max) mrv,
        (int Min, int Max) priorityMav,
        (int Min, int Max) priorityMrv
    )
        => MuscleVolumeLandmarks.Create(Range(mv), Range(mev), Range(mav), Range(mrv), Range(priorityMav), Range(priorityMrv));

    private static VolumeRange Range((int Min, int Max) range) => VolumeRange.Create(range.Min, range.Max);
}
