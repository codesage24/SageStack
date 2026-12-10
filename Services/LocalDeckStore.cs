using System.Buffers.Text;
using System.Text.Json;
using Microsoft.JSInterop;

namespace SageStack.Services;

public record PlayerDeck(Guid Id, string Name, string Cards, int Revision);

public sealed class LocalDeckStore(IJSRuntime js, SageNetSession session)
{
    private string Owner()
    {
        var parts = session.AccessToken?.Split('.');
        if (parts?.Length == 3)
        {
            try
            {
                using var payload = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]));
                if (payload.RootElement.TryGetProperty("sub", out var subject) &&
                    subject.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(subject.GetString()))
                    return subject.GetString();
            }
            catch (FormatException) { }
            catch (JsonException) { }
        }

        throw new DeckStorageException("Sign in again to access your decks.");
    }

    public async Task<PlayerDeck[]> List()
    {
        var rows = await js.InvokeAsync<string[]>("sageDecks.list", Owner());
        try
        {
            return rows.Select(row => JsonSerializer.Deserialize(row, TableJson.Default.PlayerDeck)
                ?? throw new DeckStorageException("A saved deck could not be read."))
            .OrderBy(deck => deck.Name, StringComparer.OrdinalIgnoreCase).ThenBy(deck => deck.Id).ToArray();
        }
        catch (JsonException)
        {
            throw new DeckStorageException("A saved deck could not be read from this browser.");
        }
    }

    public async Task Save(PlayerDeck deck)
    {
        if (string.IsNullOrWhiteSpace(deck.Name)) throw new DeckStorageException("Enter a deck name.");
        var json = JsonSerializer.Serialize(deck with { Revision = deck.Revision + 1 }, TableJson.Default.PlayerDeck);
        await Change(deck, json);
    }

    public Task Delete(PlayerDeck deck) => Change(deck, null);

    private async Task Change(PlayerDeck deck, string json)
    {
        if (!await js.InvokeAsync<bool>("sageDecks.change", Owner(), deck.Id.ToString(), deck.Revision, json))
            throw new DeckStorageException("This deck changed in another tab. Cancel any edits and refresh to see the latest version.");
    }
}

public sealed class DeckStorageException(string message) : Exception(message);
