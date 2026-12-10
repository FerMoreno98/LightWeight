using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.BodyMetrics.Domain.Exceptions;
using LightWeight.BodyMetrics.Domain.ValueObjects;
using LightWeight.shared.BuildingBlocks;

namespace LightWeight.BodyMetrics.Domain.Aggregates;

/// <summary>
/// Metadata of a single client-side encrypted progress photo (front, side or back).
/// The server never inspects image contents; it only tracks date, pose, deterministic storage key and sizes.
/// </summary>
public sealed class ProgressPhoto : AggregateRoot<Guid>
{
    /// <summary>Minimum encrypted envelope payload: 1-byte version + 12-byte IV + 16-byte GCM tag</summary>
    public const int MinEncryptedBlobBytes = 29;
    /// <summary>Maximum encrypted thumbnail size (512 KB)</summary>
    public const int MaxThumbSizeBytes = 512 * 1024;
    /// <summary>Maximum encrypted full-view size (3 MB)</summary>
    public const int MaxViewSizeBytes = 3 * 1024 * 1024;
    /// <summary>Maximum number of progress photos stored per user</summary>
    public const int MaxPhotosPerUser = 300;

    private ProgressPhoto(
        Guid id,
        Guid userId,
        DateTime takenAt,
        PhotoPose pose,
        string storageKey,
        int thumbSize,
        int viewSize,
        DateTime uploadedAt) : base(id)
    {
        UserId = userId;
        TakenAt = takenAt;
        Pose = pose;
        StorageKey = storageKey;
        ThumbSize = thumbSize;
        ViewSize = viewSize;
        UploadedAt = uploadedAt;
    }

    public Guid UserId { get; private set; }
    /// <summary>When the photo was taken (UTC); used to group check-ins by calendar date</summary>
    public DateTime TakenAt { get; private set; }
    /// <summary>Pose captured in the photo</summary>
    public PhotoPose Pose { get; private set; }
    /// <summary>Deterministic storage identifier ({userId}/{photoId}); never built from user input</summary>
    public string StorageKey { get; private set; }
    /// <summary>Encrypted thumbnail size, in bytes</summary>
    public int ThumbSize { get; private set; }
    /// <summary>Encrypted view image size, in bytes</summary>
    public int ViewSize { get; private set; }
    /// <summary>When the server persisted the photo (UTC)</summary>
    public DateTime UploadedAt { get; private set; }

    /// <summary>Creates a new progress photo aggregate after validating all domain invariants</summary>
    public static ProgressPhoto Create(
        Guid userId,
        DateTime takenAt,
        PhotoPose pose,
        int thumbSize,
        int viewSize,
        DateTime now)
    {
        MeasurementRules.EnsureUser(userId);
        EnsureValidMetadata(takenAt, pose, now);
        EnsureValidSize(nameof(ThumbSize), thumbSize, MaxThumbSizeBytes);
        EnsureValidSize(nameof(ViewSize), viewSize, MaxViewSizeBytes);

        Guid id = Guid.CreateVersion7();
        string storageKey = BuildStorageKey(userId, id);

        return new ProgressPhoto(id, userId, takenAt, pose, storageKey, thumbSize, viewSize, now);
    }

    /// <summary>Corrects the date and/or pose of an existing progress photo</summary>
    public void Correct(DateTime takenAt, PhotoPose pose, DateTime now)
    {
        EnsureValidMetadata(takenAt, pose, now);
        TakenAt = takenAt;
        Pose = pose;
    }

    private static string BuildStorageKey(Guid userId, Guid photoId) => $"{userId:D}/{photoId:D}";

    private static void EnsureValidMetadata(DateTime takenAt, PhotoPose pose, DateTime now)
    {
        MeasurementRules.EnsureNotInTheFuture(takenAt, now);
        if (!System.Enum.IsDefined(pose))
            throw new InvalidPhotoPoseDomainException();
    }

    private static void EnsureValidSize(string variant, int sizeBytes, int maxBytes)
    {
        if (sizeBytes < MinEncryptedBlobBytes || sizeBytes > maxBytes)
            throw new InvalidPhotoSizeDomainException(variant, MinEncryptedBlobBytes, maxBytes);
    }
}
