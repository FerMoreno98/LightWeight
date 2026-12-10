using FluentMigrator;

namespace LightWeight.BodyMetrics.Infrastructure.Migrations;

[Migration(202610141005)]
public class CreateProgressPhotosTable : Migration
{
    public override void Up()
    {
        Create.Table("bodymetrics_ProgressPhotos").InSchema("bodymetrics")
            .WithColumn("Id").AsGuid().PrimaryKey()
            .WithColumn("UserId").AsGuid().NotNullable()
            .WithColumn("TakenAt").AsCustom("timestamp with time zone").NotNullable()
            .WithColumn("Pose").AsString(16).NotNullable()
            .WithColumn("StorageKey").AsString(128).NotNullable()
            .WithColumn("ThumbSize").AsInt32().NotNullable()
            .WithColumn("ViewSize").AsInt32().NotNullable()
            .WithColumn("UploadedAt").AsCustom("timestamp with time zone").NotNullable();

        Create.Index("Ix_ProgressPhotos_UserId_TakenAt").OnTable("bodymetrics_ProgressPhotos").InSchema("bodymetrics")
            .OnColumn("UserId").Ascending()
            .OnColumn("TakenAt").Ascending();

        Create.Index("Ux_ProgressPhotos_StorageKey").OnTable("bodymetrics_ProgressPhotos").InSchema("bodymetrics")
            .OnColumn("StorageKey").Ascending()
            .WithOptions().Unique();
    }

    public override void Down()
    {
        Delete.Table("bodymetrics_ProgressPhotos").InSchema("bodymetrics");
    }
}
