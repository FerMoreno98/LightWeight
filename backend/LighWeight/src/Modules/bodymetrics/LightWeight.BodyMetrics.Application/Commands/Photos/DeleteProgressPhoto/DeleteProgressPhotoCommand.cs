using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.DeleteProgressPhoto;

public sealed record DeleteProgressPhotoCommand(Guid PhotoId, Guid UserId) : ICommand;
