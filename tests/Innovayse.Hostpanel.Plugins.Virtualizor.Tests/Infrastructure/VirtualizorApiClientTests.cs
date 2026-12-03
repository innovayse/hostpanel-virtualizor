using System.Net;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure;
using Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Infrastructure;

/// <summary>
/// How requests reach the panel and what an answer that is not a clear outcome does: where the credentials go, which
/// client carries them, and that nothing secret leaks into a log line or an exception.
/// </summary>
public sealed class VirtualizorApiClientTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Gets the catalogue context of the sample panel.
    /// </summary>
    private static VirtualServerCatalogContext Catalog => new(ProviderHarness.Server());

    /// <summary>
    /// Every request goes over HTTPS to the saved host on port 4085, to <c>/index.php</c>, with the key, the password,
    /// <c>api=json</c> and a fresh signature, as the documentation lays them out.
    /// </summary>
    [Fact]
    public async Task Requests_GoOverHttpsToThePanelWithTheDocumentedCredentials()
    {
        await Harness.Provider.ListImagesAsync(Catalog, CancellationToken.None);
        await Harness.Provider.ListImagesAsync(Catalog, CancellationToken.None);

        Assert.All(Harness.Panel.Requests, request =>
        {
            Assert.Equal("https", request.Scheme);
            Assert.Equal(ProviderHarness.Host, request.Host);
            Assert.Equal(4085, request.Port);
            Assert.Equal("/index.php", request.Path);
            Assert.Equal(FakeVirtualizor.Key, request.Query["adminapikey"]);
            Assert.Equal(FakeVirtualizor.Password, request.Query["adminapipass"]);
            Assert.Equal("json", request.Query["api"]);
            Assert.Equal(40, request.Query["apikey"].Length);
        });
        Assert.NotEqual(Harness.Panel.Requests[0].Query["apikey"], Harness.Panel.Requests[1].Query["apikey"]);
    }

    /// <summary>
    /// A saved port replaces the default.
    /// </summary>
    [Fact]
    public async Task Requests_UseTheSavedPort()
    {
        await Harness.Provider.ListImagesAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server(port: 8443)),
            CancellationToken.None);

        Assert.Equal(8443, Assert.Single(Harness.Panel.Requests).Port);
    }

    /// <summary>
    /// The plugin asks the host for the client of the one server record, so certificate checks stay on and only the
    /// operator can trust a self signed certificate for that panel; it never asks for a plain client.
    /// </summary>
    [Fact]
    public async Task Requests_UseTheClientTheHostMadeForTheServer()
    {
        await Harness.Provider.ListImagesAsync(Catalog, CancellationToken.None);

        Assert.Equal(0, Harness.Transport.PlainClients);
        Assert.Equal(ProviderHarness.PanelId, Assert.Single(Harness.Transport.ServerClients).ServerId);
    }

    /// <summary>
    /// A server error is thrown with its kind, and the exception carries neither credential nor the address.
    /// </summary>
    [Fact]
    public async Task ServerError_IsThrownWithoutSecrets()
    {
        Harness.Panel.ForcedStatus = HttpStatusCode.InternalServerError;

        var thrown = await Assert.ThrowsAsync<VirtualizorApiException>(
            () => Harness.Provider.ListImagesAsync(Catalog, CancellationToken.None));

        Assert.Equal(VirtualizorApiFailureKind.ServerError, thrown.Kind);
        AssertNoSecret(thrown.Message);
        Assert.Null(thrown.InnerException);
    }

    /// <summary>
    /// A redirect is never followed: the credentials would travel to wherever it points.
    /// </summary>
    [Fact]
    public async Task Redirect_IsThrownAndNotFollowed()
    {
        Harness.Panel.ForcedStatus = HttpStatusCode.Found;

        var thrown = await Assert.ThrowsAsync<VirtualizorApiException>(
            () => Harness.Provider.ListImagesAsync(Catalog, CancellationToken.None));

        Assert.Equal(VirtualizorApiFailureKind.Unexpected, thrown.Kind);
        Assert.Single(Harness.Panel.Requests);
    }

    /// <summary>
    /// An answer that is not the panel's JSON (a login page, a proxy's text) is thrown, never read as a result.
    /// </summary>
    [Fact]
    public async Task NonJsonAnswer_IsThrown()
    {
        Harness.Panel.ForcedBody = "<html>Please log in</html>";

        var thrown = await Assert.ThrowsAsync<VirtualizorApiException>(
            () => Harness.Provider.ListImagesAsync(Catalog, CancellationToken.None));

        Assert.Equal(VirtualizorApiFailureKind.Unexpected, thrown.Kind);
    }

    /// <summary>
    /// A transport fault is thrown as unreachable, with no inner exception, because the fault's own message names the
    /// address and its query, which carries the credentials.
    /// </summary>
    [Fact]
    public async Task TransportFault_IsUnreachableWithoutTheAddress()
    {
        Harness.Panel.Unreachable = true;

        var thrown = await Assert.ThrowsAsync<VirtualizorApiException>(
            () => Harness.Provider.ListImagesAsync(Catalog, CancellationToken.None));

        Assert.Equal(VirtualizorApiFailureKind.Unreachable, thrown.Kind);
        Assert.Null(thrown.InnerException);
        AssertNoSecret(thrown.Message);
    }

    /// <summary>
    /// A refusal is logged by the label of the call only: no credential, no address and no text of the panel.
    /// </summary>
    [Fact]
    public async Task Refusal_IsLoggedWithoutSecretsOrPanelText()
    {
        Harness.Panel.RefuseCreate = true;

        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.NotEmpty(Harness.Log.Entries);
        AssertNoSecret(Harness.LoggedText());
        Assert.DoesNotContain(FakeVirtualizor.RefusalText, Harness.LoggedText(), StringComparison.Ordinal);
        Assert.DoesNotContain("index.php", Harness.LoggedText(), StringComparison.Ordinal);
    }

    /// <summary>
    /// The signature is eight characters followed by the MD5 of the password and those characters, as the documented
    /// helpers make it.
    /// </summary>
    [Fact]
    public void Signature_FollowsTheDocumentedFormula()
    {
        Assert.Equal(
            "abcd1234" + "9128d2da24d05f8c8843d93ce466348f",
            VirtualizorSignature.Create(FakeVirtualizor.Password, "abcd1234"));
        var fresh = VirtualizorSignature.Create(FakeVirtualizor.Password);
        Assert.Matches("^[a-z0-9]{8}[0-9a-f]{32}$", fresh);
    }

    /// <summary>
    /// Asserts that a text carries neither credential.
    /// </summary>
    /// <param name="text">The text.</param>
    private static void AssertNoSecret(string text)
    {
        Assert.DoesNotContain(FakeVirtualizor.Key, text, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeVirtualizor.Password, text, StringComparison.Ordinal);
        Assert.DoesNotContain("adminapipass", text, StringComparison.Ordinal);
    }
}
