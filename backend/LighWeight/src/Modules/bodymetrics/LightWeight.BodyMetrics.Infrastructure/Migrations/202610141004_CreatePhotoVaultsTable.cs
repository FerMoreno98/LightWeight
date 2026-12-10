using FluentMigrator;

namespace LightWeight.BodyMetrics.Infrastructure.Migrations;

[Migration(202610141004)]
public class CreatePhotoVaultsTable : Migration
{
    public override void Up()
    {
        Create.Table("bodymetrics_PhotoVaults").InSchema("bodymetrics")
            .WithColumn("Id").AsGuid().PrimaryKey()
            .WithColumn("UserId").AsGuid().NotNullable()
            .WithColumn("Salt").AsBinary(32).NotNullable()
            .WithColumn("Iterations").AsInt32().NotNullable()
            .WithColumn("WrappedKey").AsBinary(256).NotNullable()
            .WithColumn("CreatedAt").AsCustom("timestamp with time zone").NotNullable()
            .WithColumn("UpdatedAt").AsCustom("timestamp with time zone").NotNullable();

        Create.Index("Ux_PhotoVaults_UserId").OnTable("bodymetrics_PhotoVaults").InSchema("bodymetrics")
            .OnColumn("UserId").Ascending()
            .WithOptions().Unique();
    }

    public override void Down()
    {
        Delete.Table("bodymetrics_PhotoVaults").InSchema("bodymetrics");
    }
}
