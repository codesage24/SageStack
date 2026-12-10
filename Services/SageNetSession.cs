using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Components.WebAssembly.Http;
using Microsoft.JSInterop;

namespace SageStack.Services;

public sealed class SageNetSession(HttpClient http, IConfiguration configuration, IJSRuntime js)
{
    private const string StorageKey = "SageStack.Auth";
    private SessionTicket ticket;

    public event Action Changed;
    internal void NotifyChanged() => Changed?.Invoke();

    public string AccessToken => IsCurrent(ticket) ? ticket.AccessToken : null;
    public string Account => IsCurrent(ticket) ? ticket.Account : null;
    public DateTimeOffset ExpiresUtc => ticket?.ExpiresUtc ?? DateTimeOffset.MinValue;

    public async Task RestoreAsync()
    {
        var json = await js.InvokeAsync<string>("sessionStorage.getItem", StorageKey);
        if (json is null) return;

        try
        {
            var saved = JsonSerializer.Deserialize(json, SessionJson.Default.SessionTicket);
            if (IsCurrent(saved))
            {
                ticket = saved;
                NotifyChanged();
                return;
            }
        }
        catch (JsonException)
        {
            // Discard an unreadable saved session.
        }

        await SignOutAsync();
    }

    public async Task<string> SignInAsync(string identifier, string password)
    {
        var root = configuration["SageNet:BaseUrl"];
        if (!Uri.TryCreate(root, UriKind.Absolute, out var address) ||
            (address.Scheme != Uri.UriSchemeHttps && !(address.IsLoopback && address.Scheme == Uri.UriSchemeHttp)))
            return "The SageNet sign-in address is unavailable.";

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, "api/auth/login"));
        request.SetBrowserRequestCredentials(BrowserRequestCredentials.Omit);
        var login = new SageNetLogin(identifier.Trim(), password);
        request.Content = JsonContent.Create(login, SessionJson.Default.SageNetLogin);
        using var response = await http.SendAsync(request);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return "Check your email or username and password.";
        if (!response.IsSuccessStatusCode)
            return "SageNet could not sign you in. Please try again.";

        var result = await response.Content.ReadFromJsonAsync(SessionJson.Default.LoginResponse);
        var next = new SessionTicket(login.EmailOrUsername, result?.AccessToken, result?.ExpiresUtc ?? default);
        if (!IsCurrent(next)) return "SageNet returned an invalid session.";

        await js.InvokeVoidAsync("sessionStorage.setItem", StorageKey,
            JsonSerializer.Serialize(next, SessionJson.Default.SessionTicket));
        ticket = next;
        NotifyChanged();
        return null;
    }

    public async Task SignOutAsync()
    {
        await js.InvokeVoidAsync("sessionStorage.removeItem", StorageKey);
        ticket = null;
        NotifyChanged();
    }

    private static bool IsCurrent(SessionTicket value) =>
        value is not null && !string.IsNullOrWhiteSpace(value.AccessToken) && value.ExpiresUtc > DateTimeOffset.UtcNow;
}

internal record SageNetLogin(string EmailOrUsername, string Password);
internal record LoginResponse(string AccessToken, DateTimeOffset ExpiresUtc);
internal record SessionTicket(string Account, string AccessToken, DateTimeOffset ExpiresUtc);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(SageNetLogin))]
[JsonSerializable(typeof(LoginResponse))]
[JsonSerializable(typeof(SessionTicket))]
internal partial class SessionJson : JsonSerializerContext { }
