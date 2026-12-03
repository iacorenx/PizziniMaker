using System.IO.Compression;
using PizziniMaker.Core;

namespace PizziniMaker.Tests;

public sealed class SpritzTests : IDisposable
{
    private readonly string _base = Path.Combine(Path.GetTempPath(), "PizziniMakerSpritzTests", Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData("SPRITZ", true)]
    [InlineData("Spritz", true)]
    [InlineData("  spritz ", true)]
    [InlineData("SPRITZONE", false)]
    [InlineData("APERITIVO", false)]
    public void SpritzActivity_IsRecognizedIgnoringCase(string name, bool expected)
    {
        var activities = new[] { new CustomActivityDefinition { Name = "FORMAZIONE" }, new CustomActivityDefinition { Name = name } };

        Assert.Equal(expected, AppSettings.HasSpritzActivity(activities));
    }

    [Fact]
    public void Unlock_HappensOnlyWithSpritzActivityAndStaysAfterRemoval()
    {
        var settings = new AppSettings();
        Assert.False(settings.UnlockSpritzIfNeeded());
        Assert.False(settings.ShowSpritz);

        settings.CustomActivities.Add(new CustomActivityDefinition { Name = "Spritz" });
        Assert.True(settings.UnlockSpritzIfNeeded());
        Assert.True(settings.ShowSpritz);

        settings.CustomActivities.RemoveAll(activity => activity.Name == "Spritz");
        settings.SpritzEnabled = false;
        Assert.False(settings.UnlockSpritzIfNeeded());
        Assert.True(settings.SpritzUnlocked);
        Assert.False(settings.ShowSpritz);
    }

    [Fact]
    public void Ledger_RejectsEmptyAndDuplicateNamesAndTracksBalances()
    {
        var ledger = new SpritzLedger();
        var mario = ledger.Add("  Mario   Rossi ");
        Assert.NotNull(mario);
        Assert.Equal("Mario Rossi", mario.Name);
        Assert.Null(ledger.Add("mario rossi"));
        Assert.Null(ledger.Add("   "));
        var anna = ledger.Add("Anna")!;

        ledger.Increment(mario.Id);
        ledger.Increment(mario.Id);
        ledger.Decrement(anna.Id);

        Assert.Equal(2, mario.Balance);
        Assert.Equal(-1, anna.Balance);
        Assert.Equal(2, ledger.OpenAccounts.Count());

        ledger.Increment(anna.Id);
        Assert.Equal([mario.Id], ledger.OpenAccounts.Select(account => account.Id));
        Assert.True(ledger.Remove(anna.Id));
        Assert.Single(ledger.Accounts);
    }

    [Fact]
    public void Messages_DescribeWhoOwesWhom()
    {
        var ledger = new SpritzLedger();
        var tizio = ledger.Add("Tizio")!;
        var caio = ledger.Add("Caio")!;
        ledger.Add("Sempronio");
        tizio.Balance = 3;
        caio.Balance = -1;

        var messages = SpritzReminder.FormatMessages(ledger);

        Assert.Equal(["Devi offrire 1 spritz a Caio", "Tizio ti deve offrire 3 spritz"], messages);
        Assert.Equal("Ti deve 3 spritz", SpritzLedger.DescribeBalance(3));
        Assert.Equal("Gli devi 1 spritz", SpritzLedger.DescribeBalance(-1));
        Assert.Equal("Pari", SpritzLedger.DescribeBalance(0));
    }

    [Fact]
    public void Notification_IsTruncatedWithCount()
    {
        var messages = Enumerable.Range(1, 20).Select(index => $"Collega numero {index} ti deve offrire 2 spritz").ToArray();

        var text = SpritzReminder.FormatNotification(messages);

        Assert.True(text.Length <= 255, text);
        Assert.StartsWith(messages[0], text);
        Assert.Matches(@"…e altri \d+$", text);
    }

    [Theory]
    [InlineData(2026, 1, 2026, 1, 30)]   // 31/01 è sabato
    [InlineData(2026, 5, 2026, 5, 29)]   // 31/05 è domenica
    [InlineData(2026, 11, 2026, 11, 30)]
    [InlineData(2026, 12, 2026, 12, 31)]
    public void LastWorkday_SkipsWeekends(int year, int month, int expectedYear, int expectedMonth, int expectedDay)
    {
        Assert.Equal(new DateOnly(expectedYear, expectedMonth, expectedDay), SpritzReminder.LastWorkdayOfMonth(year, month));
    }

    [Fact]
    public void DueMonth_FollowsLastWorkdayAndCatchesUpOnce()
    {
        // Prima dell'ultimo giorno lavorativo: niente.
        Assert.Null(SpritzReminder.GetDueMonth(new DateOnly(2026, 1, 29), "2025-12"));
        // Ultimo giorno lavorativo e weekend successivo: mese corrente, una sola volta.
        Assert.Equal("2026-01", SpritzReminder.GetDueMonth(new DateOnly(2026, 1, 30), "2025-12"));
        Assert.Equal("2026-01", SpritzReminder.GetDueMonth(new DateOnly(2026, 1, 31), "2025-12"));
        Assert.Null(SpritzReminder.GetDueMonth(new DateOnly(2026, 1, 31), "2026-01"));
        // Ultimo giorno saltato: recupero al primo avvio del mese dopo.
        Assert.Equal("2026-01", SpritzReminder.GetDueMonth(new DateOnly(2026, 2, 3), "2025-12"));
        Assert.Null(SpritzReminder.GetDueMonth(new DateOnly(2026, 2, 3), "2026-01"));
        // Primo utilizzo: nessun recupero dei mesi passati, ma il mese corrente sì.
        Assert.Null(SpritzReminder.GetDueMonth(new DateOnly(2026, 2, 3), null));
        Assert.Equal("2026-02", SpritzReminder.GetDueMonth(new DateOnly(2026, 2, 27), null));
    }

    [Fact]
    public void Store_RoundTripsLedgerAndMissingFileIsEmpty()
    {
        var store = new PizziniStore(Path.Combine(_base, "App"));
        Assert.Empty(store.LoadSpritz().Accounts);

        var ledger = new SpritzLedger();
        ledger.Add("Tizio")!.Balance = -2;
        store.SaveSpritz(ledger);

        var loaded = store.LoadSpritz();
        Assert.Equal("Tizio", Assert.Single(loaded.Accounts).Name);
        Assert.Equal(-2, loaded.Accounts[0].Balance);
        Assert.DoesNotContain("openAccounts", File.ReadAllText(store.SpritzFilePath));
    }

    [Fact]
    public void OldSettingsFile_IsNotUnlocked()
    {
        var store = new PizziniStore(Path.Combine(_base, "Vecchia"));
        File.WriteAllText(store.SettingsFilePath, """{ "schemaVersion": 4, "employeeName": "Prova", "customActivities": [] }""");

        var settings = store.LoadSettings();

        Assert.False(settings.SpritzUnlocked);
        Assert.True(settings.SpritzEnabled);
        Assert.Null(settings.LastSpritzReminderMonth);
        Assert.DoesNotContain("showSpritz", File.ReadAllText(store.SettingsFilePath));
    }

    [Fact]
    public void SpritzFile_IsProtectedFromUpdatesAndIncludedInBackup()
    {
        Assert.Contains("Spritz.json", UpdateInstaller.ProtectedNames);
        var store = new PizziniStore(Path.Combine(_base, "Backup"));
        var ledger = new SpritzLedger();
        ledger.Add("Tizio");
        store.SaveSpritz(ledger);

        var zipPath = DataBackup.Create(store, "Test");

        using var archive = ZipFile.OpenRead(zipPath);
        Assert.Contains(archive.Entries, entry => entry.FullName == "Spritz.json");
    }

    [Fact]
    public void Import_BringsLedgerAndUnlockOnlyWhenTargetHasNone()
    {
        var source = new PizziniStore(Path.Combine(_base, "Vecchia", "PizziniMaker"));
        var target = new PizziniStore(Path.Combine(_base, "Nuova", "PizziniMaker"));
        var sourceSettings = new AppSettings { EmployeeName = "Prova", SpritzUnlocked = true, SpritzEnabled = false };
        source.SaveSettings(sourceSettings);
        var ledger = new SpritzLedger();
        ledger.Add("Tizio")!.Balance = 4;
        source.SaveSpritz(ledger);

        var current = new AppSettings();
        var preview = LegacyImportService.Analyze(source.RootDirectory, target, current);
        LegacyImportService.Execute(preview, target, current, new ImportOptions(true, true));

        Assert.True(current.SpritzUnlocked);
        Assert.False(current.SpritzEnabled);
        Assert.Equal(4, Assert.Single(target.LoadSpritz().Accounts).Balance);

        // Un secondo registro nella sorgente non sovrascrive quello attuale.
        ledger.Accounts[0].Balance = 9;
        source.SaveSpritz(ledger);
        LegacyImportService.Execute(LegacyImportService.Analyze(source.RootDirectory, target, current), target, current,
            new ImportOptions(true, false));
        Assert.Equal(4, target.LoadSpritz().Accounts[0].Balance);
    }

    public void Dispose()
    {
        if (Directory.Exists(_base))
        {
            Directory.Delete(_base, recursive: true);
        }
    }
}
