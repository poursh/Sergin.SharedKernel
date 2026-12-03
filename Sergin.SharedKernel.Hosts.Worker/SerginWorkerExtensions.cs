using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Sergin.SharedKernel.Application.Securities.Users;
using Sergin.SharedKernel.Hosts.Worker;
using Sergin.SharedKernel.Modules;

namespace Microsoft.Extensions.Hosting;

public static class SerginWorkerExtensions
{
    /// <summary>
    /// Bootstraps a host with no UI and no HTTP pipeline (a listener, a collector): every request it sends
    /// runs as one system identity named <paramref name="actorName"/>, then <c>AddSerginCore</c> does the rest.
    /// </summary>
    public static IConfigurationSection AddSerginWorker(
        this HostApplicationBuilder builder,
        IReadOnlyCollection<ISerginModule> modules,
        string actorName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actorName);

        builder.Services.AddSingleton<IUserContextFactory>(new WorkerUserContextFactory(new WorkerUserContext(actorName)));

        return builder.AddSerginCore(modules);
    }

    private sealed class WorkerUserContextFactory(WorkerUserContext context) : IUserContextFactory
    {
        public IUserContext CreateUserContext() => context;
    }
}
