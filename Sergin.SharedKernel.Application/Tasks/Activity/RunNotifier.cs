using Microsoft.Extensions.Logging;
using Sergin.SharedKernel.Application.Events;

namespace Sergin.SharedKernel.Application.Tasks.Activity;

/// <summary>The in-process <see cref="IRunNotifier"/>: <see cref="InProcessSubscriptions{TArg}"/> keyed by the acting user.</summary>
internal sealed partial class RunNotifier : IRunNotifier
{
    private readonly InProcessSubscriptions<RunChanged> subscriptions;
    private readonly ILogger<RunNotifier> logger;

    public RunNotifier(ILogger<RunNotifier> logger)
    {
        this.logger = logger;
        subscriptions = new InProcessSubscriptions<RunChanged>(exception => LogHandlerFaulted(exception));
    }

    public void Publish(RunChanged change)
    {
        if (change is null)
        {
            return;
        }

        subscriptions.Publish(change.ActingUser, change);
    }

    public IDisposable Subscribe(UserId user, Func<RunChanged, Task> handler) => subscriptions.Add(user, handler);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A subscriber to a run change failed; the run is not affected.")]
    private partial void LogHandlerFaulted(Exception exception);
}
