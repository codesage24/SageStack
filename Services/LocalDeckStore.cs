using Microsoft.JSInterop;

using System.Text.Json;

namespace SageStack.Services;

public record PlayerDeck(Guid Id, string Name, string Cards, int Revision, string Format = "Standard", DeckCard[] Entries = null);

public sealed class LocalDeckStore(IJSRuntime js, SageNetSession session)
{
    private string Owner() => session.AccountId ?? throw new DeckStorageException("Sign in again to access your decks.");

    public async Task<PlayerDeck[]> List()
    {
        try
        {
            var rows = await js.InvokeAsync<string[]>("sageDecks.list", Owner());

            return [.. rows.Select(row => JsonSerializer.Deserialize(row, TableJson.Default.PlayerDeck) ?? throw new DeckStorageException("A saved deck could not be read."))
                .Select(deck => deck.Format is null or "Free" ? deck with { Format = "Standard" } : deck)
                .OrderBy(deck => deck.Name, StringComparer.OrdinalIgnoreCase).ThenBy(deck => deck.Id)];
        }
        catch (JsonException)
        {
            throw new DeckStorageException("A saved deck could not be read from this browser.");
        }
    }

    public async Task<PlayerDeck> Save(PlayerDeck deck)
    {
        if (string.IsNullOrWhiteSpace(deck.Name))
        {
            throw new DeckStorageException("Enter a deck name.");
        }

        var saved = deck with { Revision = deck.Revision + 1 };
        var json = JsonSerializer.Serialize(saved, TableJson.Default.PlayerDeck);
        await Change(deck, json);
        return saved;
    }

    public Task Delete(PlayerDeck deck) => Change(deck, null);

    private async Task Change(PlayerDeck deck, string json)
    {
        try
        {
            if (!await js.InvokeAsync<bool>("sageDecks.change", Owner(), deck.Id.ToString(), deck.Revision, json))
            {
                throw new DeckStorageException("This deck changed in another tab. Cancel any edits and refresh to see the latest version.");
            }
        }
        catch (Exception)
        {
            throw;
        }
    }
}

public sealed class DeckStorageException(string message) : Exception(message);
