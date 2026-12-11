using FluentMigrator;

namespace LightWeight.Dashboard.Infrastructure.Migrations;

[Migration(202612110930)]
public class AddLocationToTrainingSessions : Migration
{
    public override void Up()
    {
        Alter.Table("dashboard_TrainingSessions").InSchema("dashboard")
            .AddColumn("LocationId").AsGuid().Nullable()
            .AddColumn("LocationName").AsString(100).Nullable();

        Create.Index("Ix_TrainingSessions_UserId_LocationId").OnTable("dashboard_TrainingSessions").InSchema("dashboard")
            .OnColumn("UserId").Ascending()
            .OnColumn("LocationId").Ascending();
    }

    public override void Down()
    {
        Delete.Index("Ix_TrainingSessions_UserId_LocationId").OnTable("dashboard_TrainingSessions").InSchema("dashboard");
        Delete.Column("LocationName").FromTable("dashboard_TrainingSessions").InSchema("dashboard");
        Delete.Column("LocationId").FromTable("dashboard_TrainingSessions").InSchema("dashboard");
    }
}
