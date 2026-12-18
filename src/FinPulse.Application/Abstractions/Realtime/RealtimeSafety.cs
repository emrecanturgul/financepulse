using Microsoft.Extensions.Logging;

namespace FinPulse.Application.Abstractions.Realtime;

// A notification is a courtesy: the data is already saved, so a failing push must never fail the business operation.
public static class RealtimeSafety
{
    public static async Task TrySendAsync(Func<Task> send, ILogger logger, string messageName)
    {
        try
        {
            await send();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Realtime message {MessageName} could not be sent", messageName);
        }
    }
}
