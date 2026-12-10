using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Application.Storage;
using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoFile;

public sealed class GetProgressPhotoFileQueryHandler
    : IQueryHandler<GetProgressPhotoFileQuery, ProgressPhotoFileResponse>
{
    private readonly IProgressPhotoRepository _photos;
    private readonly IPhotoStorage _storage;

    public GetProgressPhotoFileQueryHandler(IProgressPhotoRepository photos, IPhotoStorage storage)
    {
        _photos = photos;
        _storage = storage;
    }

    public async Task<ProgressPhotoFileResponse> HandleAsync(GetProgressPhotoFileQuery query, CancellationToken ct = default)
    {
        ProgressPhoto photo = await _photos.GetByIdAsync(query.PhotoId, ct)
            ?? throw new PhotoNotFoundApplicationException();

        if (photo.UserId != query.UserId)
            throw new UnauthorizedAccessException();

        Stream stream = await _storage.OpenReadAsync(photo.StorageKey, query.Variant, ct)
            ?? throw new PhotoFileNotFoundApplicationException();

        int sizeBytes = query.Variant == PhotoFileVariant.Thumb ? photo.ThumbSize : photo.ViewSize;
        return new ProgressPhotoFileResponse(stream, sizeBytes);
    }
}
