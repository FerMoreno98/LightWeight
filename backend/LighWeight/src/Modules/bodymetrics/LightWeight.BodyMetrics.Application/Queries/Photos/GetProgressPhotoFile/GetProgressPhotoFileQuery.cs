using LightWeight.BodyMetrics.Application.Storage;
using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoFile;

public sealed record GetProgressPhotoFileQuery(
    Guid PhotoId,
    Guid UserId,
    PhotoFileVariant Variant) : IQuery<ProgressPhotoFileResponse>;

public sealed record ProgressPhotoFileResponse(Stream Content, int SizeBytes);
