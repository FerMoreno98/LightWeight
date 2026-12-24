using FluentMigrator;

namespace LightWeight.Neat.Infrastructure.Migrations;

/// <summary>Activity templates (soft deletable) and what was done of each one per day</summary>
[Migration(202612241001)]
public class CreateActivityTables : Migration
{
    public override void Up()
    {
        // The active names are unique per user; a deleted one can be used again.
        // Date is a calendar day of the user (Europe/Madrid), without time: a plain date column
        Execute.Sql(@"
            CREATE TABLE neat.""neat_ActivityTemplates"" (
                ""Id"" uuid NOT NULL PRIMARY KEY,
                ""UserId"" uuid NOT NULL,
                ""Name"" varchar(100) NOT NULL,
                ""CaloriesPerTime"" integer NOT NULL,
                ""MinutesPerTime"" integer NULL,
                ""Description"" varchar(300) NULL,
                ""IsDeleted"" boolean NOT NULL DEFAULT false,
                ""DeletedAt"" timestamptz NULL
            );

            CREATE UNIQUE INDEX ""Ux_ActivityTemplates_ActiveNamePerUser""
                ON neat.""neat_ActivityTemplates"" (""UserId"", lower(""Name""))
                WHERE ""IsDeleted"" = false;

            CREATE TABLE neat.""neat_ActivityLogs"" (
                ""Id"" uuid NOT NULL PRIMARY KEY,
                ""UserId"" uuid NOT NULL,
                ""TemplateId"" uuid NOT NULL
                    CONSTRAINT ""FK_ActivityLogs_Template"" REFERENCES neat.""neat_ActivityTemplates"" (""Id"") ON DELETE RESTRICT,
                ""Date"" date NOT NULL,
                ""Name"" varchar(100) NOT NULL,
                ""Times"" integer NOT NULL,
                ""CaloriesPerTime"" integer NOT NULL,
                ""MinutesPerTime"" integer NULL
            );

            CREATE UNIQUE INDEX ""Ux_ActivityLogs_TemplateId_Date""
                ON neat.""neat_ActivityLogs"" (""TemplateId"", ""Date"");

            CREATE INDEX ""Ix_ActivityLogs_UserId_Date""
                ON neat.""neat_ActivityLogs"" (""UserId"", ""Date"");");
    }

    public override void Down()
    {
        Delete.Table("neat_ActivityLogs").InSchema("neat");
        Delete.Table("neat_ActivityTemplates").InSchema("neat");
    }
}
