# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.1] - 2026-12-04

### Added

- The listing icon: the official Virtualizor logo from the vendor's website, shipped as `assets/icon.svg` and named
  by `icon` in `plugin.json`, so the marketplace and the admin show it instead of the colour block.

## [1.0.0] - Unreleased

### Added

- First release: the Virtualizor virtual server plugin for Hostpanel, built on `Hostpanel.Sdk` 3.19.0 (host 0.12.0), through the
  Admin API of a panel the operator runs. It creates servers from a plan and an OS template, starts, stops, restarts,
  suspends, unsuspends and deletes them, rebuilds them with the root password the host chose, applies the resources of
  another plan, reports usage with the traffic of the month, lists plans, OS templates and the owner's servers, and
  tests the connection.
- A create is keyed on the hostname: the plugin records it in the plugin store before the create is sent, so a retry
  after a lost answer finds the server and answers `AlreadyApplied` instead of creating a second paid server.
- A rebuild records the newest rebuild task of the server before it is sent, so a retry after a lost answer reads the
  task list instead of erasing the disk a second time.
- The console is the VNC endpoint (`act=vnc&novnc=`: host, port, password) as `VirtualServerConsole.FromEndpoint`, and the `virtualServerConsole` capability is declared. Needs the next `Hostpanel.Sdk` release and a `minHostVersion` bump to the first host that shows the endpoint form.

### Not declared

- The root password reset answers `NotSupported`: the only documented call (`act=managevps`) resets VNC, ACPI and the
  boot firmware of the server to their defaults when they are not sent.
- Locations, snapshots, backups and the firewall are not implemented.
