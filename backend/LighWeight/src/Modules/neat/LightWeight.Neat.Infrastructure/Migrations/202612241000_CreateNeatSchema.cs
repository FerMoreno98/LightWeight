using FluentMigrator;

namespace LightWeight.Neat.Infrastructure.Migrations;

// Every module shares the same FluentMigrator runner and VersionInfo table, so the versions of
// this module (2026122410xx) must not collide with the ones of the others
[Migration(202612241000)]
public class CreateNeatSchema : Migration
{
    public override void Up()
    {
        Execute.Sql("CREATE SCHEMA IF NOT EXISTS neat;");
    }

    public override void Down()
    {
        Execute.Sql("DROP SCHEMA IF EXISTS neat CASCADE;");
    }
}
