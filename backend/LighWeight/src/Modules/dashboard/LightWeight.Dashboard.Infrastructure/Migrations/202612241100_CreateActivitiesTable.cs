using FluentMigrator;

namespace LightWeight.Dashboard.Infrastructure.Migrations;

[Migration(202612241100)]
public class CreateActivitiesTable : Migration
{
    public override void Up()
    {
        // Projection of the logged activities of neat, keyed by their ActivityLogId. Date is a calendar day (Europe/Madrid)
        Create.Table("dashboard_Activities").InSchema("dashboard")
            .WithColumn("ActivityLogId").AsGuid().PrimaryKey()
            .WithColumn("UserId").AsGuid().NotNullable()
            .WithColumn("Date").AsDate().NotNullable()
            .WithColumn("Name").AsString(100).NotNullable()
            .WithColumn("Times").AsInt32().NotNullable()
            .WithColumn("CaloriesPerTime").AsInt32().NotNullable()
            .WithColumn("MinutesPerTime").AsInt32().Nullable();

        Create.Index("Ix_Activities_UserId_Date").OnTable("dashboard_Activities").InSchema("dashboard")
            .OnColumn("UserId").Ascending()
            .OnColumn("Date").Ascending();
    }

    public override void Down()
    {
        Delete.Table("dashboard_Activities").InSchema("dashboard");
    }
}
