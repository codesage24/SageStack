using Microsoft.AspNetCore.SignalR.Client;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SageStack.Services;

public record LobbyGame(Guid Id, string Name, int Seats, int Occupied, bool Joined, bool Host, bool Started, string Format = "Commander", string Notes = "", bool IsPublic = false);
public record NewGame(Guid Id, string Name, int Seats, string Format, string Notes, bool IsPublic);
public record SeatedPlayer(string Id, string Name, Guid? DeckId = null, string DeckName = "", bool Ready = false, string AvatarId = null);
public record GameRoom(string Name, int Seats, string Format, bool Started, bool Host, SeatedPlayer[] Players, string Notes, bool IsPublic, int FormatVersion);
public record LobbySettings(string Name, string Format, string Notes, bool IsPublic);
public record PlayerPreparation(string Format, int FormatVersion, Guid? DeckId, string DeckName, bool Ready, string AvatarId = null);
public record SeatChange(int Seats, int Number, string Occupant);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(LobbyGame[]))]
[JsonSerializable(typeof(NewGame))]
[JsonSerializable(typeof(GameRoom))]
[JsonSerializable(typeof(LobbySettings))]
[JsonSerializable(typeof(PlayerPreparation))]
[JsonSerializable(typeof(SeatChange))]
[JsonSerializable(typeof(PlayerDeck))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(MtgCard[]))]
[JsonSerializable(typeof(CardSearch))]
[JsonSerializable(typeof(CardResults))]
[JsonSerializable(typeof(ContentFolder))]
internal partial class TableJson : JsonSerializerContext { }

public sealed class SageStackApi(HttpClient http, IConfiguration config, SageNetSession session)
{
    private Uri ServerAddress()
    {
        var root = new Uri(config["SageNet:BaseUrl"], UriKind.Absolute);
        
        if (root.Scheme != "https" && !(root.IsLoopback && root.Scheme == "http"))
        {
            throw new HttpRequestException("Invalid SageNet address.");
        }

        return root;
    }

    public HubConnection GameConnection(Guid id) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(ServerAddress(), $"hubs/sagestack?gameId={id:D}"), options => options.AccessTokenProvider = () => Task.FromResult(session.AccessToken))
            .WithAutomaticReconnect()
            .Build();

    public Task<TableArt[]> Playmats() => LoadTableArt("1NqufnWR2PxQxAEaZ7OdHy-Azm2MMqPvn");

    public Task<TableArt[]> CardBacks() => LoadTableArt("1EOnPzp6qudGKmZOKK01CjHrUyPZsQ3xB");

    public Task<TableArt[]> Avatars() => LoadTableArt("1K3afd1PFhOrBBa5_Zd9214TmKwXYnXGq");

    private async Task<TableArt[]> LoadTableArt(string folderId)
    {
        var server = ServerAddress();
        var folder = await http.GetFromJsonAsync(new Uri(server, $"api/content/folders/{folderId}"), TableJson.Default.ContentFolder)
            ?? throw new JsonException("Missing content folder.");
        return folder.Images().DistinctBy(file => file.Id)
            .Select(file => new TableArt(file.Id, Path.GetFileNameWithoutExtension(file.Name),
                new Uri(server, $"api/content/images/{Uri.EscapeDataString(file.Id)}").AbsoluteUri))
            .ToArray();
    }

    public async Task<string> DeckImage(string cards, CancellationToken cancellationToken)
    {
        var names = DeckCard.Parse(cards).Select(c => c.Name).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var batch in names.Chunk(75))
        {
            var matches = await CardCollection(batch, cancellationToken);
            var image = matches?.FirstOrDefault(card => Uri.TryCreate(card?.FrontImage, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps);

            if (image is not null)
            {
                return image.FrontImage;
            }
        }

        return null;
    }

    public async Task<MtgCard[]> CardCollection(string[] names, CancellationToken token = default)
    {
        using var response = await http.PostAsJsonAsync(new Uri(ServerAddress(), "api/mtg/cards/collection"), names, TableJson.Default.StringArray, token);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync(TableJson.Default.MtgCardArray, token) ?? [];
    }

    public async Task<MtgCard[]> SearchCards(string name)
    {
        using var response = await http.PostAsJsonAsync(new Uri(ServerAddress(), "api/mtg/cards/search"), new CardSearch(name), TableJson.Default.CardSearch);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync(TableJson.Default.CardResults))?.Content ?? [];
    }

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, HttpContent content = null)
    {
        var token = session.AccessToken ?? throw new HttpRequestException("Sign in to continue.", null, System.Net.HttpStatusCode.Unauthorized);
        using var request = new HttpRequestMessage(method, new Uri(ServerAddress(), "api/sagestack/" + path)) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        var response = await http.SendAsync(request);

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        var status = response.StatusCode;
        response.Dispose();

        throw new HttpRequestException($"SageNet returned HTTP {(int)status}.", null, status);
    }

    public async Task<LobbyGame[]> Games()
    {
        using var response = await Send(HttpMethod.Get, "games");
        
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
        {
            return [];
        }

        var mediaType = response.Content.Headers.ContentType?.MediaType;

        if (string.Equals(mediaType, "text/html", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("The SageNet games endpoint returned a web page. Check that the configured SageNet server is running the SageStack API.");
        }

        try
        {
            return await response.Content.ReadFromJsonAsync(TableJson.Default.LobbyGameArray) ?? throw new JsonException("Missing games list.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"The SageNet games endpoint returned invalid game-list data at {ex.Path ?? "$"}.", ex);
        }
    }

    public async Task CreateGame(NewGame game)
    {
        using var response = await Send(HttpMethod.Post, "games/host", JsonContent.Create(game, TableJson.Default.NewGame));
    }

    public async Task<GameRoom> Room(Guid id)
    {
        using var response = await Send(HttpMethod.Post, $"games/{id}/room");

        return await response.Content.ReadFromJsonAsync(TableJson.Default.GameRoom) ?? throw new JsonException("Missing lobby state.");
    }

    public async Task ChangeSeat(Guid id, SeatChange change)
    {
        using var response = await Send(HttpMethod.Post, $"games/{id}/seats", JsonContent.Create(change, TableJson.Default.SeatChange));
    }

    public async Task Leave(Guid id)
    {
        using var response = await Send(HttpMethod.Post, $"games/{id}/leave");
    }

    public async Task Join(Guid id)
    { 
        using var response = await Send(HttpMethod.Post, $"games/{id}/join"); 
    }

    public async Task Configure(Guid id, LobbySettings settings)
    {
        using var response = await Send(HttpMethod.Post, $"games/{id}/settings", JsonContent.Create(settings, TableJson.Default.LobbySettings));
    }

    public async Task Prepare(Guid id, PlayerPreparation preparation)
    {
        using var response = await Send(HttpMethod.Post, $"games/{id}/preparation", JsonContent.Create(preparation, TableJson.Default.PlayerPreparation));
    }
    public async Task Start(Guid id) 
    { 
        using var response = await Send(HttpMethod.Post, $"games/{id}/start");
    }
}
