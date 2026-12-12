namespace SageStack.Services;

public sealed record Playmat(string Id, string Name, string Image)
{
    public static Playmat Find(Playmat[] designs, string id) =>
        Array.Find(designs, mat => mat.Id == id) ??
        Array.Find(designs, mat => string.Equals(mat.Name.Replace(' ', '-'), id, StringComparison.OrdinalIgnoreCase));
    public static string StorageKey(string account) => $"SageStack.Playmat/{Uri.EscapeDataString(account)}";
}

internal record ContentImage(string Id, string Name, int Type);
internal record PlaymatFolder(ContentImage[] Files, PlaymatFolder[] Folders)
{
    public IEnumerable<ContentImage> Images() =>
        Files.Where(file => file.Type == 1 || (file.Type == 0 && Path.GetExtension(file.Name)?.ToLowerInvariant()
            is ".jpg" or ".jpeg" or ".png" or ".webp" or ".avif" or ".gif" or ".svg"))
            .Concat(Folders.SelectMany(folder => folder.Images()));
}
