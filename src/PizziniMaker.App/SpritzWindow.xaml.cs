using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using PizziniMaker.Core;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using MessageBox = System.Windows.MessageBox;

namespace PizziniMaker.App;

/// <summary>Conto degli spritz: ogni modifica viene salvata subito in <c>Spritz.json</c>.</summary>
public partial class SpritzWindow : Window
{
    private static readonly Brush OwedToYouBackground = Freeze(new SolidColorBrush(Color.FromRgb(0xE3, 0xF2, 0xE5)));
    private static readonly Brush OwedToYouForeground = Freeze(new SolidColorBrush(Color.FromRgb(0x25, 0x6B, 0x3A)));
    private static readonly Brush YouOweBackground = Freeze(new SolidColorBrush(Color.FromRgb(0xFD, 0xE8, 0xD7)));
    private static readonly Brush YouOweForeground = Freeze(new SolidColorBrush(Color.FromRgb(0xB5, 0x42, 0x0E)));
    private static readonly Brush EvenBackground = Freeze(new SolidColorBrush(Color.FromRgb(0xF1, 0xEE, 0xE8)));
    private static readonly Brush EvenForeground = Freeze(new SolidColorBrush(Color.FromRgb(0x8A, 0x82, 0x74)));

    private readonly PizziniStore _store;
    private SpritzLedger _ledger;

    public SpritzWindow(PizziniStore store)
    {
        _store = store;
        InitializeComponent();
        try
        {
            _ledger = store.LoadSpritz();
        }
        catch (InvalidDataException exception)
        {
            MessageBox.Show($"Conto degli spritz non leggibile: {exception.Message}\nSi riparte da un conto vuoto; il file danneggiato verrà sostituito solo alla prima modifica.",
                "Conto degli spritz", MessageBoxButton.OK, MessageBoxImage.Warning);
            _ledger = new SpritzLedger();
        }
        Refresh();
        Loaded += (_, _) => NameTextBox.Focus();
    }

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    private void NameTextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AddPerson();
            e.Handled = true;
        }
    }

    private void Add_Click(object sender, RoutedEventArgs e) => AddPerson();

    private void AddPerson()
    {
        var name = SpritzLedger.NormalizeName(NameTextBox.Text);
        if (name.Length == 0)
        {
            NameTextBox.Focus();
            return;
        }
        if (_ledger.Find(name) is not null)
        {
            MessageBox.Show(this, $"{name} è già nell'elenco.", "Conto degli spritz",
                MessageBoxButton.OK, MessageBoxImage.Information);
            NameTextBox.SelectAll();
            NameTextBox.Focus();
            return;
        }
        if (_ledger.Add(name) is null)
        {
            return;
        }

        NameTextBox.Clear();
        NameTextBox.Focus();
        Save();
    }

    private void Increment_Click(object sender, RoutedEventArgs e)
    {
        if (GetId(sender) is Guid id && _ledger.Increment(id))
        {
            Save();
        }
    }

    private void Decrement_Click(object sender, RoutedEventArgs e)
    {
        if (GetId(sender) is Guid id && _ledger.Decrement(id))
        {
            Save();
        }
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (GetId(sender) is not Guid id || _ledger.Accounts.FirstOrDefault(account => account.Id == id) is not { } account)
        {
            return;
        }

        if (account.Balance != 0 && MessageBox.Show(this,
                $"{account.Name}: {SpritzLedger.DescribeBalance(account.Balance).ToLowerInvariant()}.\nEliminarlo comunque dal conto?",
                "Conto degli spritz", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        _ledger.Remove(id);
        Save();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private static Guid? GetId(object sender) =>
        sender is FrameworkElement { Tag: Guid id } ? id : null;

    private void Save()
    {
        try
        {
            _store.SaveSpritz(_ledger);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Impossibile salvare il conto degli spritz: {exception.Message}", "Conto degli spritz",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        Refresh();
    }

    private void Refresh()
    {
        AccountsList.ItemsSource = _ledger.Accounts
            .OrderBy(account => account.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(account => new
            {
                account.Id,
                account.Name,
                BalanceText = account.Balance switch
                {
                    > 0 => $"Ti deve {account.Balance} 🍹",
                    < 0 => $"Gli devi {-account.Balance} 🍹",
                    _ => "Pari"
                },
                Background = account.Balance switch { > 0 => OwedToYouBackground, < 0 => YouOweBackground, _ => EvenBackground },
                Foreground = account.Balance switch { > 0 => OwedToYouForeground, < 0 => YouOweForeground, _ => EvenForeground }
            })
            .ToArray();
        EmptyText.Visibility = _ledger.Accounts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var messages = SpritzReminder.FormatMessages(_ledger);
        SummaryText.Text = messages.Count == 0
            ? (_ledger.Accounts.Count == 0 ? string.Empty : "Tutti pari: nessuno spritz in sospeso. Salute!")
            : string.Join("\n", messages);
    }
}
