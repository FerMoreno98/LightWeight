using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Events;
using LightWeight.Training.Domain.Exceptions;

namespace LightWeight.Training.UnitTests.Domain;

public class TrainingLocationTests
{
    private static readonly DateTime Now = new(2026, 12, 11, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_WithValidData_TrimsNameAndStartsActive()
    {
        var userId = Guid.CreateVersion7();

        TrainingLocation location = TrainingLocation.Create(userId, "  Soria  ");

        Assert.NotEqual(Guid.Empty, location.Id);
        Assert.Equal(userId, location.UserId);
        Assert.Equal("Soria", location.Name);
        Assert.False(location.IsDeleted);
        Assert.Null(location.DeletedAt);
        Assert.Empty(location.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyUserId_ThrowsDomainException()
    {
        Assert.Throws<UserIdEmptyDomainException>(() => TrainingLocation.Create(Guid.Empty, "Soria"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithEmptyName_ThrowsDomainException(string name)
    {
        Assert.Throws<NameEmptyDomainException>(() => TrainingLocation.Create(Guid.CreateVersion7(), name));
    }

    [Fact]
    public void Rename_WithNewName_UpdatesNameAndRaisesRenamedEvent()
    {
        TrainingLocation location = TrainingLocation.Create(Guid.CreateVersion7(), "Soria");

        location.Rename("  Gym Soria Centro  ");

        Assert.Equal("Gym Soria Centro", location.Name);
        var @event = Assert.IsType<TrainingLocationRenamedDomainEvent>(Assert.Single(location.DomainEvents));
        Assert.Equal(location.Id, @event.LocationId);
        Assert.Equal(location.UserId, @event.UserId);
        Assert.Equal("Gym Soria Centro", @event.Name);
    }

    [Fact]
    public void Rename_WithSameName_DoesNotRaiseEvent()
    {
        TrainingLocation location = TrainingLocation.Create(Guid.CreateVersion7(), "Soria");

        location.Rename("  Soria ");

        Assert.Equal("Soria", location.Name);
        Assert.Empty(location.DomainEvents);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rename_WithEmptyName_ThrowsDomainException(string name)
    {
        TrainingLocation location = TrainingLocation.Create(Guid.CreateVersion7(), "Soria");

        Assert.Throws<NameEmptyDomainException>(() => location.Rename(name));
    }

    [Fact]
    public void Rename_WhenDeleted_ThrowsDomainException()
    {
        TrainingLocation location = TrainingLocation.Create(Guid.CreateVersion7(), "Soria");
        location.Delete(Now);

        Assert.Throws<TrainingLocationDeletedDomainException>(() => location.Rename("Madrid"));
    }

    [Fact]
    public void Delete_MarksAsDeletedAndIsIdempotent()
    {
        TrainingLocation location = TrainingLocation.Create(Guid.CreateVersion7(), "Soria");

        location.Delete(Now);
        location.Delete(Now.AddDays(1));

        Assert.True(location.IsDeleted);
        Assert.Equal(Now, location.DeletedAt);
    }
}
