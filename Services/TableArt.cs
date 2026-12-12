namespace SageStack.Services;

public enum TableArtKind { Playmat, CardBack, Avatar }

public sealed record TableArt(string Id, string Name, string Image)
{
    public bool IsDefaultPlaymat => string.Equals(Name, "Midnight indigo SageStack playmat", StringComparison.OrdinalIgnoreCase);
    public bool IsDefaultCardBack => Id == "1JDxv3JXM_enBWAT3XUSCgAKtCHQsJVjY";

    public static TableArt SelectedCardBack(TableArt[] designs, string id) =>
        Find(designs, id) ?? Array.Find(designs, design => design.IsDefaultCardBack);

    public static TableArt SelectedPlaymat(TableArt[] designs, string id) =>
        Find(designs, id) ?? Array.Find(designs, design => design.IsDefaultPlaymat);

    public static TableArt Find(TableArt[] designs, string id) =>
        Array.Find(designs, mat => mat.Id == id) ??
        Array.Find(designs, mat => string.Equals(mat.Name.Replace(' ', '-'), id, StringComparison.OrdinalIgnoreCase));
    public static string StorageKey(string account, TableArtKind kind = TableArtKind.Playmat) => $"SageStack.{kind}/{Uri.EscapeDataString(account)}";
}

internal record ContentImage(string Id, string Name, int Type);
internal record ContentFolder(ContentImage[] Files, ContentFolder[] Folders)
{
    public IEnumerable<ContentImage> Images() =>
        Files.Where(file => file.Type == 1 || (file.Type == 0 && Path.GetExtension(file.Name)?.ToLowerInvariant()
            is ".jpg" or ".jpeg" or ".png" or ".webp" or ".avif" or ".gif" or ".svg"))
            .Concat(Folders.SelectMany(folder => folder.Images()));
}
