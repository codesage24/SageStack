using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace SageStack.Services;

internal static class TableScenarios
{
    public static bool Enabled(IWebAssemblyHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment("Test") || environment.IsEnvironment("Testing");

    public static SeatedPlayer[] Players(int count) => count switch
    {
        2 => [LocalPlayer, new("preview-mara", "Mara", DeckName: "Tidecaller", Ready: true, AvatarId: "1pD-RkXKfVh04-ZuHXAux2KS4S5TyKsMd")],
        4 => [LocalPlayer, new("preview-mara", "Mara", DeckName: "Tidecaller", Ready: true, AvatarId: "1pD-RkXKfVh04-ZuHXAux2KS4S5TyKsMd"),
              new("preview-orun", "Orun", DeckName: "Cinder Archive", Ready: true, AvatarId: "1qaT6jGnGHzsYxFR8ZqFlhGXuhx14EvLw"),
              new("preview-vaska", "Vaska", DeckName: "Frozen Reach", Ready: true, AvatarId: "1t9kU7wQyB7GIYQS0qPimRK7IstTcQW06")],
        _ => []
    };

    private static readonly SeatedPlayer LocalPlayer = new("preview-local", "Test Player", DeckName: "Forest Wardens", Ready: true);
}
