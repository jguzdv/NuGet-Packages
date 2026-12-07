using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Security.Claims;

using Microsoft.Extensions.Logging;

namespace JGUZDV.CQRS.Queries
{
    /// <summary>
    /// Basis-QueryHandler.
    /// Authorisiert den Query (falls notwendig)
    /// Führt den Query aus
    /// Authorisiert das Query-Ergebnis (falls notwendig)
    /// Gibt Query-Ergebnis zurück.
    /// </summary>
    /// <typeparam name="TQuery">Query-Beschreibungstyp</typeparam>
    /// <typeparam name="TValue">Rückgabetyp</typeparam>
    public abstract partial class QueryHandler<TQuery, TValue> : IQueryHandler<TQuery>
        where TQuery : IQuery<TValue>
    {
        public abstract ILogger Logger { get; }

        protected virtual TQuery NormalizeQuery(TQuery query, ClaimsPrincipal? principal)
            => query;

        protected virtual Task<bool> AuthorizeExecuteAsync(TQuery query, ClaimsPrincipal? principal, CancellationToken ct)
            => Task.FromResult(true);
        protected virtual Task<bool> AuthorizeValueAsync(TQuery query, TValue value, ClaimsPrincipal? principal, CancellationToken ct)
            => Task.FromResult(true);

        protected virtual Task<List<ValidationResult>> ValidateAsync(TQuery query, ClaimsPrincipal? principal, CancellationToken ct)
            => Task.FromResult(new List<ValidationResult>());


        protected abstract Task<QueryResult<TValue>> ExecuteInternalAsync(TQuery query, ClaimsPrincipal? principal, CancellationToken ct);


        public async Task ExecuteAsync(TQuery query, ClaimsPrincipal? principal, CancellationToken ct)
        {
            // We need to keep the original query reference to set the result later.
            // If we fail to do so, records in combination with NormalizeQuery might cause issues
            var originalQuery = query;

            try
            {
                if (ct.IsCancellationRequested)
                {
                    originalQuery.Result = HandlerResult.Canceled(ct);
                    Log.Cancelled(Logger);
                    return;
                }

                query = NormalizeQuery(query, principal);
                
                var isAuthorized = await AuthorizeExecuteAsync(query, principal, ct);
                Log.QueryExecutionAuthorizationResult(Logger, isAuthorized? LogLevel.Debug : LogLevel.Information, isAuthorized);

                if (!isAuthorized)
                {
                    originalQuery.Result = HandlerResult.NotAllowed();
                    return;
                }

                if (ct.IsCancellationRequested) {
                    Log.StepCancelled(Logger, nameof(AuthorizeExecuteAsync));
                    originalQuery.Result = HandlerResult.Canceled(ct);
                    return;
                }

                var validationResult = await ValidateAsync(query, principal, ct);
                var isValid = !validationResult.Any();
                Log.ValidationResult(Logger, isValid ? LogLevel.Debug : LogLevel.Information, isValid);

                if (!isValid)
                {
                    if (Logger.IsEnabled(LogLevel.Debug))
                    {
                        foreach (var v in validationResult)
                        {
                            Log.ValidationResultDetail(Logger, string.Join(", ", v.MemberNames), v.ErrorMessage ?? "n/a");
                        }
                    }

                    originalQuery.Result = HandlerResult.NotValid(validationResult);
                    return;

                }

                if (ct.IsCancellationRequested)
                {
                    Log.StepCancelled(Logger, nameof(ValidateAsync));
                    originalQuery.Result = HandlerResult.Canceled(ct);
                    return;
                }

                var executionResult = await ExecuteInternalAsync(query, principal, ct);
                Debug.Assert(executionResult != null);

                if (executionResult.HasValue)
                {
                    var isResultAuthorized = await AuthorizeValueAsync(query, executionResult.Value, principal, ct);
                    Log.QueryValueAuthorizationResult(Logger, isResultAuthorized? LogLevel.Debug : LogLevel.Information, isResultAuthorized);
                    
                    if (!isResultAuthorized)
                    {
                        originalQuery.Result = HandlerResult.NotAllowed();
                        return;
                    }
                }

                originalQuery.Result = executionResult;
                return;
            }
            catch (TaskCanceledException tcex)
            {
                Log.Cancelled(Logger);
                
                // If the caller cancels the operation, it can handle the exception itself.
                if (tcex.CancellationToken == ct)
                {
                    throw;
                }

                originalQuery.Result = HandlerResult.Canceled(tcex.CancellationToken);
                return;
            }
            catch (Exception ex)
            {
                Log.ExecutionError(Logger, ex);
                originalQuery.Result = HandlerResult.Fail("GenericError");
                return;
            }
        }

        /// <summary>
        /// Log methods for QueryHandler.
        /// </summary>
        protected static partial class Log
        {
            [LoggerMessage(1, LogLevel.Debug, "Query has been cancelled after {step}.")]
            internal static partial void StepCancelled(ILogger logger, string step);

            [LoggerMessage(2, LogLevel.Debug, "Query has been cancelled.")]
            internal static partial void Cancelled(ILogger logger);


            [LoggerMessage(EventId = 3, Message = "Query execution authorization result was: {authorized}", EventName = "QueryExecutionAuthorization")]
            internal static partial void QueryExecutionAuthorizationResult(ILogger logger, LogLevel logLevel, bool authorized);

            [LoggerMessage(EventId = 4, Message = "Query value authorization result was: {authorized}", EventName = "QueryValueAuthorization")]
            internal static partial void QueryValueAuthorizationResult(ILogger logger, LogLevel logLevel, bool authorized);


            [LoggerMessage(EventId = 5, Message = "Query validation result was: {valid}", EventName = "QueryValidation")]
            internal static partial void ValidationResult(ILogger logger, LogLevel logLevel, bool valid);

            [LoggerMessage(6, LogLevel.Debug, "Query validation result for {memberNames}: {message}", EventName = "QueryValidationDetails", SkipEnabledCheck = true)]
            internal static partial void ValidationResultDetail(ILogger logger, string memberNames, string message);


            [LoggerMessage(7, LogLevel.Error, "Query execution threw an exception.")]
            internal static partial void ExecutionError(ILogger logger, Exception ex);
        }
    }
}
