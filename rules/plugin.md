# The plugin

> **Required:** every member documented, every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md) · [testing.md](testing.md)

This repository holds one Hostpanel provisioning plugin for Virtualizor virtual servers, published by Innovayse. The
plugin contract is the `Hostpanel.Sdk` NuGet package, pinned to one released version in `Directory.Packages.props`.
Move the pin deliberately, with a `CHANGELOG.md` entry.

## Layout

```
src/Innovayse.Hostpanel.Plugins.Virtualizor/
  plugin.json                  the manifest the host reads
  Domain/                      pure rules and value types: ids, names, sizes, addresses, product options, store keys, results
    Enums/                     the enums, with explicit values
    Exceptions/                the one exception for an answer that leaves the outcome unknown
  Application/                 the entry point (VirtualizorProvisioningProvider) and the behaviour it orchestrates
    Interfaces/                ports: the calls the plugin makes to the panel (IVirtualizorApi) and its marks
  Infrastructure/              everything that touches the outside world
    Configuration/             the endpoint and credentials, the call and argument names, the limits
    Storage/                   the marks (suspended, pending rebuild, created hostname) in the host's plugin store
tests/Innovayse.Hostpanel.Plugins.Virtualizor.Tests/   mirrors src/, plus Architecture/ and Support/
```

Dependencies point inward only: Infrastructure may use Application and Domain, Application may use Domain, Domain uses
nothing of ours. The entry point is the one Application class allowed to build the Infrastructure client.
`Architecture/LayerDependencyTests` enforces this.

## The manifest (`plugin.json`)

- `id` is `virtualizor` and never changes. `type` is `Provisioning`. `capabilities` lists `virtualServer`,
  `virtualServerList` and `virtualServerConsole`, the interfaces the provider implements; a capability is declared only when it is implemented.
- `serverAccountIdLabel` turns on the account id field of the server form: the `uid` of the Virtualizor user that owns
  the servers.
- `version` equals `<Version>` in the project file and the release tag, without the `v`.

## What a plugin may and may not do

- **Never carry the host's assemblies.** The SDK is referenced with `ExcludeAssets="runtime"`.
- **Reach the panel only through `IPanelTransport.CreateClient(server)`.** The plugin never creates its own
  `HttpClient` and never turns certificate checks off; only the operator can trust a self signed certificate, per
  server, in the host.
- **HTTPS only.** A server record saved without SSL gets no endpoint, so the key and the password never travel in
  clear text.
- **The credentials are in the query string, because the vendor requires it.** So an address is a secret as a whole:
  never logged, never put in an exception, never returned. A transport fault is wrapped without its inner exception.
- **A refusal is the `error` member of the answer, never its text.** Every refusal is `Other`; the plugin cannot tell a
  limit from another refusal without reading text the caller can influence.
- **Act only on the owner's servers.** A reference to a server of another user is treated as unknown.
- **Every read of an answer is bounded** by a size and a deadline; a power change or a delete is waited for within a
  bounded time and answered `Pending` after it.
- **Every operation is idempotent**, as the SDK contract states. A create is keyed on the hostname recorded in the plugin
  store; a rebuild on the task list; a suspension on its mark.
- **No external product names, internal system names or real server data** in code, comments, fixtures or documentation.

## Signing and release

An uploaded package carries a detached Ed25519 signature, `plugin.sig`, at its root, made by the release workflow in the
protected `release` environment. The private key never enters this repository.

1. Bump `<Version>` in the project file, `version` in `plugin.json`, and add a `CHANGELOG.md` section headed `## [X.Y.Z]`
   with at least 10 characters of notes.
2. Merge to `main`; `ci.yml` must be green.
3. Push the tag `vX.Y.Z`. `release.yml` verifies the versions, builds and tests, then stops at the `release` environment,
   signs the package and uploads it to the plugin marketplace.
