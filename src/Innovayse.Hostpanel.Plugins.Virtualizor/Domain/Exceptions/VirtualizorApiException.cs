using System.Net;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Exceptions;

/// <summary>
/// An answer or a state of Virtualizor that leaves the outcome of an operation unknown. The host treats the operation as
/// unfinished and retries it. The <see cref="Kind"/> says why. The message names the operation, the HTTP status and a
/// short problem and nothing else: no response body, no address, no query string (which carries the API key and the
/// API password), no password and no name. It never carries an inner exception, because the message of a transport
/// fault can hold the address and its query.
/// </summary>
public sealed class VirtualizorApiException : Exception
{
    /// <summary>
    /// Initializes the exception for a problem that has no single call.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="problem">What was wrong, in words that carry no panel text and no caller value.</param>
    public VirtualizorApiException(VirtualizorApiFailureKind kind, string problem)
        : base($"Virtualizor: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>
    /// Initializes the exception for a problem with one call that has no HTTP status.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="operation">The label of the call, for example <c>get server</c>.</param>
    /// <param name="problem">What was wrong, in words that carry no panel text and no caller value.</param>
    public VirtualizorApiException(VirtualizorApiFailureKind kind, string operation, string problem)
        : base($"Virtualizor {operation}: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>
    /// Initializes the exception for an answer of the panel.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="operation">The label of the call.</param>
    /// <param name="httpStatus">The HTTP status the panel answered.</param>
    /// <param name="problem">What was wrong, in words that carry no panel text and no caller value.</param>
    public VirtualizorApiException(
        VirtualizorApiFailureKind kind,
        string operation,
        HttpStatusCode httpStatus,
        string problem)
        : base($"Virtualizor {operation} failed with HTTP {(int)httpStatus}: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>
    /// Gets why the outcome is unknown.
    /// </summary>
    public VirtualizorApiFailureKind Kind { get; }
}
