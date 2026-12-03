namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

/// <summary>
/// The answers of Virtualizor, and the one unfinished change, that the plugin turns into an outcome instead of an
/// exception. Every other answer (a server error, an answer that is not the panel's JSON, a panel that cannot be
/// reached) leaves the result unknown and is thrown. The values start at 1 and are never renumbered.
/// </summary>
public enum VirtualizorFailure
{
    /// <summary>
    /// The panel holds no such virtual server, or holds one that belongs to another user than the owner the server
    /// record names.
    /// </summary>
    NotFound = 1,

    /// <summary>
    /// The panel answered with a non empty <c>error</c> member: it refused the call. Virtualizor answers a refusal with
    /// HTTP 200 and an error text only, and documents no code that tells one refusal from another, so the plugin never
    /// reads the text and every refusal is the same failure.
    /// </summary>
    Refused = 2,

    /// <summary>
    /// The panel accepted a power change or a delete and had not shown it when the bounded wait ended. The host repeats
    /// the call, which reads the state the panel has reached by then.
    /// </summary>
    Unfinished = 3,
}
