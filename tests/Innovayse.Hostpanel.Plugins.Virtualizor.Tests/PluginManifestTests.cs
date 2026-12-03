using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Virtualizor.Application;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;
using Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests;

/// <summary>
/// The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.
/// </summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// Reads the manifest the way the SDK types describe it.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Loads the manifest as written in the repository.
    /// </summary>
    /// <returns>The manifest.</returns>
    /// <exception cref="InvalidOperationException">The text is not a manifest.</exception>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(RepositoryFiles.ReadManifestText(), Options)
            ?? throw new InvalidOperationException("plugin.json is empty.");
    }

    /// <summary>
    /// The manifest declares version 2, a provisioning plugin owned by Innovayse, and the id the provider names.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresAV2ProvisioningPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Provisioning, manifest.Type);
        Assert.Equal(VirtualizorProvisioningProvider.PluginId, manifest.Id);
        Assert.Equal("virtualizor", manifest.Id);
        Assert.Equal("Innovayse", manifest.Author);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The manifest promises the virtual server, listing and console capabilities and a well formed server module.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheVirtualServerCapabilitiesAndAServerModule()
    {
        var manifest = Load();

        Assert.Equal(
            new[] { PluginCapabilities.VirtualServer, PluginCapabilities.VirtualServerList, PluginCapabilities.VirtualServerConsole },
            manifest.Capabilities.ToArray());
        Assert.Equal(new[] { "virtualizor" }, manifest.ServerModules.ToArray());
        Assert.Empty(PluginServerModules.Validate(manifest.ServerModules));
    }

    /// <summary>
    /// The capabilities the plugin does not implement are not declared: snapshots, backups and firewall.
    /// </summary>
    [Fact]
    public void Manifest_DoesNotDeclareWhatIsNotImplemented()
    {
        var capabilities = Load().Capabilities.ToArray();

        Assert.DoesNotContain(PluginCapabilities.VirtualServerSnapshots, capabilities);
        Assert.DoesNotContain(PluginCapabilities.VirtualServerBackups, capabilities);
        Assert.DoesNotContain(PluginCapabilities.VirtualServerFirewall, capabilities);
        Assert.False(typeof(IVirtualServerSnapshotPlugin).IsAssignableFrom(typeof(VirtualizorProvisioningProvider)));
        Assert.False(typeof(IVirtualServerBackupPlugin).IsAssignableFrom(typeof(VirtualizorProvisioningProvider)));
        Assert.False(typeof(IVirtualServerFirewallPlugin).IsAssignableFrom(typeof(VirtualizorProvisioningProvider)));
    }

    /// <summary>
    /// The server form shows the owner user id field, which the plugin reads as the account id.
    /// </summary>
    [Fact]
    public void Manifest_AsksForTheOwnerUserId()
    {
        Assert.Equal("Owner user ID", Load().ServerAccountIdLabel);
    }

    /// <summary>
    /// The plugin asks for the host that ships the SDK it is built on.
    /// </summary>
    [Fact]
    public void Manifest_AsksForAHostThatKnowsTheSdk()
    {
        Assert.Equal("0.12.0", Load().MinHostVersion);
    }

    /// <summary>
    /// The entry point names the provider class, which implements exactly the promised interfaces.
    /// </summary>
    [Fact]
    public void Manifest_EntryPointIsTheVirtualServerProvider()
    {
        var type = typeof(VirtualizorProvisioningProvider).Assembly.GetType(Load().EntryPoint);

        Assert.Equal(typeof(VirtualizorProvisioningProvider), type);
        Assert.True(typeof(IVirtualServerListPlugin).IsAssignableFrom(type));
        Assert.False(typeof(IProvisioningPanelPlugin).IsAssignableFrom(type));
    }

    /// <summary>
    /// The provider has the one public constructor the host activates.
    /// </summary>
    [Fact]
    public void Provider_HasOnePublicConstructorThatTakesTheConfigurationAndTheTransport()
    {
        var constructor = Assert.Single(typeof(VirtualizorProvisioningProvider).GetConstructors());

        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType.Name == "IConfiguration");
        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType == typeof(IPanelTransport));
    }

    /// <summary>
    /// The plugin declares one optional number setting, the node, under the key the code reads, and no setting that
    /// holds a credential: the key and the password live in the server record, which the host encrypts.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheNodeSettingTheCodeReads()
    {
        var setting = Assert.Single(Load().GetSettings());

        Assert.Equal(VirtualizorConfigKeys.ServerId, setting.Key);
        Assert.Equal(PluginSettingType.Number, setting.Type);
        Assert.False(setting.Required);
    }

    /// <summary>
    /// The manifest version equals the assembly version.
    /// </summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(VirtualizorProvisioningProvider).Assembly.GetName().Version;

        Assert.NotNull(assemblyVersion);
        Assert.Equal(
            Version.Parse(Load().Version),
            new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>
    /// The plugin compiles against the SDK major the host requires.
    /// </summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(VirtualizorProvisioningProvider).Assembly
            .GetReferencedAssemblies()
            .Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version?.Major);
    }

    /// <summary>
    /// The manifest the build copies beside the plugin is the one written in the repository.
    /// </summary>
    [Fact]
    public void Manifest_CopiedBesideTheAssembly_IsTheRepositoryManifest()
    {
        var copied = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json"));

        Assert.Equal(RepositoryFiles.ReadManifestText(), copied);
    }
}
