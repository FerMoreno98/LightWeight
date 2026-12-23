using FluentMigrator;

namespace LightWeight.BodyMetrics.Infrastructure.Migrations;

[Migration(202610141007)]
public class CreateBodyFatEstimationUsagesTable : Migration
{
    public override void Up()
    {
        Create.Table("bodymetrics_BodyFatEstimationUsages").InSchema("bodymetrics")
            .WithColumn("Id").AsGuid().PrimaryKey()
            .WithColumn("UserId").AsGuid().NotNullable()
            .WithColumn("RequestedAtUtc").AsCustom("timestamp with time zone").NotNullable()
            .WithColumn("Model").AsString(64).NotNullable()
            .WithColumn("Succeeded").AsBoolean().NotNullable()
            .WithColumn("Estimable").AsBoolean().NotNullable()
            .WithColumn("InputTokens").AsInt32().Nullable()
            .WithColumn("OutputTokens").AsInt32().Nullable();

        Create.Index("Ix_BodyFatEstimationUsages_UserId_RequestedAtUtc")
            .OnTable("bodymetrics_BodyFatEstimationUsages").InSchema("bodymetrics")
            .OnColumn("UserId").Ascending()
            .OnColumn("RequestedAtUtc").Ascending();

        Create.Index("Ix_BodyFatEstimationUsages_RequestedAtUtc")
            .OnTable("bodymetrics_BodyFatEstimationUsages").InSchema("bodymetrics")
            .OnColumn("RequestedAtUtc").Ascending();
    }

    public override void Down()
    {
        Delete.Table("bodymetrics_BodyFatEstimationUsages").InSchema("bodymetrics");
    }
}
