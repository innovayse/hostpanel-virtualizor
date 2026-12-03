using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// Turns a failure into the reason the host shows. Virtualizor answers every refusal with HTTP 200 and an
/// <c>error</c> text, and documents no code that tells an over quota create, a full node or a wrong value apart, so a
/// refusal is always <see cref="PanelRefusalReason.Other"/> and never <see cref="PanelRefusalReason.LimitReached"/>:
/// reading the text would let a value the caller chose (a hostname the panel echoes) decide the outcome.
/// </summary>
public static class VirtualizorErrors
{
    /// <summary>
    /// Turns a failure into a refusal reason.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns><see cref="PanelRefusalReason.Other"/> for a refusal of the panel.</returns>
    /// <exception cref="VirtualizorApiException">
    /// <paramref name="failure"/> is <see cref="VirtualizorFailure.NotFound"/> or
    /// <see cref="VirtualizorFailure.Unfinished"/>: each is an outcome of its own where it is expected, and anywhere
    /// else an answer the plugin cannot act on.
    /// </exception>
    public static PanelRefusalReason ToRefusal(VirtualizorFailure failure)
    {
        return failure switch
        {
            VirtualizorFailure.Refused => PanelRefusalReason.Other,
            _ => throw new VirtualizorApiException(
                VirtualizorApiFailureKind.Unexpected,
                "the panel answered something that is no refusal where a refusal was expected"),
        };
    }
}
