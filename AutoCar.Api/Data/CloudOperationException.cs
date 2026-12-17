namespace AutoCar.Api.Data;

// Only developer-authored, credential-free messages may be returned by maintenance diagnostics.
public sealed class CloudOperationException(string message) : InvalidOperationException(message);
