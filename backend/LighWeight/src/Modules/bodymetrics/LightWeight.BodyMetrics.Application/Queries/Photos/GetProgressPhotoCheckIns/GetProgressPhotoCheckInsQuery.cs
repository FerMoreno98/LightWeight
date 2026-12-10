using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoCheckIns;

/// <summary>
/// Lightweight index of every progress photo check-in date for a user (metadata only, no blobs),
/// designed to feed the two comparator date dropdowns without forcing the user to paginate the history.
/// </summary>
public sealed record GetProgressPhotoCheckInsQuery(Guid UserId) : IQuery<List<PhotoCheckInResponse>>;
