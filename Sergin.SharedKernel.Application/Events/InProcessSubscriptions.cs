using Sergin.SharedKernel.Domain.Users;

namespace Sergin.SharedKernel.Application.Events;

/// <summary>
/// The core of an in-process change signal (<c>IRunNotifier</c>, the notification signal): a lock-guarded list of
/// subscriptions, each for one user, started on publish. A signal only: a subscriber re-reads what changed, so a missed
/// one costs a late refresh, never a wrong figure. A handler that throws or faults is reported to the owner's
/// <c>onFault</c>, with the argument it was handed, and never reaches the publisher.
/// </summary>
/// <typeparam name="TArg">What a publish hands each handler.</typeparam>
public sealed class InProcessSubscriptions<TArg>(Action<Exception, TArg> onFault)
{
    private readonly Lock gate = new();
    private readonly List<Subscription> subscriptions = [];

    /// <summary>Adds a handler for <paramref name="user"/>; disposing the result removes it.</summary>
    public IDisposable Add(UserId user, Func<TArg, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(handler);

        var subscription = new Subscription(this, user, handler);

        lock (gate)
        {
            subscriptions.Add(subscription);
        }

        return subscription;
    }

    /// <summary>Starts the handlers of <paramref name="user"/> and returns; <see langword="null"/> starts everyone's.</summary>
    public void Publish(UserId? user, TArg argument)
    {
        Subscription[] listeners;

        lock (gate)
        {
            listeners = [.. subscriptions.Where(subscription => user is null || subscription.User == user)];
        }

        foreach (Subscription subscription in listeners)
        {
            Deliver(subscription, argument);
        }
    }

    private void Deliver(Subscription subscription, TArg argument)
    {
        // A subscription disposed after the snapshot was taken is not called.
        if (subscription.IsDisposed)
        {
            return;
        }

        try
        {
            Task task = subscription.Invoke(argument);

            if (!task.IsCompleted)
            {
                _ = task.ContinueWith(
                    faulted => onFault(faulted.Exception!, argument),
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
            else if (task.IsFaulted)
            {
                onFault(task.Exception, argument);
            }
        }
#pragma warning disable CA1031 // a subscriber's failure must never reach the starter or the executor
        catch (Exception exception)
#pragma warning restore CA1031
        {
            onFault(exception, argument);
        }
    }

    private void Remove(Subscription subscription)
    {
        lock (gate)
        {
            subscriptions.Remove(subscription);
        }
    }

    /// <summary>
    /// One handler, with the execution context it was subscribed in. A publisher is a worker thread (a run item, the
    /// recovery sweep, an outbox relay) running in the host's default culture; a subscriber is a Blazor circuit running in
    /// the viewer's. Calling the handler on the publisher's context made the circuit's InvokeAsync — which runs inline
    /// when the circuit is idle — render the page in the host's culture on every publish, so the handler runs in the
    /// subscriber's context, as a timer callback or a <c>Task.Run</c> continuation does.
    /// </summary>
    private sealed class Subscription(InProcessSubscriptions<TArg> owner, UserId user, Func<TArg, Task> handler) : IDisposable
    {
        private readonly ExecutionContext? context = ExecutionContext.Capture();
        private volatile bool disposed;

        public UserId User { get; } = user;

        public bool IsDisposed => disposed;

        public Task Invoke(TArg argument)
        {
            if (context is null)
            {
                // Flow was suppressed when subscribing: there is no context to restore.
                return handler(argument);
            }

            Task task = Task.CompletedTask;
            ExecutionContext.Run(context, _ => task = handler(argument), null);
            return task;
        }

        public void Dispose()
        {
            disposed = true;
            owner.Remove(this);
        }
    }
}
