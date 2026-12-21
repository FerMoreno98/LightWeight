using FluentMigrator;

namespace LightWeight.Training.Infrastructure.Migrations;

/// <summary>
/// Adds RestPause to AdvanceTrainingTechniques on template and performed sets, and adds ParentSetId to performed sets
/// so drop sets, myo-reps and rest-pause sets can have flexible mini-sets linked to their main set
/// </summary>
[Migration(202612211530)]
public class AddRestPauseAndMiniSets : Migration
{
    public override void Up()
    {
        Execute.Sql(@"
            ALTER TABLE training.""training_TemplateSets""
                ADD COLUMN ""AdvanceTrainingTechniques_IsRestPause"" boolean NOT NULL DEFAULT false;

            ALTER TABLE training.""training_Sets""
                ADD COLUMN ""AdvanceTrainingTechniques_IsRestPause"" boolean NOT NULL DEFAULT false,
                ADD COLUMN ""ParentSetId"" uuid NULL;

            CREATE INDEX ""Ix_Set_ParentSetId""
                ON training.""training_Sets"" (""ParentSetId"");

            ALTER TABLE training.""training_Sets""
                ADD CONSTRAINT ""FK_Set_ParentSet""
                FOREIGN KEY (""ParentSetId"")
                REFERENCES training.""training_Sets"" (""Id"")
                ON DELETE CASCADE;");
    }

    public override void Down()
    {
        Execute.Sql(@"
            ALTER TABLE training.""training_Sets""
                DROP CONSTRAINT ""FK_Set_ParentSet"",
                DROP COLUMN ""ParentSetId"",
                DROP COLUMN ""AdvanceTrainingTechniques_IsRestPause"";

            ALTER TABLE training.""training_TemplateSets""
                DROP COLUMN ""AdvanceTrainingTechniques_IsRestPause"";");
    }
}
