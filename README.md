# Hostpanel Virtualizor plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A virtual server plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs servers on a Virtualizor panel
the operator owns (KVM, Xen, OpenVZ, LXC and the other virtualization types Virtualizor manages). It is owned and
published by Innovayse. It is an external plugin: a separate .NET class library that references only the published
`Hostpanel.Sdk` package and implements `IVirtualServerPlugin` and `IVirtualServerListPlugin`.

- Plugin id: `virtualizor`, type `Provisioning`, capabilities `virtualServer`, `virtualServerList` and `virtualServerConsole`, server module
  `virtualizor`, minimum host version 0.12.0, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

> **Tested against a real Virtualizor panel: no.** Every test runs against a fake written from the vendor's Admin API
> documentation (https://www.virtualizor.com/docs/admin/api/), with answer bodies taken from its samples. The points
> under "Assumptions to verify" have to be checked on a real panel before the first release.

## What it does

One plugin instance serves every panel. The host sends the server record with each call. The provisioning reference of a
server is its Virtualizor `vpsid`. A plan is a Virtualizor plan id (`plid`), an image is an OS template id (`osid`),
both as text.

| Host operation | Admin API call | Notes |
|---|---|---|
| Create | `act=vs` (pages), `act=plans`, `act=ostemplates`, POST `act=addvs` | Sends `uid` (the owner), `serid` (the node), `plid`, `osid`, `hostname`, `rootpass` (the host's password, in the form body) and `num_ips`; an SSH key goes as `sshkey` with `ssh_options=add_ssh_keys`. The panel applies the password sent, so no generated password is answered. Keyed on the hostname, see Idempotency. The addresses come from `act=managevps`. |
| Start, stop | `act=vs&action=start` / `stop` with `serid` and `vpsid` | The state is read first (`act=vs&vs_status`); a server already in the state is `AlreadyApplied` and nothing is sent. The plugin then waits up to ninety seconds for the state to show and answers `Pending` when it has not. |
| Reboot | `act=vs&action=restart` | Not waited for. A stopped server is refused (`Other`), because a restart would start it. |
| Suspend, unsuspend | `act=vs&suspend=` / `unsuspend=` | The panel's own suspension, which stops the server and keeps the end user from starting it. The plugin records the suspensions it made in the plugin store; start, reboot, rebuild and plan change are refused with `AccessDenied` while it is set. Unsuspend only lifts a suspension the plugin made and does not start the server. |
| Terminate | `act=vs&delete=` | Deletes the server and its disks, then waits until `vs_status` no longer reports it (`Pending` after ninety seconds). A server that is already gone is `AlreadyApplied`. |
| Rebuild | POST `act=rebuild` with `reos=1`, `vpsid`, `osid`, `newpass`, `conf` | Erases the disk and installs the template with the host's password. Never sent twice, see Idempotency. |
| Change plan | POST `act=editvs` with `ram`, `space`, `cores` of the plan | See Behaviour to know. |
| Reset root password | none | `NotSupported`, see Vendor limits. |
| Console | `act=vnc&novnc=` (the `vpsid`) | The VNC endpoint of the server (`vnc_hostname`, `port`, `password` of `info`) as a console of the endpoint form, with no address and no expiry. The password is a secret: never logged, printed masked. A server the panel gives no VNC details for (VNC off, or no VNC console for its virtualization) is `NotSupported`. Needs a host that shows the endpoint form, see Vendor limits. |
| Usage | `act=vs&vs_status`, `act=managevps`, `act=vsbandwidth&vm_ids=` | Power state (suspended when the plugin suspended it), the memory and disk of the server, and the traffic of the month with its allowance (an allowance of 0 is unlimited and left out), in bytes. No processor, memory or disk use figure, see Vendor limits. |
| Plans, images | `act=plans` (pages), `act=ostemplates` | Each once. A plan is named by its `plid`, because plan names are not unique in Virtualizor. |
| List servers | `act=vs&page=&reslen=50` | The owner's servers only. The cursor is the panel's page number; a page can hold none of the owner's servers and still have a next one. |
| Test connection | `act=vs&page=1` | An `error` answer is taken as refused credentials; a panel that cannot be reached or whose certificate is not trusted is `Unreachable`. Never throws. No version or count is reported. |

All calls go through the host's `IPanelTransport.CreateClient(server)`; the plugin never creates its own `HttpClient`.

## Credentials (server record)

| Field | Value |
|---|---|
| Host name | The address of the panel (the master). |
| Port | Empty for 4085, the documented HTTPS port of the Admin API; any other HTTPS port the panel answers on. |
| SSL | On. A record without SSL is treated as not configured and nothing is sent. |
| API token | The **API Key** of an admin API pair (Admin Panel, API Credentials, List API Pairs). |
| Password | The **API Password** of that pair. |
| Owner user ID | The `uid` of the Virtualizor user every server of this plugin is created for. The plugin acts only on servers of this user. |

The key and the password are kept by the host in the server record, which the host stores encrypted and prints masked.
The plugin declares no setting that holds a credential.

**TLS.** Certificates are always validated. Virtualizor ships with a self signed certificate; install a certificate the
host trusts on the panel, or turn on the host's "accept a self signed certificate" setting for this one server record,
which the plugin honours by asking the transport for the client of that server. The plugin itself has no switch.

## Settings

| Key | Meaning |
|---|---|
| `serverId` | The Virtualizor node id (`serid`) new servers are created on when the product names none. Empty is the master, 0. A value that is not a node id makes a create refuse with `Other`. |

## Product options

| Key | Meaning |
|---|---|
| `serverId` | The node (`serid`) to create on; replaces the setting. |
| `ipv4` | How many IPv4 addresses the panel allocates from its pools, 0 to 16, default 1. |

The values are exact; any other value is refused with `Other` before anything is sent, and any other key is ignored.

## Idempotency and failing safely

- **Create.** Virtualizor has no label or tag on a server, so the service reference cannot be stored on the server as the
  issue asks. The plugin records the hostname of the service in the host's plugin store before it sends the create. A
  retry reads every page of the listing for a server of the owner with that hostname: when it finds one and the service
  recorded that hostname, it answers `AlreadyApplied` with its reference and sends no second create. A server of the
  owner with that hostname that the service did not record makes the name `NameInvalid`. More than one such server is
  thrown.
- **A panel that cannot be reached**, a server error, an answer that is not the panel's JSON, a redirect or a success
  without what it should carry is thrown, so the host retries and never takes the service for active.
- **A refused create** (`error` member) is checked once more for the hostname, because the answer does not say that
  nothing was made, then answered `Other`.
- **Rebuild.** Before it sends a rebuild the plugin records the newest `rebuildvs` task id of the server. A retry whose
  earlier answer was lost asks `act=tasks` for a newer rebuild task by state: completed is `AlreadyApplied`, errored is
  `Other`, in progress is thrown so the host waits, none means the earlier call never arrived and it is sent now.
- **Power actions** read the state first and send nothing when it is already reached. **Delete** of a server that is gone
  is a success.

## Behaviour to know

- A refusal of the panel is HTTP 200 with an `error` member and a text; the documentation gives no code. The plugin never
  reads the text, so every refusal is `Other`; an over limit or full node create is never mapped to `LimitReached`.
- A plan change applies the plan's memory, disk and cores with `act=editvs`, which changes only the fields it is sent.
  The server keeps its old `plid` in the panel; its resources are the new plan's. The plugin does not use
  `act=managevps` with `plid`, see Vendor limits.
- Two first attempts of one create that run at the same moment can both find no server and create two, because the
  panel does not refuse a repeated hostname. Later retries find the server.
- The marks live in the plugin store under `server:<record id>:vps:<vpsid>:suspended` and `:rebuilding`, and
  `server:<record id>:service:<service id>:create`. A terminate clears them.

## Vendor limits

- **Credentials in the query string.** The documented Admin API takes `adminapikey`, `adminapipass` and the signature
  `apikey` in the URL of every request, GET and POST alike; there is no header form. The plugin never logs an address,
  but the panel's own web server access log, and any proxy between the host and the panel, can record them. Keep the
  panel's access logs private and use a dedicated API pair for Hostpanel.
- **Signature.** `apikey` is eight random characters followed by the MD5 of the password and those characters, as the
  documented helpers make it. MD5 is the vendor's choice.
- **No labels or tags** on a server, so the service reference is kept in the host's plugin store, keyed by the hostname.
- **VNC console only.** `act=vnc` answers a VNC host, port and password for a VNC client, not a one time address a
  browser can open, so the console is the endpoint form of the SDK (no address, no expiry, the VNC password is the credential). It needs SDK 3.19.0 / host 0.12.0, the first release that shows the endpoint form, so `minHostVersion` is 0.12.0.
- **No safe root password reset.** The only documented call that sets the root password of an existing server is
  `act=managevps` with `editvps=1` and `rootpass`. The documentation says that call rebuilds settings it is not sent
  (VNC, ACPI, APIC, PAE and the boot firmware, `seabios` by default) to their defaults, which could switch off the console
  or leave a UEFI server unbootable. The reset answers `NotSupported`; a client sets a new password with a rebuild.
- **No separate power off.** The SDK has one stop operation; the plugin sends `action=stop`. `action=poweroff` is not
  reachable from the host.
- **No per server use figures.** Processor, memory and disk use are reported by `act=vps_stats` for the servers of the
  active node only; usage carries the sizes and the traffic and leaves the use figures out.
- **No location catalogue.** The plugin does not implement `IVirtualServerLocationPlugin` (SDK 3.19.0); the node is a setting and a
  product option.

## Assumptions to verify against a real panel

- `act=vs&vs_status=<id>` has no entry in `status` for an unknown id (rather than an `error`), and `1`/`0` mean running
  and stopped as documented.
- The answer of `act=addvs` carries the new id as `vs_info.vpsid` (the PHP sample reads `vs_info`; the page text says
  `vpsinfo`). An answer without it is thrown.
- `act=vs` (the listing) returns rows keyed by id with `vpsid`, `hostname`, `uid` and `ip`, an empty page as `[]` or
  `{}`, and pages from 1; `act=plans` pages from 0 (the table says 0, the sample uses 1; the plugin reads from 0 and keeps
  each plan once, so either works).
- A server row appears in `act=vs` as soon as `act=addvs` answers, so a retry after a lost answer finds it.
- Power actions, `suspend`, `unsuspend` and `delete` answer without an `error` on success.
- `act=rebuild` and `act=editvs` answer `done` on success.
- `act=tasks` filters by `vpsid`, `action=rebuildvs` and `status` (1, 2, -1) as the parameter table says, and a rebuild is
  listed under the action `rebuildvs`. The row's own `status` is not read: the documented sample shows a completed task
  with `status` `1`.
- `act=vsbandwidth&vm_ids=<id>` answers `used` and `limit` in megabytes, counted from the start of the month, for a server
  on any node.
- A wrong key or password is answered with an `error` member, not an HTML page.

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

Read `rules/` before changing anything. Releases are described in `rules/plugin.md`.

## Before the first release

- The listing icon is in place (`src/Innovayse.Hostpanel.Plugins.Virtualizor/assets/icon.svg`, the official mark from
  the vendor's website). Add the cover and the screenshots (`screenshots/*.webp` with SVG sources in `design/`) from the vendor's
  official brand assets, and the listing tests and packaging steps for them, as in the other plugin repositories.
- Run the plugin against a real panel and check every assumption above.
