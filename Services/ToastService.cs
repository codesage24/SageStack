namespace SageStack.Services;

public sealed class ToastService
{
    public event Action<string, bool> Shown;
    public void Show(string message, bool failed = false) => Shown?.Invoke(message, failed);
}
