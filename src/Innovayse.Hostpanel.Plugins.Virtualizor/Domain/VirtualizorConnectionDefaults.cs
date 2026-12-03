namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// Where the Admin API of a Virtualizor panel answers when the server record names no port. The documentation gives
/// port 4085 for HTTPS and 4084 for plain HTTP; the plugin speaks HTTPS only, because every request carries the API key
/// and the API password.
/// </summary>
public static class VirtualizorConnectionDefaults
{
    /// <summary>
    /// The HTTPS port of the Admin API.
    /// </summary>
    public const int Port = 4085;

    /// <summary>
    /// The path every Admin API call is sent to; the call itself is named by the <c>act</c> argument.
    /// </summary>
    public const string Path = "/index.php";
}
