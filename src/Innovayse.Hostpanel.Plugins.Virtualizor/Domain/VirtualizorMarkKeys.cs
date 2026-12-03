using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// Names the keys of the plugin store. The store is shared by every panel the plugin serves, and a <c>vpsid</c> is
/// only unique within one panel, so every key starts with the host's id of the server record. A key is 1 to 200
/// characters of letters, digits, <c>.</c>, <c>-</c>, <c>_</c> and <c>:</c>, which these keys keep to.
/// </summary>
public static class VirtualizorMarkKeys
{
    /// <summary>
    /// The value stored under a key whose mark is only a presence.
    /// </summary>
    public const string SetValue = "1";

    /// <summary>
    /// The start of every key.
    /// </summary>
    private const string Prefix = "server:";

    /// <summary>
    /// The word of the suspended mark.
    /// </summary>
    private const string SuspendedWord = "suspended";

    /// <summary>
    /// The word of the rebuilding mark.
    /// </summary>
    private const string RebuildingWord = "rebuilding";

    /// <summary>
    /// Builds the key of one mark of one virtual server.
    /// </summary>
    /// <param name="panelId">The host's id of the server record of the panel.</param>
    /// <param name="vpsId">The panel's id of the virtual server.</param>
    /// <param name="mark">The mark.</param>
    /// <returns>The key.</returns>
    /// <exception cref="InvalidOperationException">The mark is a value this code does not handle.</exception>
    public static string For(int panelId, int vpsId, VirtualizorMark mark)
    {
        var word = mark switch
        {
            VirtualizorMark.Suspended => SuspendedWord,
            VirtualizorMark.Rebuilding => RebuildingWord,
            _ => throw new InvalidOperationException("The mark is a value this code does not handle."),
        };
        return $"{Prefix}{VirtualizorIds.Format(panelId)}:vps:{VirtualizorIds.Format(vpsId)}:{word}";
    }

    /// <summary>
    /// Builds the key that records the hostname a service was created with, set before the create is sent. A repeat of
    /// the create finds a server of that hostname and knows from this key that it is its own earlier attempt.
    /// </summary>
    /// <param name="panelId">The host's id of the server record of the panel.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns>The key.</returns>
    public static string Create(int panelId, int serviceId)
    {
        return $"{Prefix}{VirtualizorIds.Format(panelId)}:service:{VirtualizorIds.Format(serviceId)}:create";
    }
}
