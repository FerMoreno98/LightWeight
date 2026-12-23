using LightWeight.BodyMetrics.Application.Utils;
using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.BodyMetrics.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.BodyMetrics.Application.Commands.BodyFat.RegisterBodyFat;

public sealed class RegisterBodyFatCommandHandler : ICommandHandler<RegisterBodyFatCommand, Guid>
{
    private readonly IBodyFatMeasurementRepository _repository;
    private readonly IBodyMetricsUnitOfWork _UOW;
    private readonly IClock _clock;

    public RegisterBodyFatCommandHandler(IBodyFatMeasurementRepository repository, IBodyMetricsUnitOfWork uOW, IClock clock)
    {
        _repository = repository;
        _UOW = uOW;
        _clock = clock;
    }

    public async Task<Guid> HandleAsync(RegisterBodyFatCommand command, CancellationToken ct = default)
    {
        BodyFatMeasurement measurement = BodyFatMeasurement.Create
        (
            command.UserId,
            command.Percentage,
            command.Source,
            UtcDate.Normalize(command.MeasuredAt),
            _clock.UtcNow,
            command.MinPercentage,
            command.MaxPercentage,
            command.ReliabilityScore,
            command.Notes
        );
        await _repository.AddAsync(measurement, ct);
        await _UOW.SaveChangesAsync(ct);
        return measurement.Id;
    }
}
