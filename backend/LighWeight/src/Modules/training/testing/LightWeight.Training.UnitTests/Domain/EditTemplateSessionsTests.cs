using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Exceptions;

namespace LightWeight.Training.UnitTests.Domain;

public class EditTemplateSessionsTests
{
    private static readonly DateTime Now = new(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);

    private static TrainingTemplate CreateTemplate(params string[] sessions)
    {
        TrainingTemplate template = TrainingTemplate.Create("Base", VolumeLandmarks.MEV, TrainingDistribution.FullBody, 7);
        foreach (string name in sessions)
            template.AddSessionTemplate(TemplateSession.Create(name));
        return template;
    }

    [Fact]
    public void Rename_ChangesTheTrimmedName()
    {
        // Arrange
        TemplateSession session = TemplateSession.Create("Torso");
        // Act
        session.Rename(" Torso A ");
        // Assert
        Assert.Equal("Torso A", session.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Rename_WithEmptyName_Throws(string name)
        => Assert.Throws<SessionNameEmptyDomainException>(() => TemplateSession.Create("Torso").Rename(name));

    [Fact]
    public void Create_TrimsTheName_AndRejectsAnEmptyOne()
    {
        Assert.Equal("Torso A", TemplateSession.Create(" Torso A ").Name);
        Assert.Throws<SessionNameEmptyDomainException>(() => TemplateSession.Create(null!));
    }

    [Fact]
    public void ReorderSessions_SetsTheNewOrder()
    {
        // Arrange
        TrainingTemplate template = CreateTemplate("A", "B", "C");
        List<Guid> ids = template.TemplateSessions.Select(s => s.Id).ToList();
        // Act
        template.ReorderSessions(new[] { ids[2], ids[0], ids[1] });
        // Assert
        Assert.Equal(new[] { "C", "A", "B" }, template.TemplateSessions.Select(s => s.Name));
    }

    [Fact]
    public void ReorderSessions_WithoutEverySessionExactlyOnce_Throws()
    {
        // Arrange
        TrainingTemplate template = CreateTemplate("A", "B", "C");
        List<Guid> ids = template.TemplateSessions.Select(s => s.Id).ToList();
        template.DeleteSessionTemplate(ids[2], Now);
        // Assert
        Assert.Throws<InvalidSessionOrderDomainException>(() => template.ReorderSessions(new[] { ids[0] }));
        Assert.Throws<InvalidSessionOrderDomainException>(() => template.ReorderSessions(new[] { ids[0], ids[0] }));
        Assert.Throws<InvalidSessionOrderDomainException>(() => template.ReorderSessions(new[] { ids[0], ids[2] }));
    }
}
