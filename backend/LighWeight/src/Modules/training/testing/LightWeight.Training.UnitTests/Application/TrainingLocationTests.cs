using LightWeight.shared.Types;
using LightWeight.Training.Application.Commands.TrainingLocations.CreateTrainingLocation;
using LightWeight.Training.Application.Commands.TrainingLocations.DeleteTrainingLocation;
using LightWeight.Training.Application.Commands.TrainingLocations.RenameTrainingLocation;
using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Application.Queries.TrainingLocations.GetUserTrainingLocations;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.Uow;
using NSubstitute;

namespace LightWeight.Training.UnitTests.Application;

public class TrainingLocationTests
{
    private static readonly DateTime Now = new(2026, 12, 11, 9, 0, 0, DateTimeKind.Utc);

    private sealed class Scenario
    {
        public Guid UserId { get; } = Guid.CreateVersion7();
        public ITrainingLocationRepository Locations { get; } = Substitute.For<ITrainingLocationRepository>();
        public ITrainingUnitOfWork Uow { get; } = Substitute.For<ITrainingUnitOfWork>();
        public IClock Clock { get; } = Substitute.For<IClock>();

        public Scenario()
        {
            Clock.UtcNow.Returns(Now);
        }

        public CreateTrainingLocationCommandHandler CreateHandler() => new(Locations, Uow);
        public RenameTrainingLocationCommandHandler RenameHandler() => new(Locations, Uow);
        public DeleteTrainingLocationCommandHandler DeleteHandler() => new(Locations, Uow, Clock);
        public GetUserTrainingLocationsQueryHandler ListHandler() => new(Locations);
    }

    // ---------------------------------------------------------------- Create

    [Fact]
    public async Task Create_WithUniqueName_AddsAndSavesLocation()
    {
        var scenario = new Scenario();
        scenario.Locations.ExistsActiveByNameAsync(scenario.UserId, "Soria").Returns(false);

        Guid id = await scenario.CreateHandler().HandleAsync(new CreateTrainingLocationCommand(scenario.UserId, "  Soria  "));

        await scenario.Locations.Received(1).AddAsync(
            Arg.Is<TrainingLocation>(l => l.Id == id && l.UserId == scenario.UserId && l.Name == "Soria"),
            Arg.Any<CancellationToken>());
        await scenario.Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_WithDuplicateActiveName_ThrowsConflict()
    {
        var scenario = new Scenario();
        scenario.Locations.ExistsActiveByNameAsync(scenario.UserId, "Soria").Returns(true);

        await Assert.ThrowsAsync<TrainingLocationAlreadyExistsApplicationException>(
            () => scenario.CreateHandler().HandleAsync(new CreateTrainingLocationCommand(scenario.UserId, "Soria")));
        await scenario.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateValidator_WithEmptyName_Fails(string name)
    {
        var result = new CreateTrainingLocationCommandValidator().Validate(new CreateTrainingLocationCommand(Guid.CreateVersion7(), name));

        Assert.False(result.IsValid);
    }

    // ---------------------------------------------------------------- Rename

    [Fact]
    public async Task Rename_WithUniqueName_RenamesAndSaves()
    {
        var scenario = new Scenario();
        var location = TrainingLocation.Create(scenario.UserId, "Soria");
        scenario.Locations.GetByIdAsync(location.Id).Returns(location);
        scenario.Locations.ExistsActiveByNameAsync(scenario.UserId, "Soria Centro", location.Id).Returns(false);

        await scenario.RenameHandler().HandleAsync(new RenameTrainingLocationCommand(location.Id, scenario.UserId, " Soria Centro "));

        Assert.Equal("Soria Centro", location.Name);
        await scenario.Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Rename_NotFound_ThrowsNotFound()
    {
        var scenario = new Scenario();

        await Assert.ThrowsAsync<TrainingLocationNotFoundApplicationException>(
            () => scenario.RenameHandler().HandleAsync(new RenameTrainingLocationCommand(Guid.CreateVersion7(), scenario.UserId, "Madrid")));
    }

    [Fact]
    public async Task Rename_OfAnotherUser_ThrowsUnauthorized()
    {
        var scenario = new Scenario();
        var location = TrainingLocation.Create(Guid.CreateVersion7(), "Soria");
        scenario.Locations.GetByIdAsync(location.Id).Returns(location);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => scenario.RenameHandler().HandleAsync(new RenameTrainingLocationCommand(location.Id, scenario.UserId, "Madrid")));
    }

    [Fact]
    public async Task Rename_ToExistingActiveName_ThrowsConflict()
    {
        var scenario = new Scenario();
        var location = TrainingLocation.Create(scenario.UserId, "Soria");
        scenario.Locations.GetByIdAsync(location.Id).Returns(location);
        scenario.Locations.ExistsActiveByNameAsync(scenario.UserId, "Madrid", location.Id).Returns(true);

        await Assert.ThrowsAsync<TrainingLocationAlreadyExistsApplicationException>(
            () => scenario.RenameHandler().HandleAsync(new RenameTrainingLocationCommand(location.Id, scenario.UserId, "Madrid")));
    }

    // ---------------------------------------------------------------- Delete

    [Fact]
    public async Task Delete_OwnedLocation_SoftDeletesAndSaves()
    {
        var scenario = new Scenario();
        var location = TrainingLocation.Create(scenario.UserId, "Soria");
        scenario.Locations.GetByIdAsync(location.Id).Returns(location);

        await scenario.DeleteHandler().HandleAsync(new DeleteTrainingLocationCommand(location.Id, scenario.UserId));

        Assert.True(location.IsDeleted);
        Assert.Equal(Now, location.DeletedAt);
        await scenario.Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_NotFound_ThrowsNotFound()
    {
        var scenario = new Scenario();

        await Assert.ThrowsAsync<TrainingLocationNotFoundApplicationException>(
            () => scenario.DeleteHandler().HandleAsync(new DeleteTrainingLocationCommand(Guid.CreateVersion7(), scenario.UserId)));
    }

    [Fact]
    public async Task Delete_OfAnotherUser_ThrowsUnauthorized()
    {
        var scenario = new Scenario();
        var location = TrainingLocation.Create(Guid.CreateVersion7(), "Soria");
        scenario.Locations.GetByIdAsync(location.Id).Returns(location);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => scenario.DeleteHandler().HandleAsync(new DeleteTrainingLocationCommand(location.Id, scenario.UserId)));
    }

    // ---------------------------------------------------------------- List

    [Fact]
    public async Task GetUserTrainingLocations_ReturnsUserActiveLocations()
    {
        var scenario = new Scenario();
        var madrid = TrainingLocation.Create(scenario.UserId, "Madrid");
        var soria = TrainingLocation.Create(scenario.UserId, "Soria");
        scenario.Locations.GetByUserIdAsync(scenario.UserId).Returns(new List<TrainingLocation> { madrid, soria });

        var result = await scenario.ListHandler().HandleAsync(new GetUserTrainingLocationsQuery(scenario.UserId));

        Assert.Equal(2, result.Count);
        Assert.Equal([madrid.Id, soria.Id], result.Select(r => r.Id));
        Assert.Equal(["Madrid", "Soria"], result.Select(r => r.Name));
    }
}
