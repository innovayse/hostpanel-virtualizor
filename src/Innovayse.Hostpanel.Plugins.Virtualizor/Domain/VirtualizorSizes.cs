namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// Turns the sizes Virtualizor reports (memory and traffic in megabytes, disk in gigabytes, both counted in 1024s) into
/// the bytes the host expects. A figure that would not fit a <see cref="long"/> is left out rather than wrapped.
/// </summary>
public static class VirtualizorSizes
{
    /// <summary>
    /// The bytes of one megabyte.
    /// </summary>
    private const long BytesPerMb = 1024L * 1024L;

    /// <summary>
    /// The bytes of one gigabyte.
    /// </summary>
    private const long BytesPerGb = 1024L * BytesPerMb;

    /// <summary>
    /// Turns megabytes into bytes.
    /// </summary>
    /// <param name="megabytes">The megabytes, or <see langword="null"/>.</param>
    /// <returns>The bytes, or <see langword="null"/> when the input is missing, negative or too large.</returns>
    public static long? FromMegabytes(long? megabytes)
    {
        return Scale(megabytes, BytesPerMb);
    }

    /// <summary>
    /// Turns gigabytes into bytes.
    /// </summary>
    /// <param name="gigabytes">The gigabytes, or <see langword="null"/>.</param>
    /// <returns>The bytes, or <see langword="null"/> when the input is missing, negative or too large.</returns>
    public static long? FromGigabytes(long? gigabytes)
    {
        return Scale(gigabytes, BytesPerGb);
    }

    /// <summary>
    /// Multiplies a figure by a unit without overflowing.
    /// </summary>
    /// <param name="value">The figure, or <see langword="null"/>.</param>
    /// <param name="unit">The bytes of one unit.</param>
    /// <returns>The bytes, or <see langword="null"/>.</returns>
    private static long? Scale(long? value, long unit)
    {
        if (value is not { } figure || figure < 0 || figure > long.MaxValue / unit)
        {
            return null;
        }

        return figure * unit;
    }
}
