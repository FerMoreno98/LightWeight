using LightWeight.Neat.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LightWeight.Neat.Infrastructure.Configurations;

public class ActivityTemplateConfiguration : IEntityTypeConfiguration<ActivityTemplate>
{
    public void Configure(EntityTypeBuilder<ActivityTemplate> builder)
    {
        builder.ToTable("neat_ActivityTemplates");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("Id").ValueGeneratedNever();
        builder.Property(t => t.UserId).HasColumnName("UserId").IsRequired();
        builder.Property(t => t.Name).HasColumnName("Name").HasMaxLength(100).IsRequired();
        builder.Property(t => t.CaloriesPerTime).HasColumnName("CaloriesPerTime").IsRequired();
        builder.Property(t => t.MinutesPerTime).HasColumnName("MinutesPerTime");
        builder.Property(t => t.Description).HasColumnName("Description").HasMaxLength(300);
        builder.Property(t => t.IsDeleted).HasColumnName("IsDeleted").IsRequired();
        builder.Property(t => t.DeletedAt).HasColumnName("DeletedAt");
        builder.Ignore(t => t.DomainEvents);

        // Soft deleted templates are hidden from every query
        builder.HasQueryFilter(t => !t.IsDeleted);
    }
}
