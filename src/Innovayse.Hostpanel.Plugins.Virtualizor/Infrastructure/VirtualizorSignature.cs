using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure;

/// <summary>
/// The per request signature the Admin API reads from the <c>apikey</c> argument, as the documented helpers make it:
/// eight random lower case letters and digits, followed by the hexadecimal MD5 of the API password and those eight
/// characters. MD5 is the vendor's choice and cannot be changed by a client; the signature adds nothing to the secrecy
/// of the password, which travels next to it, so its weakness costs nothing here. The random part comes from the
/// operating system's cryptographic generator.
/// </summary>
internal static class VirtualizorSignature
{
    /// <summary>
    /// The characters of the random part.
    /// </summary>
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyz0123456789";

    /// <summary>
    /// The length of the random part.
    /// </summary>
    public const int SaltLength = 8;

    /// <summary>
    /// Makes a signature with a fresh random part.
    /// </summary>
    /// <param name="password">The API password.</param>
    /// <returns>The signature. Secret, as it is derived from the password.</returns>
    public static string Create(string password)
    {
        return Create(password, RandomNumberGenerator.GetString(Alphabet, SaltLength));
    }

    /// <summary>
    /// Makes a signature with a given random part, for a test that checks the formula.
    /// </summary>
    /// <param name="password">The API password.</param>
    /// <param name="salt">The random part.</param>
    /// <returns>The signature.</returns>
    public static string Create(string password, string salt)
    {
        var digest = MD5.HashData(Encoding.UTF8.GetBytes(password + salt));
        return salt + Convert.ToHexString(digest).ToLowerInvariant();
    }
}
