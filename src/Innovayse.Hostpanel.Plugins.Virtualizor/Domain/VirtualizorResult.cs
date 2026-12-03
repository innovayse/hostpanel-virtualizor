using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// How Virtualizor answered a call that returns nothing: it did it, or it gave a final answer the plugin turns into an outcome.
/// </summary>
/// <param name="Failure">Why the call did not succeed, or <see langword="null"/> when the call succeeded.</param>
public sealed record VirtualizorResult(VirtualizorFailure? Failure)
{
    /// <summary>
    /// Builds the answer for a call that succeeded.
    /// </summary>
    /// <returns>A result without a failure.</returns>
    public static VirtualizorResult Accept()
    {
        return new VirtualizorResult((VirtualizorFailure?)null);
    }

    /// <summary>
    /// Builds the answer for a call that did not succeed.
    /// </summary>
    /// <param name="failure">Why the call did not succeed.</param>
    /// <returns>A result carrying the failure.</returns>
    public static VirtualizorResult Fail(VirtualizorFailure failure)
    {
        return new VirtualizorResult(failure);
    }
}
