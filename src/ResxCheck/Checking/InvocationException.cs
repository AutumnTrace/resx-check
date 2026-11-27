namespace ResxCheck;

/// <summary>The command line or the configuration it points at cannot be used. Exit code 2, no report.</summary>
internal sealed class InvocationException(string message) : Exception(message);
