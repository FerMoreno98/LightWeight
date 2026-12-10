using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Application.Utils;
using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.BodyMetrics.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.CorrectProgressPhoto;

public sealed class CorrectProgressPhotoCommandHandler : ICommandHandler<CorrectProgressPhotoCommand>
{
    private readonly IProgressPhotoRepository _photos;
    private readonly IBodyMetricsUnitOfWork _uow;
    private readonly IClock _clock;

    public CorrectProgressPhotoCommandHandler(IProgressPhotoRepository photos, IBodyMetricsUnitOfWork uow, IClock clock)
    {
        _photos = photos;
        _uow = uow;
        _clock = clock;
    }

    public async Task HandleAsync(CorrectProgressPhotoCommand command, CancellationToken ct = default)
    {
        ProgressPhoto photo = await _photos.GetByIdAsync(command.PhotoId, ct)
            ?? throw new PhotoNotFoundApplicationException();

        if (photo.UserId != command.UserId)
            throw new UnauthorizedAccessException();

        photo.Correct(UtcDate.Normalize(command.TakenAt), command.Pose, _clock.UtcNow);
        await _uow.SaveChangesAsync(ct);
    }
}
