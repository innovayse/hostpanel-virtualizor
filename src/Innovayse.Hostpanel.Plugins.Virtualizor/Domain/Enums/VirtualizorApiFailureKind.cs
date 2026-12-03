namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

/// <summary>
/// Why an operation on Virtualizor ended with an unknown outcome and was thrown as a
/// <see cref="Exceptions.VirtualizorApiException"/>. A caller decides from the kind, never from the message. The values
/// start at 1 and are never renumbered.
/// </summary>
public enum VirtualizorApiFailureKind
{
    /// <summary>
    /// An answer the plugin cannot act on: a client error status, a redirect, a body that is not the panel's JSON or is
    /// too large, an answer from another address, or a success that lacks what the documentation says it carries.
    /// </summary>
    Unexpected = 1,

    /// <summary>
    /// The panel answered HTTP 500 or above.
    /// </summary>
    ServerError = 2,

    /// <summary>
    /// The panel could not be reached, the TLS handshake failed (an untrusted certificate included), or the connection
    /// broke before the answer was complete.
    /// </summary>
    Unreachable = 3,

    /// <summary>
    /// The panel did not answer within the deadline of one call.
    /// </summary>
    TimedOut = 4,

    /// <summary>
    /// A virtual server is in the middle of a task the plugin started earlier (a rebuild), so the operation cannot be
    /// answered yet.
    /// </summary>
    Unsettled = 5,
}
