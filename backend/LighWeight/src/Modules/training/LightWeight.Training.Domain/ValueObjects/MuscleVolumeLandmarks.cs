using LightWeight.shared.BuildingBlocks;
using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Exceptions;

namespace LightWeight.Training.Domain.ValueObjects;

/// <summary>
/// Volume landmarks of a muscle group in <b>direct</b> sets per week (the indirect work is already discounted). They are population averages to start from,
/// not limits: nothing in the domain rejects a volume because of them
/// </summary>
public sealed record MuscleVolumeLandmarks : ValueObject
{
    private MuscleVolumeLandmarks(VolumeRange mv, VolumeRange mev, VolumeRange mav, VolumeRange mrv, VolumeRange priorityMav, VolumeRange priorityMrv)
    {
        MV = mv;
        MEV = mev;
        MAV = mav;
        MRV = mrv;
        PriorityMAV = priorityMav;
        PriorityMRV = priorityMrv;
    }

    public VolumeRange MV { get; }
    public VolumeRange MEV { get; }
    public VolumeRange MAV { get; }
    public VolumeRange MRV { get; }
    /// <summary>MAV when this group is prioritized and the volume of the others is clearly reduced (MAV*P)</summary>
    public VolumeRange PriorityMAV { get; }
    /// <summary>MRV when this group is prioritized and the volume of the others is clearly reduced (MRV*P)</summary>
    public VolumeRange PriorityMRV { get; }

    public static MuscleVolumeLandmarks Create
    (
        VolumeRange mv,
        VolumeRange mev,
        VolumeRange mav,
        VolumeRange mrv,
        VolumeRange priorityMav,
        VolumeRange priorityMrv
    )
    {
        if(!mv.GoesBefore(mev) || !mev.GoesBefore(mav) || !mav.GoesBefore(mrv) || !priorityMav.GoesBefore(priorityMrv))
            throw new InvalidVolumeRangeDomainException();
        return new MuscleVolumeLandmarks(mv, mev, mav, mrv, priorityMav, priorityMrv);
    }

    /// <summary>
    /// Zone of the weekly direct sets, without prioritizing the group. The published ranges share limits and leave
    /// gaps: a shared limit counts as the lower zone, and a gap as the last landmark already reached
    /// </summary>
    public VolumeZone Classify(decimal weeklyDirectSets)
    {
        if(weeklyDirectSets < MV.Min) return VolumeZone.BelowMV;
        if(weeklyDirectSets <= MV.Max || weeklyDirectSets < MEV.Min) return VolumeZone.MV;
        if(weeklyDirectSets <= MEV.Max || weeklyDirectSets < MAV.Min) return VolumeZone.MEV;
        if(weeklyDirectSets <= MAV.Max || weeklyDirectSets < MRV.Min) return VolumeZone.MAV;
        return weeklyDirectSets <= MRV.Max ? VolumeZone.MRV : VolumeZone.AboveMRV;
    }
}
