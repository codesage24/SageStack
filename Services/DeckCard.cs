using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SageStack.Services;

public record MtgCard(string Name, string Type, string FrontImage, [property: JsonPropertyName("uri")] string ScryfallUri = null,
    Dictionary<string, string> Legalities = null, string[] ColorIdentity = null, string OracleText = null,
    [property: JsonPropertyName("game_changer")] bool GameChanger = false);
internal record CardSearch(string Name);
internal record CardResults(MtgCard[] Content);

public record DeckCard(string Name, int Quantity, string Type = null, string FrontImage = null, bool Commander = false, string ScryfallUri = null)
{
    [JsonIgnore]
    public string ScryfallLink
    {
        get
        {
            if (Uri.TryCreate(ScryfallUri, UriKind.Absolute, out var uri) &&
                uri.Scheme == Uri.UriSchemeHttps && uri.Host == "scryfall.com")
            {
                return uri.AbsoluteUri;
            }
            var exactName = "!\"" + Name.Replace("\"", "\\\"") + "\"";
            return "https://scryfall.com/search?q=" + Uri.EscapeDataString(exactName);
        }
    }

    private static readonly string[] CategoryPriority =
        ["Creature", "Land", "Artifact", "Enchantment", "Battle", "Planeswalker", "Instant", "Sorcery"];

    private static readonly string[] OtherTypes =
        ["Conspiracy", "Dungeon", "Kindred", "Tribal", "Phenomenon", "Plane", "Scheme", "Vanguard"];

    [JsonIgnore]
    public string Category
    {
        get
        {
            if (Commander)
            {
                return "Commander";
            }
            var frontTypes = (Type ?? "").Split(["//", "—", "–", "-"], 2, StringSplitOptions.None)[0]
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool HasType(string type) => frontTypes.Contains(type, StringComparer.OrdinalIgnoreCase);
            return CategoryPriority.FirstOrDefault(HasType) ?? OtherTypes.FirstOrDefault(HasType) ?? "Other";
        }
    }

    public static IEnumerable<DeckCard> Parse(string list)
    {
        foreach (var line in (list ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith('#') || line.StartsWith("//") || line.EndsWith(':') ||
                line is "Deck" or "Sideboard" or "Commander" or "Companion")
            {
                continue;
            }
            var match = Regex.Match(line, @"^(?:(\d+)[xX]?\s+)?(.+?)(?:\s+\([A-Za-z0-9]+\)\s+\S+.*)?$");
            if (!match.Success)
            {
                continue;
            }
            int quantity = 1;
            if (match.Groups[1].Success && (!int.TryParse(match.Groups[1].Value, out quantity) || quantity < 1))
            {
                throw new DeckStorageException($"Invalid quantity on line “{line}”.");
            }
            yield return new(match.Groups[2].Value.Trim(), quantity);
        }
    }

    public static void Merge(List<DeckCard> cards, DeckCard added)
    {
        int index = cards.FindIndex(c => c.Commander == added.Commander &&
            string.Equals(c.Name, added.Name, StringComparison.OrdinalIgnoreCase));
        if (index < 0) { cards.Add(added); return; }
        var previous = cards[index];
        if ((long)previous.Quantity + added.Quantity > int.MaxValue)
        {
            throw new DeckStorageException($"Too many copies of {added.Name}.");
        }
        cards[index] = previous with { Quantity = previous.Quantity + added.Quantity,
            Type = added.Type ?? previous.Type, FrontImage = added.FrontImage ?? previous.FrontImage,
            ScryfallUri = added.ScryfallUri ?? previous.ScryfallUri };
    }
}
