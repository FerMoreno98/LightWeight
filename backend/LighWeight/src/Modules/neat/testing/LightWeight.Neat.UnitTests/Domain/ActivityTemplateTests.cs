using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Exceptions;

namespace LightWeight.Neat.UnitTests.Domain;

public class ActivityTemplateTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Guid UserId = Guid.CreateVersion7();

    private static ActivityTemplate Protocol()
        => ActivityTemplate.Create(UserId, "Protocolo teletrabajo", 40, 5, "20 flexiones, 20 sentadillas, 20 zancadas");

    [Fact]
    public void Create_WithValidData_TrimsTheTextsAndStartsActive()
    {
        ActivityTemplate template = ActivityTemplate.Create(UserId, "  Fútbol  ", 600, 60, "  Con los del barrio ");

        Assert.NotEqual(Guid.Empty, template.Id);
        Assert.Equal(UserId, template.UserId);
        Assert.Equal("Fútbol", template.Name);
        Assert.Equal(600, template.CaloriesPerTime);
        Assert.Equal(60, template.MinutesPerTime);
        Assert.Equal("Con los del barrio", template.Description);
        Assert.False(template.IsDeleted);
        Assert.Null(template.DeletedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MinutesAndDescriptionAreOptional(string? description)
    {
        ActivityTemplate template = ActivityTemplate.Create(UserId, "10.000 pasos", 350, null, description);

        Assert.Null(template.MinutesPerTime);
        Assert.Null(template.Description);
    }

    [Fact]
    public void Create_WithoutUser_Throws()
        => Assert.Throws<UserIdEmptyDomainException>(() => ActivityTemplate.Create(Guid.Empty, "Fútbol", 600, null, null));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithoutName_Throws(string name)
        => Assert.Throws<ActivityNameEmptyDomainException>(() => ActivityTemplate.Create(UserId, name, 600, null, null));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(ActivityLimits.MaxCaloriesPerTime + 1)]
    public void Create_WithCaloriesOutOfRange_Throws(int calories)
        => Assert.Throws<InvalidActivityCaloriesDomainException>(() => ActivityTemplate.Create(UserId, "Fútbol", calories, null, null));

    [Theory]
    [InlineData(0)]
    [InlineData(ActivityLimits.MaxMinutesPerTime + 1)]
    public void Create_WithMinutesOutOfRange_Throws(int minutes)
        => Assert.Throws<InvalidActivityMinutesDomainException>(() => ActivityTemplate.Create(UserId, "Fútbol", 600, minutes, null));

    [Fact]
    public void Update_ReplacesEveryValue()
    {
        ActivityTemplate template = Protocol();

        template.Update(" HIIT ", 150, null, null);

        Assert.Equal("HIIT", template.Name);
        Assert.Equal(150, template.CaloriesPerTime);
        Assert.Null(template.MinutesPerTime);
        Assert.Null(template.Description);
    }

    [Fact]
    public void Update_WithAnInvalidValue_ChangesNothing()
    {
        ActivityTemplate template = Protocol();

        Assert.Throws<InvalidActivityMinutesDomainException>(() => template.Update("HIIT", 150, 0, null));

        Assert.Equal("Protocolo teletrabajo", template.Name);
        Assert.Equal(40, template.CaloriesPerTime);
    }

    [Fact]
    public void Update_WhenDeleted_Throws()
    {
        ActivityTemplate template = Protocol();
        template.Delete(Now);

        Assert.Throws<ActivityTemplateDeletedDomainException>(() => template.Update("HIIT", 150, null, null));
    }

    [Fact]
    public void Delete_IsSoftAndIdempotent()
    {
        ActivityTemplate template = Protocol();

        template.Delete(Now);
        template.Delete(Now.AddDays(1));

        Assert.True(template.IsDeleted);
        Assert.Equal(Now, template.DeletedAt);
    }
}
