using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure.Configuration;

/// <summary>
/// Where the Admin API of one panel answers and the credentials the plugin calls it with. The address is the host name
/// and port of the server record over HTTPS only (port 4085 when none is saved): a record saved without SSL gets no
/// endpoint, so the key and the password never travel in clear text. The documented Admin API takes the key
/// (<c>adminapikey</c>), the password (<c>adminapipass</c>) and a per request signature (<c>apikey</c>) in the query
/// string of every request; there is no header form. So an address this endpoint builds is a secret as a whole: it is
/// never logged, never put in an exception and never shown, and <see cref="ToString"/> prints neither credential.
/// </summary>
public sealed class VirtualizorEndpoint
{
    /// <summary>
    /// The separator between two query arguments.
    /// </summary>
    private const string ArgumentSeparator = "&";

    /// <summary>
    /// The separator between the name and the value of a query argument.
    /// </summary>
    private const string ValueSeparator = "=";

    /// <summary>
    /// The admin API key, kept private so only the address builder reads it.
    /// </summary>
    private readonly string _key;

    /// <summary>
    /// The admin API password, kept private so only the address builder reads it.
    /// </summary>
    private readonly string _password;

    /// <summary>
    /// Initializes the endpoint.
    /// </summary>
    /// <param name="baseAddress">The HTTPS address of the panel, ending at its root.</param>
    /// <param name="key">The admin API key.</param>
    /// <param name="password">The admin API password.</param>
    /// <param name="ownerId">The <c>uid</c> of the user that owns the servers of the plugin.</param>
    private VirtualizorEndpoint(Uri baseAddress, string key, string password, int ownerId)
    {
        BaseAddress = baseAddress;
        _key = key;
        _password = password;
        OwnerId = ownerId;
    }

    /// <summary>
    /// Gets the HTTPS address of the panel, ending at its root.
    /// </summary>
    public Uri BaseAddress { get; }

    /// <summary>
    /// Gets the <c>uid</c> of the Virtualizor user that owns the servers the plugin creates and acts on.
    /// </summary>
    public int OwnerId { get; }

    /// <summary>
    /// Builds the endpoint of a server the host saved.
    /// </summary>
    /// <param name="server">
    /// The server: host name, optional port, the SSL setting, the API token that holds the admin API key, the password
    /// that holds the admin API password and the account id that holds the owner's <c>uid</c>.
    /// </param>
    /// <returns>
    /// The endpoint, or <see langword="null"/> when SSL is off, the host name or port is not valid, a credential is
    /// missing or holds a space or a control character, or the account id is not a positive id.
    /// </returns>
    public static VirtualizorEndpoint? TryCreate(PanelServerConnection server)
    {
        if (!server.UseSsl
            || server.ApiToken is not { } key
            || server.Password is not { } password
            || !IsUsableSecret(key)
            || !IsUsableSecret(password)
            || !VirtualizorIds.TryParse(server.AccountId?.Trim(), out var ownerId))
        {
            return null;
        }

        Uri baseAddress;
        try
        {
            baseAddress = PanelServerAddress.BaseUri(server, VirtualizorConnectionDefaults.Port);
        }
        catch (ArgumentException)
        {
            // A saved host name or port that is not an address is a record that cannot be called.
            return null;
        }

        return new VirtualizorEndpoint(baseAddress, key, password, ownerId);
    }

    /// <summary>
    /// Builds the address of a call: the call's own arguments, then the credentials and a fresh signature, as the
    /// documentation lays them out.
    /// </summary>
    /// <param name="query">The arguments of the call, names and values in clear text; <c>act</c> comes first.</param>
    /// <returns>The absolute address with every argument escaped. Secret as a whole.</returns>
    public Uri Resolve(IEnumerable<KeyValuePair<string, string>> query)
    {
        IEnumerable<KeyValuePair<string, string>> signed =
        [
            .. query,
            new(VirtualizorActs.AdminKey, _key),
            new(VirtualizorActs.AdminPassword, _password),
            new(VirtualizorActs.Format, VirtualizorActs.Json),
            new(VirtualizorActs.Signature, VirtualizorSignature.Create(_password)),
        ];
        var text = string.Join(
            ArgumentSeparator,
            signed.Select(pair => Uri.EscapeDataString(pair.Key) + ValueSeparator + Uri.EscapeDataString(pair.Value)));
        return new UriBuilder(BaseAddress) { Path = VirtualizorConnectionDefaults.Path, Query = text }.Uri;
    }

    /// <summary>
    /// Describes the endpoint without its credentials, so a log line or a failed assertion cannot leak them.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"VirtualizorEndpoint {{ BaseAddress = {BaseAddress}, OwnerId = {OwnerId}, Key = ***, Password = *** }}";
    }

    /// <summary>
    /// Tells whether a saved credential can be sent: present, and free of white space and control characters.
    /// </summary>
    /// <param name="secret">The credential.</param>
    /// <returns><see langword="true"/> when it can be sent.</returns>
    private static bool IsUsableSecret(string secret)
    {
        return secret.Length > 0
            && !secret.Any(character => char.IsWhiteSpace(character) || char.IsControl(character));
    }
}
