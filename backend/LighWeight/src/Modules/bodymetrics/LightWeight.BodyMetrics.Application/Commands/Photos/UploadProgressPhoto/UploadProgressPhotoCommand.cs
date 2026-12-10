using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.UploadProgressPhoto;

public sealed record UploadProgressPhotoCommand(
    Guid UserId,
    DateTime TakenAt,
    PhotoPose Pose,
    Stream Thumb,
    int ThumbSize,
    Stream View,
    int ViewSize) : ICommand<Guid>;
