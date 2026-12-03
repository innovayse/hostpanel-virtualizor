namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// One page of a listing the panel pages with <c>page</c> and <c>reslen</c>.
/// </summary>
/// <typeparam name="T">The kind of row.</typeparam>
/// <param name="Items">The rows of the page.</param>
/// <param name="HasMore">
/// <see langword="true"/> when the page was full, so a next page may hold more rows. The documentation gives no total
/// for every listing, so a full page is the only sign that another one follows.
/// </param>
public sealed record VirtualizorPage<T>(IReadOnlyList<T> Items, bool HasMore);
