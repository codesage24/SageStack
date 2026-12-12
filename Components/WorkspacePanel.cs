using Microsoft.AspNetCore.Components;
using SageStack.Services;
using System.Net;
using System.Text.Json;

namespace SageStack.Components;

public abstract class WorkspacePanel : ComponentBase
{
    [Inject] protected SageStackApi Api { get; set; }
    protected bool Busy { get; private set; }
    protected string Error { get; private set; }
    protected bool Loaded { get; private set; }
    protected abstract Task Load();

    protected override Task OnInitializedAsync() => Run();
    protected async Task Run(Func<Task> change = null)
    {
        if (Busy)
        {
            return;
        }

        Busy = true;
        Error = null;

        try
        {
            if (change is not null)
            {
                await change();
            }
            await Load();
            Loaded = true;
        }
        catch (HttpRequestException ex)
        {
            Error = ex.StatusCode switch
            {
                HttpStatusCode.Conflict => "This item changed. Refresh to see its current state.",
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Sign in again to access your account.",
                HttpStatusCode.BadRequest => "Check the values and try again.",
                HttpStatusCode.NotFound => "The requested SageNet endpoint or game is unavailable. Check the SageNet deployment and refresh.",
                _ => "Could not reach the SageStack service on SageNet. Try refreshing."
            };
        }
        catch (OperationCanceledException) { Error = "The request timed out. Try refreshing."; }
        catch (DeckStorageException ex) { Error = ex.Message; }
        catch (InvalidDataException ex) { Error = ex.Message; }
        catch (Microsoft.JSInterop.JSException) { Error = "Could not access local decks. Check browser storage permissions and available space."; }
        catch (JsonException) { Error = "SageNet returned an unreadable response."; }
        finally { Busy = false; }
    }
}
