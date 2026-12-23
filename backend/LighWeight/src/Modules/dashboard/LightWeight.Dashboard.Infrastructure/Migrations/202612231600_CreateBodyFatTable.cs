using FluentMigrator;

namespace LightWeight.Dashboard.Infrastructure.Migrations;

[Migration(202612231600)]
public class CreateBodyFatTable : Migration
{
    public override void Up()
    {
        Create.Table("dashboard_BodyFat").InSchema("dashboard")
            .WithColumn("MeasurementId").AsGuid().PrimaryKey()
            .WithColumn("UserId").AsGuid().NotNullable()
            .WithColumn("MeasuredAt").AsCustom("timestamp with time zone").NotNullable()
            .WithColumn("Percentage").AsDecimal(5, 2).NotNullable()
            .WithColumn("Source").AsString(32).NotNullable()
            .WithColumn("MinPercentage").AsDecimal(5, 2).Nullable()
            .WithColumn("MaxPercentage").AsDecimal(5, 2).Nullable()
            .WithColumn("ReliabilityScore").AsInt32().Nullable()
            .WithColumn("Notes").AsString(800).Nullable();

        Create.Index("Ix_BodyFat_UserId_MeasuredAt")
            .OnTable("dashboard_BodyFat").InSchema("dashboard")
            .OnColumn("UserId").Ascending()
            .OnColumn("MeasuredAt").Ascending();
    }

    public override void Down()
    {
        Delete.Table("dashboard_BodyFat").InSchema("dashboard");
    }
}
