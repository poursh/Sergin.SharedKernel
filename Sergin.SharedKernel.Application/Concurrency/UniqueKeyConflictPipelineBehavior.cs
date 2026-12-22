using MediatR;
using Sergin.SharedKernel.Application.Commands;

namespace Sergin.SharedKernel.Application.Concurrency;

/// <summary>
/// Runs right inside ExpectedVersionPipelineBehavior, so it wraps validation and the handler. Turns the
/// <see cref="UniqueKeyConflictException"/> a save throws when it hits a unique index into <see cref="UniqueKeyErrors.Taken"/>.
/// The validator's lookup is advisory; the unique index is the guarantee, and this is how its refusal reaches a person. A
/// request that does not answer ErrorOr gets the exception.
/// </summary>
internal sealed class UniqueKeyConflictPipelineBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IBaseCommand
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        TResponse taken = default!;

        try
        {
            return await next(cancellationToken);
        }
        catch (UniqueKeyConflictException) when (ErrorOrResponse.TryFrom(UniqueKeyErrors.Taken, out taken))
        {
            return taken;
        }
    }
}
