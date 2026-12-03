using System.Globalization;

namespace PizziniMaker.Core;

/// <summary>Conto degli spritz con una persona. Saldo positivo: la persona ti deve offrire N spritz; negativo: li devi offrire tu.</summary>
public sealed class SpritzAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public int Balance { get; set; }
}

/// <summary>Registro degli spritz (file <c>Spritz.json</c>), cumulativo: non si azzera a fine mese.</summary>
public sealed class SpritzLedger
{
    public const int MaxNameLength = 60;

    public int SchemaVersion { get; set; } = 1;

    public List<SpritzAccount> Accounts { get; set; } = [];

    [System.Text.Json.Serialization.JsonIgnore]
    public IEnumerable<SpritzAccount> OpenAccounts => Accounts.Where(account => account.Balance != 0);

    public static string NormalizeName(string? name) => string.Join(' ',
        (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Aggiunge una persona; restituisce null se il nome è vuoto, troppo lungo o già presente.</summary>
    public SpritzAccount? Add(string? name)
    {
        var normalized = NormalizeName(name);
        if (normalized.Length == 0 || normalized.Length > MaxNameLength || Find(normalized) is not null)
        {
            return null;
        }

        var account = new SpritzAccount { Name = normalized };
        Accounts.Add(account);
        return account;
    }

    public SpritzAccount? Find(string name) =>
        Accounts.FirstOrDefault(account => string.Equals(account.Name, NormalizeName(name), StringComparison.CurrentCultureIgnoreCase));

    /// <summary>La persona ti deve uno spritz in più.</summary>
    public bool Increment(Guid id) => Change(id, +1);

    /// <summary>Uno spritz in meno a tuo favore (te l'ha offerto, o ne devi uno tu).</summary>
    public bool Decrement(Guid id) => Change(id, -1);

    public bool Remove(Guid id) => Accounts.RemoveAll(account => account.Id == id) > 0;

    private bool Change(Guid id, int delta)
    {
        var account = Accounts.FirstOrDefault(item => item.Id == id);
        if (account is null)
        {
            return false;
        }
        account.Balance = Math.Clamp(account.Balance + delta, -999, 999);
        return true;
    }

    /// <summary>Corregge un file letto da disco: nomi vuoti, duplicati e identificativi mancanti.</summary>
    public SpritzLedger Normalize()
    {
        Accounts ??= [];
        var seen = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        var normalized = new List<SpritzAccount>();
        foreach (var account in Accounts.Where(account => account is not null))
        {
            account.Name = NormalizeName(account.Name);
            if (account.Name.Length == 0 || !seen.Add(account.Name))
            {
                continue;
            }
            if (account.Id == Guid.Empty)
            {
                account.Id = Guid.NewGuid();
            }
            normalized.Add(account);
        }
        Accounts = normalized;
        return this;
    }

    /// <summary>Testo del saldo per una persona, dal tuo punto di vista.</summary>
    public static string DescribeBalance(int balance) => balance switch
    {
        > 0 => $"Ti deve {balance} spritz",
        < 0 => $"Gli devi {-balance} spritz",
        _ => "Pari"
    };
}

/// <summary>Promemoria di fine mese: nell'ultimo giorno lavorativo, o al primo avvio successivo se è stato saltato.</summary>
public static class SpritzReminder
{
    public static string FormatMonth(int year, int month) => $"{year:0000}-{month:00}";

    public static DateOnly LastWorkdayOfMonth(int year, int month)
    {
        var first = new DateOnly(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        return WorkdayCalendar.EnumerateWorkdays(first, last).LastOrDefault(last);
    }

    /// <summary>Mese (aaaa-MM) per cui mostrare il promemoria oggi, oppure null se non è dovuto.</summary>
    public static string? GetDueMonth(DateOnly today, string? lastReminderMonth)
    {
        var current = FormatMonth(today.Year, today.Month);
        if (today >= LastWorkdayOfMonth(today.Year, today.Month))
        {
            return string.CompareOrdinal(lastReminderMonth, current) >= 0 ? null : current;
        }

        if (lastReminderMonth is null)
        {
            // Primo utilizzo: nessun recupero dei mesi passati.
            return null;
        }

        var previousDate = today.AddMonths(-1);
        var previous = FormatMonth(previousDate.Year, previousDate.Month);
        return string.CompareOrdinal(lastReminderMonth, previous) >= 0 ? null : previous;
    }

    /// <summary>Frasi del promemoria per i conti aperti, ordinate per nome.</summary>
    public static IReadOnlyList<string> FormatMessages(SpritzLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        return ledger.OpenAccounts
            .OrderBy(account => account.Name, StringComparer.Create(CultureInfo.GetCultureInfo("it-IT"), true))
            .Select(account => account.Balance > 0
                ? $"{account.Name} ti deve offrire {account.Balance} spritz"
                : $"Devi offrire {-account.Balance} spritz a {account.Name}")
            .ToArray();
    }

    /// <summary>Testo del fumetto, entro il limite di Windows (circa 255 caratteri).</summary>
    public static string FormatNotification(IReadOnlyList<string> messages, int maxLength = 250)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var lines = new List<string>();
        for (var index = 0; index < messages.Count; index++)
        {
            var remaining = messages.Count - index - 1;
            var candidate = string.Join("\n", lines.Append(messages[index]));
            var suffix = remaining > 0 ? $"\n…e altri {remaining}" : string.Empty;
            if (candidate.Length + suffix.Length > maxLength && lines.Count > 0)
            {
                return string.Join("\n", lines) + $"\n…e altri {messages.Count - index}";
            }
            lines.Add(messages[index]);
        }
        return string.Join("\n", lines);
    }
}
