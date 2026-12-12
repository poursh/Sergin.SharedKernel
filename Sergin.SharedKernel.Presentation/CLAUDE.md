# Presentation: shared, WebApi and gRPC

Covers `Sergin.SharedKernel.Presentation`, `.Presentation.WebApi` and `.Presentation.Grpc`. Blazor has its own CLAUDE.md.

## Presentation (shared by every front end)

- `SerginProblemFactory.Create(Error, IStringLocalizer)` maps an `Error` to `SerginProblem` (status, title, detail, type). API and UI both use it, so they show the same text for one code.
  - A validation error's detail is its `ErrorText` key if present, else `error.Description` (FluentValidation's message, already translated). Never the code's text: the code is the property name.
  - `VersionErrors` map to 428 and 412.
- `SerginApplicationOptions` (`Sergin:ApplicationName`, default "Sergin Application", blank fails start).
- `SerginTimeZoneOptions` (`Sergin:TimeZone`, default UTC, an unknown id fails start) and `ILocalTimeConverter`.
- `ICultureFormatter`: dates and figures for the current culture (Persian calendar and digits for `fa`). Ids, codes and user data keep Latin digits.
- Bad option values fail start naming the key, through an `IValidateOptions<T>` that calls the options' `Validate(out string failure)`. Keep new options in this shape.

## WebApi

- `IEndpoint`, `ToApiResult()`. When every error is a validation error, the result is `ValidationProblem` (one entry per property); otherwise the first error.
- Endpoints inject `ISender` directly. The project references Application only for `ListQuery<T>` (`ListQueryRequestModel`).
- `ExpectedVersionEndpointFilter`: a strong `If-Match: "<guid>"` becomes `Expected`; `*` and weak tags count as absent; anything else unparseable is 400. `Current` becomes the `ETag`.
- `AuthorizationScopeEndpointFilter`: `X-Sergin-Scope` (absent = Root, bad = 400).
- Compiled and tested, not hosted today.

## gRPC

- `IRemoteInvoker<TRequest, TResponse>`: the client stub per feature. The server side still ends in `ISender.Send`.
- `RemoteForwardingHandler<TRequest, TResponse>` (`Dispatching/`): a real MediatR handler that forwards to the invoker, so a remote request runs the same pipeline behaviors as a local one.
- `Protos/error.proto`: `ErrorReply` and `ProtoErrorType`, aligned 1:1 with `ErrorOr.ErrorType`, plus `PRECONDITION_FAILED = 412` and `PRECONDITION_REQUIRED = 428`. A module's proto imports it.
- Version propagation: `ConcurrencyClientInterceptor` (on the invoker's channel; `IRemoteInvoker` cannot take metadata) sends `sergin-expected-version` and reads the `sergin-version` **trailer** (a trailer because the version exists only after the handler ran). `ConcurrencyServerInterceptor` mirrors it. A malformed header is `InvalidArgument`.
- Scope propagation: `AuthorizationScopeClientInterceptor` / `AuthorizationScopeServerInterceptor` over `sergin-scope`.
- Not hosted today. Only the host's `DeviceGrpcRoundTripTests` uses it.
