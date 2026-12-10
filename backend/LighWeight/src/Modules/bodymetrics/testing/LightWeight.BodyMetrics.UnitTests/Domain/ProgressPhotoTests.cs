using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.BodyMetrics.Domain.Exceptions;

namespace LightWeight.BodyMetrics.UnitTests.Domain;

public class ProgressPhotoTests
{
    private static readonly DateTime Now = new(2026, 11, 26, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(PhotoPose.Front)]
    [InlineData(PhotoPose.Side)]
    [InlineData(PhotoPose.Back)]
    public void Create_WithValidData_SetsDeterministicStorageKeyAndProperties(PhotoPose pose)
    {
        var userId = Guid.CreateVersion7();
        DateTime takenAt = Now.AddDays(-2);

        ProgressPhoto photo = ProgressPhoto.Create(userId, takenAt, pose, 24_000, 420_000, Now);

        Assert.Equal(userId, photo.UserId);
        Assert.Equal(takenAt, photo.TakenAt);
        Assert.Equal(pose, photo.Pose);
        Assert.Equal($"{userId:D}/{photo.Id:D}", photo.StorageKey);
        Assert.Equal(24_000, photo.ThumbSize);
        Assert.Equal(420_000, photo.ViewSize);
        Assert.Equal(Now, photo.UploadedAt);
    }

    [Fact]
    public void Create_WithEmptyUserId_ThrowsDomainException()
    {
        Assert.Throws<UserIdEmptyDomainException>(() =>
            ProgressPhoto.Create(Guid.Empty, Now, PhotoPose.Front, 1024, 2048, Now));
    }

    [Fact]
    public void Create_TakenInTheFutureBeyondClockTolerance_ThrowsDomainException()
    {
        Assert.Throws<MeasuredInTheFutureDomainException>(() =>
            ProgressPhoto.Create(Guid.CreateVersion7(), Now.AddMinutes(6), PhotoPose.Front, 1024, 2048, Now));
    }

    [Fact]
    public void Create_WithinClockTolerance_Succeeds()
    {
        DateTime slightlyAhead = Now.AddMinutes(4);

        ProgressPhoto photo = ProgressPhoto.Create(Guid.CreateVersion7(), slightlyAhead, PhotoPose.Side, 1024, 2048, Now);

        Assert.Equal(slightlyAhead, photo.TakenAt);
    }

    [Fact]
    public void Create_WithUndefinedPose_ThrowsDomainException()
    {
        Assert.Throws<InvalidPhotoPoseDomainException>(() =>
            ProgressPhoto.Create(Guid.CreateVersion7(), Now, (PhotoPose)99, 1024, 2048, Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(28)]
    [InlineData(ProgressPhoto.MaxThumbSizeBytes + 1)]
    public void Create_WithThumbSizeOutOfRange_ThrowsDomainException(int thumbSize)
    {
        Assert.Throws<InvalidPhotoSizeDomainException>(() =>
            ProgressPhoto.Create(Guid.CreateVersion7(), Now, PhotoPose.Front, thumbSize, 2048, Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(28)]
    [InlineData(ProgressPhoto.MaxViewSizeBytes + 1)]
    public void Create_WithViewSizeOutOfRange_ThrowsDomainException(int viewSize)
    {
        Assert.Throws<InvalidPhotoSizeDomainException>(() =>
            ProgressPhoto.Create(Guid.CreateVersion7(), Now, PhotoPose.Back, 1024, viewSize, Now));
    }

    [Fact]
    public void Correct_UpdatesTakenAtAndPose()
    {
        ProgressPhoto photo = ProgressPhoto.Create(Guid.CreateVersion7(), Now.AddDays(-5), PhotoPose.Front, 1024, 4096, Now);
        DateTime newDate = Now.AddDays(-3);

        photo.Correct(newDate, PhotoPose.Back, Now);

        Assert.Equal(newDate, photo.TakenAt);
        Assert.Equal(PhotoPose.Back, photo.Pose);
    }

    [Fact]
    public void Correct_WithFutureDate_ThrowsAndPreservesOriginalState()
    {
        DateTime originalDate = Now.AddDays(-5);
        ProgressPhoto photo = ProgressPhoto.Create(Guid.CreateVersion7(), originalDate, PhotoPose.Front, 1024, 4096, Now);

        Assert.Throws<MeasuredInTheFutureDomainException>(() =>
            photo.Correct(Now.AddDays(1), PhotoPose.Side, Now));

        Assert.Equal(originalDate, photo.TakenAt);
        Assert.Equal(PhotoPose.Front, photo.Pose);
    }
}
