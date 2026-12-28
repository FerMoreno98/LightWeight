using LightWeight.shared.BuildingBlocks;
using LightWeight.Training.Domain.Exceptions;

namespace LightWeight.Training.Domain.ValueObjects;

/// <summary>Weekly sets a volume landmark spans, both limits included</summary>
public sealed record VolumeRange : ValueObject
{
    private VolumeRange(int min, int max)
    {
        Min = min;
        Max = max;
    }

    public int Min { get; }
    public int Max { get; }

    public static VolumeRange Create(int min, int max)
    {
        if(min < 0 || max < min)
            throw new InvalidVolumeRangeDomainException();
        return new VolumeRange(min, max);
    }

    /// <summary>Whether this range starts and ends no later than the other one (they can overlap)</summary>
    internal bool GoesBefore(VolumeRange other) => Min <= other.Min && Max <= other.Max;
}
