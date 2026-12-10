using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.CorrectProgressPhoto;

public sealed record CorrectProgressPhotoCommand(
    Guid PhotoId,
    Guid UserId,
    DateTime TakenAt,
    PhotoPose Pose) : ICommand;
