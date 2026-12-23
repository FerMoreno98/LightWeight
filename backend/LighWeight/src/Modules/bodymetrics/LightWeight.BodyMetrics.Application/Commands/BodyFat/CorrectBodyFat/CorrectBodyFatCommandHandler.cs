using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Application.Utils;
using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.BodyMetrics.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.BodyMetrics.Application.Commands.BodyFat.CorrectBodyFat;

public sealed class CorrectBodyFatCommandHandler : ICommandHandler<CorrectBodyFatCommand>
{
    private readonly IBodyFatMeasurementRepository _repository;
    private readonly IBodyMetricsUnitOfWork _UOW;
    private readonly IClock _clock;

    public CorrectBodyFatCommandHandler(IBodyFatMeasurementRepository repository, IBodyMetricsUnitOfWork uOW, IClock clock)
    {
        _repository = repository;
        _UOW = uOW;
        _clock = clock;
    }

    public async Task HandleAsync(CorrectBodyFatCommand command, CancellationToken ct = default)
    {
        BodyFatMeasurement measurement = await _repository.GetByIdAsync(command.MeasurementId)
            ?? throw new MeasurementNotFoundApplicationException();
        if (measurement.UserId != command.UserId)
        {
            throw new UnauthorizedAccessException();
        }
        measurement.Correct
        (
            command.Percentage,
            command.Source,
            UtcDate.Normalize(command.MeasuredAt),
            _clock.UtcNow,
            command.MinPercentage,
            command.MaxPercentage,
            command.ReliabilityScore,
            command.Notes
        );
        await _UOW.SaveChangesAsync(ct);
    }
}
