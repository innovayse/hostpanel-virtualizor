using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Domain;

/// <summary>
/// The conversion of the panel's megabytes and gigabytes into bytes.
/// </summary>
public sealed class VirtualizorSizesTests
{
    /// <summary>
    /// Megabytes and gigabytes are counted in 1024s.
    /// </summary>
    [Fact]
    public void Sizes_AreCountedIn1024s()
    {
        Assert.Equal(1024L * 1024, VirtualizorSizes.FromMegabytes(1));
        Assert.Equal(1024L * 1024 * 1024, VirtualizorSizes.FromGigabytes(1));
    }

    /// <summary>
    /// A missing, negative or overflowing figure is left out rather than wrapped.
    /// </summary>
    [Fact]
    public void Sizes_LeaveOutWhatCannotBeRight()
    {
        Assert.Null(VirtualizorSizes.FromMegabytes(null));
        Assert.Null(VirtualizorSizes.FromMegabytes(-1));
        Assert.Null(VirtualizorSizes.FromGigabytes(long.MaxValue));
    }
}
