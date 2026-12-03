using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// Reads and writes the numeric ids of Virtualizor (a virtual server, a plan, an OS template, a user, a node) as the
/// plugin exchanges them with the host. Only plain decimal digits are accepted, with no sign, no leading zero, no
/// white space and at most nine digits, so an id can never carry anything into a query string and always fits an
/// <see cref="int"/>. The provisioning reference of a server is its <c>vpsid</c> written this way.
/// </summary>
public static class VirtualizorIds
{
    /// <summary>
    /// The most digits an id may have.
    /// </summary>
    private const int MaxDigits = 9;

    /// <summary>
    /// Reads an id that must be 1 or more.
    /// </summary>
    /// <param name="text">The text, or <see langword="null"/>.</param>
    /// <param name="id">The id when the text is one.</param>
    /// <returns><see langword="true"/> when the text is a positive id in the accepted form.</returns>
    public static bool TryParse(string? text, out int id)
    {
        return TryParseNonNegative(text, out id) && id > 0;
    }

    /// <summary>
    /// Reads an id that may be 0, as the id of the master node is.
    /// </summary>
    /// <param name="text">The text, or <see langword="null"/>.</param>
    /// <param name="id">The id when the text is one.</param>
    /// <returns><see langword="true"/> when the text is <c>0</c> or a positive id in the accepted form.</returns>
    public static bool TryParseNonNegative(string? text, out int id)
    {
        id = 0;
        if (string.IsNullOrEmpty(text) || text.Length > MaxDigits || !text.All(char.IsAsciiDigit))
        {
            return false;
        }

        if (text.Length > 1 && text[0] == '0')
        {
            return false;
        }

        id = int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);
        return true;
    }

    /// <summary>
    /// Writes an id.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <returns>The decimal text.</returns>
    public static string Format(int id)
    {
        return id.ToString(CultureInfo.InvariantCulture);
    }
}
