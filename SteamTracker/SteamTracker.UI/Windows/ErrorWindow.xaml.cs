using System.ComponentModel;
using System.Diagnostics;
using System.Windows;

namespace SteamTracker.UI.Windows;

/// <summary>Єдине вікно помилки застосунку. Подробиці (виняток, стек) пише в лог той, хто його показує.</summary>
public partial class ErrorWindow : Window
{
    public const string LogHint = @"Подробиці — у журналі: %LocalAppData%\SteamTracker\logs";

    private static bool _isOpen;

    private readonly string? _helpUrl;

    private ErrorWindow(string title, string message, string? helpUrl)
    {
        InitializeComponent();
        TitleText.Text = title;
        MessageText.Text = message;
        _helpUrl = helpUrl;
        HelpButton.Visibility = helpUrl is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Показує помилку й чекає, поки вікно закриють. Викликати з UI-потоку.</summary>
    /// <param name="helpUrl">Посилання для кнопки «Відкрити інструкцію»; null — кнопки немає.</param>
    public static void Show(string title, string message, string? helpUrl = null)
    {
        // Помилка, що повторюється (напр. за таймером), не повинна завалити екран однаковими вікнами
        if (_isOpen)
        {
            return;
        }

        _isOpen = true;
        try
        {
            var owner = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
            var window = new ErrorWindow(title, message, helpUrl);
            if (owner is not null)
            {
                window.Owner = owner;
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }

            window.ShowDialog();
        }
        finally
        {
            _isOpen = false;
        }
    }

    private void HelpButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(_helpUrl!) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // Немає браузера за замовчуванням: показуємо адресу, щоб її можна було відкрити вручну
            MessageText.Text = _helpUrl;
        }
    }
}
