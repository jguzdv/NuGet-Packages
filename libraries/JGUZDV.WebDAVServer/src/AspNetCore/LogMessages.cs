namespace JGUZDV.WebDAVServer.AspNetCore;

internal static partial class LogMessages
{
    [LoggerMessage(4, LogLevel.Debug, "WebDAV If condition for request {ResourcePath} did not match.")]
    public static partial void LockConditionFailed(ILogger logger, string resourcePath);

    [LoggerMessage(5, LogLevel.Debug, "WebDAV write for request {ResourcePath} rejected because a required lock token was not submitted.")]
    public static partial void RequiredLockNotSubmitted(ILogger logger, string resourcePath);

    [LoggerMessage(6, LogLevel.Debug, "WebDAV lock request for {ResourcePath} rejected because {ConflictCount} existing locks conflict.")]
    public static partial void ConflictingLock(ILogger logger, string resourcePath, int conflictCount);

    [LoggerMessage(7, LogLevel.Debug, "WebDAV property update for {ResourcePath} rejected because it includes a protected property.")]
    public static partial void ProtectedPropertyUpdateRejected(ILogger logger, string resourcePath);

    [LoggerMessage(10, LogLevel.Debug, "WebDAV {Method} read for {ResourcePath} rejected with status {StatusCode}: {Reason}")]
    public static partial void ReadRejected(ILogger logger, string method, string resourcePath, int statusCode, string reason);

    [LoggerMessage(11, LogLevel.Warning, "WebDAV {Method} read failed for {ResourcePath}.")]
    public static partial void ReadFailed(ILogger logger, string method, string resourcePath, Exception exception);

    [LoggerMessage(12, LogLevel.Debug, "Windows impersonating file provider created.")]
    public static partial void ImpersonatingProviderCreated(ILogger logger);
}
