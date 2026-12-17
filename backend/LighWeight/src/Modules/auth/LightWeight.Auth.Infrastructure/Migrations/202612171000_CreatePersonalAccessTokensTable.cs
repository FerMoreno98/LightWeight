using FluentMigrator;

namespace LightWeight.Auth.Infrastructure.Migrations;

/// <summary>Personal access tokens (PATs) for external clients such as MCP</summary>
[Migration(202612171000)]
public class CreatePersonalAccessTokensTable : Migration
{
    public override void Up()
    {
        Create.Table("auth_PersonalAccessTokens").InSchema("auth")
            .WithColumn("Id").AsGuid().PrimaryKey()
            .WithColumn("UserId").AsGuid().NotNullable()
                .ForeignKey("Fk_PersonalAccessTokens_Users", "auth", "auth_Users", "Id")
                .OnDelete(System.Data.Rule.Cascade)
            .WithColumn("Name").AsString(60).NotNullable()
            .WithColumn("TokenPrefix").AsString(20).NotNullable()
            .WithColumn("TokenHash").AsString(64).NotNullable()
            .WithColumn("Scopes").AsString(200).NotNullable()
            .WithColumn("CreatedAt").AsCustom("timestamp with time zone").NotNullable()
            .WithColumn("ExpiresAt").AsCustom("timestamp with time zone").Nullable()
            .WithColumn("LastUsedAt").AsCustom("timestamp with time zone").Nullable()
            .WithColumn("RevokedAt").AsCustom("timestamp with time zone").Nullable();

        Create.Index("Ux_PersonalAccessTokens_TokenHash")
            .OnTable("auth_PersonalAccessTokens").InSchema("auth")
            .OnColumn("TokenHash").Ascending()
            .WithOptions().Unique();

        Create.Index("Ix_PersonalAccessTokens_UserId")
            .OnTable("auth_PersonalAccessTokens").InSchema("auth")
            .OnColumn("UserId").Ascending();
    }

    public override void Down()
    {
        Delete.Table("auth_PersonalAccessTokens").InSchema("auth");
    }
}
