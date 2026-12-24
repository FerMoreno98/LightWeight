namespace LightWeight.Neat.Domain.Uow;

/// <summary>Saves the changes of the module and then dispatches the domain events of the saved aggregates</summary>
public interface INeatUnitOfWork
{
    Task SaveChangesAsync(CancellationToken ct);
}
