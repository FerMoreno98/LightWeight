using FluentMigrator;

namespace LightWeight.BodyMetrics.Infrastructure.Migrations;

[Migration(202610141006)]
public class CreateBodyFatMeasurementsTable : Migration
{
    public override void Up()
    {
        Create.Table("bodymetrics_BodyFatMeasurements").InSchema("bodymetrics")
            .WithColumn("Id").AsGuid().PrimaryKey()
            .WithColumn("UserId").AsGuid().NotNullable()
            .WithColumn("Percentage").AsDecimal(5, 2).NotNullable()
            .WithColumn("Source").AsString(32).NotNullable()
            .WithColumn("MinPercentage").AsDecimal(5, 2).Nullable()
            .WithColumn("MaxPercentage").AsDecimal(5, 2).Nullable()
            .WithColumn("ReliabilityScore").AsInt32().Nullable()
            .WithColumn("Notes").AsString(800).Nullable()
            // Set from DateTime in UTC, so it is stored with time zone
            .WithColumn("MeasuredAt").AsCustom("timestamp with time zone").NotNullable();

        Create.Index("Ix_BodyFatMeasurements_UserId_MeasuredAt")
            .OnTable("bodymetrics_BodyFatMeasurements").InSchema("bodymetrics")
            .OnColumn("UserId").Ascending()
            .OnColumn("MeasuredAt").Ascending();
    }

    public override void Down()
    {
        Delete.Table("bodymetrics_BodyFatMeasurements").InSchema("bodymetrics");
    }
}
