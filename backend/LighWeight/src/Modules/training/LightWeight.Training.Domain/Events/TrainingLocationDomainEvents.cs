using LightWeight.shared.BuildingBlocks;

namespace LightWeight.Training.Domain.Events;

/// <summary>A training location has been renamed</summary>
public sealed record TrainingLocationRenamedDomainEvent(Guid LocationId, Guid UserId, string Name) : DomainEvent;
