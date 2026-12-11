using LightWeight.Dashboard.Application.Projections.Training;
using LightWeight.shared.Contracts.Training;
using LightWeight.shared.Messaging;

namespace LightWeight.Dashboard.Application.Projectors.Training;

/// <summary>
/// Updates the projected location name on past sessions when the user renames a training location,
/// so charts and history reflect the new label immediately without a full rebuild
/// </summary>
public sealed class TrainingLocationProjector : IIntegrationEventHandler<TrainingLocationRenamedIntegrationEvent>
{
    private readonly ITrainingProjectionStore _store;

    public TrainingLocationProjector(ITrainingProjectionStore store)
        => _store = store;

    public Task HandleAsync(TrainingLocationRenamedIntegrationEvent @event, CancellationToken ct = default)
        => _store.RenameLocationAsync(@event.UserId, @event.LocationId, @event.Name, ct);
}
