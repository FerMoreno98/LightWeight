using LightWeight.shared.BuildingBlocks;
using LightWeight.Training.Domain.Events;
using LightWeight.Training.Domain.Exceptions;

namespace LightWeight.Training.Domain.Aggregates;

/// <summary>
/// A gym or place where a user trains (e.g. "Soria", "Madrid"). Soft deleted so historical sessions keep their
/// reference and name even after the user stops training there
/// </summary>
public sealed class TrainingLocation : AggregateRoot<Guid>
{
    public Guid UserId { get; private set; }
    public string Name { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }

    private TrainingLocation(Guid id, Guid userId, string name) : base(id)
    {
        UserId = userId;
        Name = name;
        IsDeleted = false;
    }

    public static TrainingLocation Create(Guid userId, string name)
    {
        if (userId == Guid.Empty)
            throw new UserIdEmptyDomainException();
        if (string.IsNullOrWhiteSpace(name))
            throw new NameEmptyDomainException();

        return new TrainingLocation(Guid.CreateVersion7(), userId, name.Trim());
    }

    /// <summary>Renames the location and emits an event when the name actually changes</summary>
    public void Rename(string name)
    {
        if (IsDeleted)
            throw new TrainingLocationDeletedDomainException();
        if (string.IsNullOrWhiteSpace(name))
            throw new NameEmptyDomainException();

        string trimmed = name.Trim();
        if (trimmed == Name) return;

        Name = trimmed;
        RaiseDomainEvent(new TrainingLocationRenamedDomainEvent(Id, UserId, Name));
    }

    /// <summary>Soft deletes the location so it can no longer be picked for new sessions</summary>
    public void Delete(DateTime now)
    {
        if (IsDeleted) return;
        IsDeleted = true;
        DeletedAt = now;
    }
}
