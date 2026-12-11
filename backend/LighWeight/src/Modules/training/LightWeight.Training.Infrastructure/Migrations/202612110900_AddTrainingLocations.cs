using FluentMigrator;

namespace LightWeight.Training.Infrastructure.Migrations;

/// <summary>
/// Adds user-owned training locations (soft deletable) and links each training session optionally to one location
/// </summary>
[Migration(202612110900)]
public class AddTrainingLocations : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            CREATE TABLE training.""training_Locations"" (
                ""Id"" uuid NOT NULL PRIMARY KEY,
                ""UserId"" uuid NOT NULL,
                ""Name"" varchar(100) NOT NULL,
                ""IsDeleted"" boolean NOT NULL DEFAULT false,
                ""DeletedAt"" timestamptz NULL
            );

            CREATE INDEX ""Ix_TrainingLocation_UserId""
                ON training.""training_Locations"" (""UserId"");

            CREATE UNIQUE INDEX ""Ux_TrainingLocation_ActiveNamePerUser""
                ON training.""training_Locations"" (""UserId"", lower(""Name""))
                WHERE ""IsDeleted"" = false;

            ALTER TABLE training.""training_TrainingSessions""
                ADD COLUMN ""LocationId"" uuid NULL;

            ALTER TABLE training.""training_TrainingSessions""
                ADD CONSTRAINT ""FK_TrainingSession_Location""
                FOREIGN KEY (""LocationId"")
                REFERENCES training.""training_Locations"" (""Id"")
                ON DELETE RESTRICT;");
    }

    public override void Down()
    {
        Execute.Sql(@"
            ALTER TABLE training.""training_TrainingSessions""
                DROP CONSTRAINT ""FK_TrainingSession_Location"",
                DROP COLUMN ""LocationId"";

            DROP TABLE training.""training_Locations"";");
    }
}
