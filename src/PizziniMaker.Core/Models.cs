namespace PizziniMaker.Core;

public enum ActivityType
{
    Scheda,
    Qu,
    FeriePermesso,
    Malattia,
    Infortunio,
    Custom,
    Viaggio,
    Mandato,
    Preventivo
}

public sealed class CustomActivityDefinition
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public string Icon { get; set; } = "📌";

    /// <summary>L'attività ha il campo descrizione libero (es. nome del corso). Assente nei file 1.4.0 = no.</summary>
    public bool HasDescription { get; set; }
}

public sealed class ActivityEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public ActivityType Type { get; set; } = ActivityType.Scheda;

    public int Minutes { get; set; } = 30;

    public string WorkCardNumber { get; set; } = string.Empty;

    /// <summary>Commento della scheda/mandato/preventivo o descrizione dell'attività personalizzata.</summary>
    public string WorkCardComment { get; set; } = string.Empty;

    public bool IsCad { get; set; } = true;

    public bool IsPaperRecorded { get; set; }

    public string CustomActivityName { get; set; } = string.Empty;

    public string CustomActivityIcon { get; set; } = string.Empty;
}

public sealed class WorkDay
{
    public DateOnly Date { get; set; }

    public List<ActivityEntry> Entries { get; set; } = [];

    public bool IsConfirmed { get; set; }

    public bool AllowNonWorkingDay { get; set; }

    public bool IsTrasferta { get; set; }

    public DateTimeOffset LastModifiedAt { get; set; }

    public DateTimeOffset? ConfirmedAt { get; set; }

    /// <summary>Contatore delle modifiche salvate, base per la futura sincronizzazione con la segreteria.</summary>
    public int Revision { get; set; }

    /// <summary>Quando il foglietto del giorno è stato stampato e consegnato (null = non consegnato).</summary>
    public DateTimeOffset? DeliveredAt { get; set; }

    /// <summary>Impronta del foglietto consegnato: se il contenuto cambia, il giorno va ristampato.</summary>
    public string? DeliveredFingerprint { get; set; }

    public int TotalMinutes => Entries.Sum(entry => entry.Minutes);

    public static WorkDay CreateNew(DateOnly date) => new()
    {
        Date = date,
        Entries = [new ActivityEntry()]
    };
}

public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 4;

    public const string LegacyTrasfertaActivityName = "TRASFERTA";

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Identificativo stabile del dipendente (schema 4), per la futura sincronizzazione.</summary>
    public Guid EmployeeId { get; set; } = Guid.NewGuid();

    public string EmployeeName { get; set; } = string.Empty;

    /// <summary>Tariffa di rimborso chilometrico in centesimi di euro per km (0 = non impostata).</summary>
    public int KmRateCents { get; set; }

    public bool CheckUpdatesAtStartup { get; set; } = true;

    public DateOnly? LastUpdateCheck { get; set; }

    public DateOnly TrackingStartDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    public bool AlwaysOnTop { get; set; }

    public bool LaunchAtStartup { get; set; }

    public List<CustomActivityDefinition> CustomActivities { get; set; } = CreateDefaultCustomActivities();

    /// <summary>Nome dell'attività personalizzata che sblocca il conto degli spritz.</summary>
    public const string SpritzActivityName = "SPRITZ";

    /// <summary>Conto degli spritz sbloccato (una volta creata un'attività SPRITZ resta sbloccato).</summary>
    public bool SpritzUnlocked { get; set; }

    /// <summary>Pulsante spritz e promemoria di fine mese attivi (vale solo se sbloccato).</summary>
    public bool SpritzEnabled { get; set; } = true;

    /// <summary>Ultimo mese (aaaa-MM) per cui è stato mostrato il promemoria degli spritz.</summary>
    public string? LastSpritzReminderMonth { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool ShowSpritz =>SpritzUnlocked && SpritzEnabled;

    /// <summary>Sblocca il conto degli spritz se esiste un'attività SPRITZ. Restituisce true se lo ha sbloccato ora.</summary>
    public bool UnlockSpritzIfNeeded()
    {
        if (SpritzUnlocked || !HasSpritzActivity(CustomActivities ?? []))
        {
            return false;
        }
        SpritzUnlocked = true;
        SpritzEnabled = true;
        return true;
    }

    public static bool HasSpritzActivity(IEnumerable<CustomActivityDefinition> activities) =>
        activities.Any(activity => string.Equals(activity.Name?.Trim(), SpritzActivityName, StringComparison.OrdinalIgnoreCase));

    public static List<CustomActivityDefinition> CreateDefaultCustomActivities() =>
    [
        new() { Name = "FORMAZIONE", Icon = "🎓", HasDescription = true }
    ];
}
