using FluentMigrator;

namespace LightWeight.Auth.Infrastructure.Migrations;

/// <summary>OAuth 2.1 tables for remote MCP clients (DCR clients, PKCE authorization codes, rotating refresh tokens)</summary>
[Migration(202612211000)]
public class CreateOAuthTables : Migration
{
    public override void Up()
    {
        Create.Table("auth_OAuthClients").InSchema("auth")
            .WithColumn("Id").AsGuid().PrimaryKey()
            .WithColumn("ClientId").AsString(64).NotNullable()
            .WithColumn("ClientName").AsString(100).NotNullable()
            .WithColumn("RedirectUris").AsString(int.MaxValue).NotNullable()
            .WithColumn("CreatedAt").AsCustom("timestamp with time zone").NotNullable();

        Create.UniqueConstraint("Uq_OAuthClients_ClientId")
            .OnTable("auth_OAuthClients").WithSchema("auth")
            .Column("ClientId");

        Create.Table("auth_OAuthAuthorizationCodes").InSchema("auth")
            .WithColumn("Id").AsGuid().PrimaryKey()
            .WithColumn("FamilyId").AsGuid().NotNullable()
            .WithColumn("CodeHash").AsString(64).NotNullable()
            .WithColumn("ClientId").AsString(64).NotNullable()
                .ForeignKey("Fk_OAuthAuthorizationCodes_Clients", "auth", "auth_OAuthClients", "ClientId")
                .OnDelete(System.Data.Rule.Cascade)
            .WithColumn("UserId").AsGuid().NotNullable()
                .ForeignKey("Fk_OAuthAuthorizationCodes_Users", "auth", "auth_Users", "Id")
                .OnDelete(System.Data.Rule.Cascade)
            .WithColumn("RedirectUri").AsString(512).NotNullable()
            .WithColumn("CodeChallenge").AsString(128).NotNullable()
            .WithColumn("Resource").AsString(256).NotNullable()
            .WithColumn("Scopes").AsString(200).NotNullable()
            .WithColumn("CreatedAt").AsCustom("timestamp with time zone").NotNullable()
            .WithColumn("ExpiresAt").AsCustom("timestamp with time zone").NotNullable()
            .WithColumn("UsedAt").AsCustom("timestamp with time zone").Nullable();

        Create.Index("Ux_OAuthAuthorizationCodes_CodeHash")
            .OnTable("auth_OAuthAuthorizationCodes").InSchema("auth")
            .OnColumn("CodeHash").Ascending()
            .WithOptions().Unique();

        Create.Table("auth_OAuthRefreshTokens").InSchema("auth")
            .WithColumn("Id").AsGuid().PrimaryKey()
            .WithColumn("FamilyId").AsGuid().NotNullable()
            .WithColumn("TokenHash").AsString(64).NotNullable()
            .WithColumn("ClientId").AsString(64).NotNullable()
                .ForeignKey("Fk_OAuthRefreshTokens_Clients", "auth", "auth_OAuthClients", "ClientId")
                .OnDelete(System.Data.Rule.Cascade)
            .WithColumn("ClientName").AsString(100).NotNullable()
            .WithColumn("UserId").AsGuid().NotNullable()
                .ForeignKey("Fk_OAuthRefreshTokens_Users", "auth", "auth_Users", "Id")
                .OnDelete(System.Data.Rule.Cascade)
            .WithColumn("Scopes").AsString(200).NotNullable()
            .WithColumn("Resource").AsString(256).NotNullable()
            .WithColumn("CreatedAt").AsCustom("timestamp with time zone").NotNullable()
            .WithColumn("ExpiresAt").AsCustom("timestamp with time zone").NotNullable()
            .WithColumn("LastUsedAt").AsCustom("timestamp with time zone").Nullable()
            .WithColumn("RotatedAt").AsCustom("timestamp with time zone").Nullable()
            .WithColumn("RevokedAt").AsCustom("timestamp with time zone").Nullable();

        Create.Index("Ux_OAuthRefreshTokens_TokenHash")
            .OnTable("auth_OAuthRefreshTokens").InSchema("auth")
            .OnColumn("TokenHash").Ascending()
            .WithOptions().Unique();

        Create.Index("Ix_OAuthRefreshTokens_FamilyId")
            .OnTable("auth_OAuthRefreshTokens").InSchema("auth")
            .OnColumn("FamilyId").Ascending();

        Create.Index("Ix_OAuthRefreshTokens_UserId")
            .OnTable("auth_OAuthRefreshTokens").InSchema("auth")
            .OnColumn("UserId").Ascending();
    }

    public override void Down()
    {
        Delete.Table("auth_OAuthRefreshTokens").InSchema("auth");
        Delete.Table("auth_OAuthAuthorizationCodes").InSchema("auth");
        Delete.Table("auth_OAuthClients").InSchema("auth");
    }
}
