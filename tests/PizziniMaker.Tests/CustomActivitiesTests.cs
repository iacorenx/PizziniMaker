using PizziniMaker.Core;

namespace PizziniMaker.Tests;

public sealed class CustomActivitiesTests
{
    [Fact]
    public void DefaultCatalog_ContainsFormationAndTravelButNoLongerTransfer()
    {
        var options = ActivityCatalog.GetActivityOptions(AppSettings.CreateDefaultCustomActivities());

        Assert.DoesNotContain(options, option => option.CustomName == "TRASFERTA");
        Assert.Contains(options, option => option.CustomName == "FORMAZIONE" && option.Icon == "🎓");
        Assert.Contains(options, option => option.Type == ActivityType.Viaggio && option.Name == "VIAGGIO");
    }

    [Fact]
    public void CustomActivity_IsWrittenToLog()
    {
        var day = WorkDay.CreateNew(new DateOnly(2026, 11, 16));
        day.Entries[0] = new ActivityEntry
        {
            Type = ActivityType.Custom,
            CustomActivityName = "TRASFERTA",
            CustomActivityIcon = "✈️",
            Minutes = 480
        };

        var log = LogFormatter.Format(day, "Dipendente");

        Assert.Contains("TRASFERTA - 8 ore", log);
    }

    [Fact]
    public void DescriptionFlag_IsCarriedToActivityOptions()
    {
        var options = ActivityCatalog.GetActivityOptions(
        [
            new CustomActivityDefinition { Name = "corsi", Icon = "📚", HasDescription = true },
            new CustomActivityDefinition { Name = "RIUNIONE", Icon = "🤝" }
        ]);

        Assert.True(options.Single(option => option.CustomName == "CORSI").HasDescription);
        Assert.False(options.Single(option => option.CustomName == "RIUNIONE").HasDescription);
        Assert.DoesNotContain(options, option => option.Type != ActivityType.Custom && option.HasDescription);
    }

    [Fact]
    public void DefaultFormation_HasDescription()
    {
        Assert.True(AppSettings.CreateDefaultCustomActivities().Single(activity => activity.Name == "FORMAZIONE").HasDescription);
    }

    [Fact]
    public void SettingsWithoutDescriptionFlag_LoadAsWithoutDescription()
    {
        var directory = Path.Combine(Path.GetTempPath(), "PizziniMakerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "Impostazioni.json"),
                """{"schemaVersion":4,"employeeName":"Prova","customActivities":[{"name":"CORSI","icon":"📚"}]}""");

            var settings = new PizziniStore(directory).LoadSettings(saveMigration: false);

            Assert.False(settings.CustomActivities.Single().HasDescription);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void CustomActivityDescription_IsWrittenToLogAndSlip()
    {
        var day = WorkDay.CreateNew(new DateOnly(2026, 11, 16));
        day.Entries[0] = new ActivityEntry
        {
            Type = ActivityType.Custom,
            CustomActivityName = "FORMAZIONE",
            CustomActivityIcon = "🎓",
            WorkCardComment = " Sicurezza cantieri ",
            IsCad = false,
            Minutes = 480
        };

        Assert.Contains("FORMAZIONE - Sicurezza cantieri - 8 ore", LogFormatter.Format(day, "Dipendente"));
        Assert.Equal("FORMAZIONE Sicurezza cantieri — 8 ore", PrintSlipBuilder.FormatLine(day.Entries[0]));
    }

    [Fact]
    public void CustomActivityDescription_ChangesSlipFingerprint()
    {
        var day = WorkDay.CreateNew(new DateOnly(2026, 11, 16));
        day.Entries[0] = new ActivityEntry { Type = ActivityType.Custom, CustomActivityName = "CORSI", IsCad = false, Minutes = 480 };
        var before = PrintSlipBuilder.GetFingerprint(day);

        day.Entries[0].WorkCardComment = "Primo soccorso";

        Assert.NotEqual(before, PrintSlipBuilder.GetFingerprint(day));
    }

    [Fact]
    public void Overtime_IsWrittenToLog()
    {
        var day = WorkDay.CreateNew(new DateOnly(2026, 11, 16));
        day.Entries[0].WorkCardNumber = "8000";
        day.Entries[0].Minutes = 540;

        var log = LogFormatter.Format(day, "Dipendente");

        Assert.Contains("Totale: 9 ore", log);
        Assert.Contains("Straordinario: 1 ora", log);
    }
}
