using Sergin.SharedKernel.Application.Securities.Users;
using Sergin.SharedKernel.Domain.Users;

namespace Sergin.SharedKernel.Hosts.Worker;

/// <summary>
/// The identity a worker host runs under: a system identity, since a background process has no signed-in
/// user to borrow a permission set from. Like the outbox relay's, the id is the one fixed
/// <see cref="SystemActor.Id"/>, so anything that audits by user id sees one stable actor; the name says which worker.
/// </summary>
internal sealed record WorkerUserContext(string ActorName) : ISystemUserContext
{
    public UserId Id { get; } = new(SystemActor.Id);

    public string UserName => ActorName;

    public string FirstName => ActorName;

    public string LastName => "Worker";

    public string Email => $"{ActorName}@sergin.local";
}
