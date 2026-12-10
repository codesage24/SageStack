using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SageStack.Services;

public record LobbyGame(Guid Id, string Name, int Seats, int Occupied, bool Joined, bool Host, bool Started);
public record NewGame(Guid Id, string Name, int Seats);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(LobbyGame[]))]
[JsonSerializable(typeof(NewGame))]
[JsonSerializable(typeof(PlayerDeck))]
internal partial class TableJson : JsonSerializerContext { }

public sealed class SageStackApi(HttpClient http, IConfiguration config, SageNetSession session)
{
    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, HttpContent content = null)
    {
        var token = session.AccessToken ?? throw new HttpRequestException("Sign in to continue.", null, System.Net.HttpStatusCode.Unauthorized);
        var root = new Uri(config["SageNet:BaseUrl"], UriKind.Absolute);
        if (root.Scheme != "https" && !(root.IsLoopback && root.Scheme == "http"))
            throw new HttpRequestException("Invalid SageNet address.");
        using var request = new HttpRequestMessage(method, new Uri(root, "api/sagestack/" + path)) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var response = await http.SendAsync(request);
        if (response.IsSuccessStatusCode) return response;
        var status = response.StatusCode;
        response.Dispose();
        throw new HttpRequestException($"SageNet returned HTTP {(int)status}.", null, status);
    }

    public async Task<LobbyGame[]> Games()
    {
        using var response = await Send(HttpMethod.Get, "games");
        return await response.Content.ReadFromJsonAsync(TableJson.Default.LobbyGameArray) ?? [];
    }

    public async Task CreateGame(NewGame game)
    {
        using var response = await Send(HttpMethod.Post, "games", JsonContent.Create(game, TableJson.Default.NewGame));
    }

    public async Task Join(Guid id) { using var response = await Send(HttpMethod.Post, $"games/{id}/join"); }
    public async Task Start(Guid id) { using var response = await Send(HttpMethod.Post, $"games/{id}/start"); }

}
