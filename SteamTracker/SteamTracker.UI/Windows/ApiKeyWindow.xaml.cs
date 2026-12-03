using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Windows;
using SteamTracker.Domain.Abstractions;
using SteamTracker.Domain.Exceptions;

namespace SteamTracker.UI.Windows;

/// <summary>
/// Вікно першого запуску: користувач вводить ключ Steam API (його одразу перевіряє Steam) або обирає демо-режим.
/// ShowDialog() == true — вибір зроблено, інакше вікно просто закрили.
/// </summary>
public partial class ApiKeyWindow : Window
{
    private const string GetKeyUrl = "https://steamcommunity.com/dev/apikey";

    // Публічний профіль, яким перевіряємо, чи Steam приймає ключ
    private const string ProbeSteamId = "76561197960287930";

    private const int KeyLength = 32;

    private readonly Func<string, ISteamApiClient> _createClient;
    private readonly CancellationTokenSource _closed = new();

    public ApiKeyWindow(Func<string, ISteamApiClient> createClient)
    {
        InitializeComponent();
        _createClient = createClient;
    }

    /// <summary>Перевірений ключ; null — обрано демо-режим.</summary>
    public string? ApiKey { get; private set; }

    protected override void OnClosed(EventArgs e)
    {
        _closed.Cancel();
        base.OnClosed(e);
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var key = KeyBox.Password.Trim();
        if (key.Length != KeyLength || !key.All(char.IsAsciiHexDigit))
        {
            ShowMessage($"Це не схоже на ключ: він має {KeyLength} символи, лише цифри й літери A–F.");
            return;
        }

        IsEnabled = false;
        SaveButton.Content = "Перевіряємо…";
        string? error = null;
        try
        {
            await _createClient(key).GetPlayerSummaryAsync(ProbeSteamId, _closed.Token);
        }
        catch (SteamApiException ex) when (ex.InnerException is HttpRequestException
        {
            StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
        })
        {
            error = "Steam не прийняв цей ключ. Перевір, чи скопійовано його повністю.";
        }
        catch (Exception)
        {
            error = "Не вдалося перевірити ключ: немає інтернету або Steam не відповідає. Спробуй ще раз.";
        }

        // Вікно закрили, поки йшла перевірка
        if (_closed.IsCancellationRequested)
        {
            return;
        }

        IsEnabled = true;
        SaveButton.Content = "Зберегти";
        if (error is not null)
        {
            ShowMessage(error);
            return;
        }

        ApiKey = key;
        DialogResult = true;
    }

    private void DemoButton_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void GetKeyButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(GetKeyUrl) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            ShowMessage($"Не вдалося відкрити браузер. Адреса сторінки: {GetKeyUrl}");
        }
    }

    private void KeyBox_PasswordChanged(object sender, RoutedEventArgs e) =>
        MessageText.Visibility = Visibility.Collapsed;

    private void ShowMessage(string text)
    {
        MessageText.Text = text;
        MessageText.Visibility = Visibility.Visible;
    }
}
