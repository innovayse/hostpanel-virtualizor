namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

/// <summary>
/// One request the plugin sent to the fake panel, captured for assertions.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Scheme">The scheme of the address.</param>
/// <param name="Host">The host the request was addressed to.</param>
/// <param name="Port">The port the request was addressed to.</param>
/// <param name="Path">The absolute path.</param>
/// <param name="Query">The query arguments, names and values decoded.</param>
/// <param name="Form">The form fields of a POST, names and values decoded; empty for a GET.</param>
internal sealed record RecordedRequest(
    HttpMethod Method,
    string Scheme,
    string Host,
    int Port,
    string Path,
    IReadOnlyDictionary<string, string> Query,
    IReadOnlyDictionary<string, string> Form)
{
    /// <summary>
    /// Gets the <c>act</c> of the request, or an empty text when it has none.
    /// </summary>
    public string Act => Query.TryGetValue("act", out var act) ? act : string.Empty;
}
