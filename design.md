# Patchbay.Eiscp

An Akka.Streams-based .NET client for the **eISCP** (Ethernet Integra Serial Communication Protocol) used by Onkyo, Integra, and Pioneer AV receivers.

Sibling library to `Patchbay.Modbus`, `Patchbay.Mqtt`, `Patchbay.Http`, and the Loxone client. Same architectural philosophy: framed wire protocol → `BidiFlow` over a transport → strongly-typed command/event model on top.

---

## Protocol summary

- **Transport:** TCP, port **60128** (default)
- **Discovery:** UDP broadcast on the same port with an `ECN` query
- **Frame format:**
  - 4 bytes magic: `ISCP`
  - 4 bytes header size (big-endian, always `0x00000010`)
  - 4 bytes data size (big-endian)
  - 1 byte version (`0x01`)
  - 3 bytes reserved (`0x00 0x00 0x00`)
  - N bytes ASCII body, shape: `!1<CMD><PARAM>\r` (or `\r\n` / `\x1a` depending on receiver/model)
- **Commands:** 3-letter code + parameter. E.g. `MVL32` = set master volume to 0x32 (= 50 decimal).
- **Query suffix:** `QSTN` instead of a parameter, e.g. `MVLQSTN` asks for current volume.
- **No auth, no keepalive required.** TCP keepalive at the OS level is enough.
- **One TCP connection at a time** — the receiver enforces this.

Reference command catalog: [`eiscp-commands.yaml`](https://github.com/miracle2k/onkyo-eiscp/blob/master/eiscp-commands.yaml) from the Python `onkyo-eiscp` project. ~3000 lines covering every command, parameter, and per-model compatibility flag. This is the canonical source — we consume it at build time via a code generator.

---

## Design principles

- **Vertical slicing.** Folders group by feature/capability, not by technical layer. No `Services/`, `Repositories/`, `Models/` bullshit-bingo folders. A feature owns its types, its tests, and its docs.
- **Microsoft-style namespacing.** Namespaces match the layout `Microsoft.Extensions.*` libraries use: one root namespace per assembly, sub-namespaces only when a feature genuinely warrants it. File location ↔ namespace ↔ feature.
- **Public API is small.** Most types are `internal`. The library surface area is `IOnkyoClientFactory`, `IOnkyoConnection`, the generated command/event types, and the DI extension method. Nothing else.
- **Generated code is invisible to consumers.** Nobody pulls YamlDotNet transitively. Generator output is plain C# compiled into `Patchbay.Eiscp`.

---

## Architecture

### The bidirectional shape

eISCP is a long-lived TCP connection with framed messages flowing both ways:

- **Outbound:** commands (`MVL32`, `PWR01`, …)
- **Inbound:** a mix of:
  - responses to our queries
  - unsolicited status updates (when the user touches the remote, front panel, or another connected app changes state)

Classic `BidiFlow` shape:

```
Source<OnkyoCommand> ──┐                                 ┌── Source<OnkyoEvent>
                       ├── BidiFlow over Tcp.OutgoingConnection
Sink<OnkyoCommand> ────┘                                 └── Sink<OnkyoEvent>
```

The `BidiFlow` wraps the framing codec; the TCP connection is what it runs against.

### Framing

Frame structure is fixed-header with a length field at offset 8. `Akka.Streams.IO.Framing.LengthField` handles it natively — no custom `GraphStage` required.

```csharp
internal static Flow<ByteString, OnkyoMessage, NotUsed> Decoder =>
    Framing.LengthField(
            fieldLength: 4,
            fieldOffset: 8,
            maximumFrameLength: 1024,
            byteOrder: ByteOrder.BigEndian)
        .Select(ParseFrame);
```

The encoder side is a `Select` that prepends the 16-byte header to the ASCII body and appends the terminator.

### Connection factory pattern

Same pattern as the Loxone client — keep imperative connection lifecycle out of the graph. Even though there's no auth handshake, the factory still earns its keep because:

1. **Discovery** — `IOnkyoClientFactory.DiscoverAsync()` does the UDP broadcast and returns endpoints.
2. **The one-connection-at-a-time constraint** — we want a single shared `BidiFlow` materialization with multiple producers/consumers feeding into it. The factory hands out `Source`/`Sink` pairs backed by `MergeHub` and `BroadcastHub`.

```csharp
public interface IOnkyoClientFactory
{
    Task<IReadOnlyList<OnkyoEndpoint>> DiscoverAsync(
        TimeSpan timeout,
        CancellationToken ct);

    Task<IOnkyoConnection> ConnectAsync(
        OnkyoEndpoint endpoint,
        CancellationToken ct);
}

public interface IOnkyoConnection : IAsyncDisposable
{
    OnkyoEndpoint Endpoint { get; }

    /// Sink that accepts commands. Multiple feature modules can feed it
    /// independently — MergeHub-backed.
    Sink<IOnkyoCommand, NotUsed> Commands { get; }

    /// Source of all events flowing from the receiver. Multiple subscribers
    /// can attach independently — BroadcastHub-backed.
    Source<IOnkyoEvent, NotUsed> Events { get; }
}
```

### Reconnection

`RestartFlow.WithBackoff` wrapping the `Tcp.OutgoingConnection` flow. On reconnect, re-issue the initial-state query commands:

- `PWRQSTN` — power state
- `MVLQSTN` — master volume
- `AMTQSTN` — mute
- `SLIQSTN` — input selector
- `LMDQSTN` — listening mode

eISCP has no explicit subscribe mechanism — once connected, status updates flow naturally whenever state changes. We just need to query current state on connect to populate.

### Response correlation (fuzzy)

Unlike Loxone (where commands have UUIDs), eISCP responses are indistinguishable from unsolicited updates. If we send `MVLQSTN` and someone bumps the volume on the remote at the same moment, we can't strictly tell which `MVL` frame is "ours".

**For most use cases this doesn't matter** — we treat every `MVL` message as "current volume is N" and react.

For commands where request/response semantics are wanted, provide an opt-in helper:

```csharp
Task<IOnkyoEvent> SendAndAwaitAsync(
    IOnkyoCommand cmd,
    Func<IOnkyoEvent, bool> match,
    TimeSpan timeout);
```

Implemented as a `Sink` over `Events` that completes on the first matching event or times out.

---

## Solution layout

Vertical slicing throughout. Each top-level folder under `Patchbay.Eiscp/` is a **feature** owned end-to-end: its types, its internals, its tests in the mirror location.

```
Patchbay.Eiscp.sln
├── src/
│   ├── Patchbay.Eiscp/
│   │   ├── Patchbay.Eiscp.csproj
│   │   ├── Framing/                      # feature: wire format
│   │   │   ├── OnkyoMessage.cs
│   │   │   ├── EiscpDecoder.cs
│   │   │   └── EiscpEncoder.cs
│   │   ├── Connection/                   # feature: TCP + hubs + lifecycle
│   │   │   ├── IOnkyoConnection.cs
│   │   │   ├── IOnkyoClientFactory.cs
│   │   │   ├── OnkyoClientFactory.cs
│   │   │   ├── OnkyoConnection.cs
│   │   │   ├── OnkyoEndpoint.cs
│   │   │   └── Reconnect.cs              # RestartFlow config + initial-state queries
│   │   ├── Discovery/                    # feature: UDP broadcast find-receivers
│   │   │   └── EiscpDiscovery.cs
│   │   ├── Commands/                     # feature: command abstractions + generated
│   │   │   ├── IOnkyoCommand.cs
│   │   │   ├── RawOnkyoCommand.cs        # escape hatch
│   │   │   └── (generated files merged in by MSBuild)
│   │   ├── Events/                       # feature: event abstractions + generated
│   │   │   ├── IOnkyoEvent.cs
│   │   │   ├── RawOnkyoEvent.cs          # escape hatch
│   │   │   ├── OnkyoEventParser.cs       # partial — generator extends it
│   │   │   └── (generated files merged in by MSBuild)
│   │   ├── RequestResponse/              # feature: SendAndAwaitAsync helper
│   │   │   └── OnkyoConnectionExtensions.cs
│   │   └── DependencyInjection/          # feature: AddPatchbayEiscp()
│   │       └── PatchbayEiscpServiceCollectionExtensions.cs
│   │
│   └── Patchbay.Eiscp.Generator/
│       ├── Patchbay.Eiscp.Generator.csproj
│       ├── Program.cs                    # CLI entrypoint — `fetch` and `generate` verbs
│       ├── Fetching/                     # feature: pull YAML from upstream, verify hash
│       │   ├── YamlFetcher.cs
│       │   ├── Lockfile.cs
│       │   └── eiscp-commands.lock.json  # checked in: { commit, sha256, source }
│       ├── Reading/                      # feature: parse YAML → spec
│       │   ├── YamlReader.cs
│       │   └── CommandSpec.cs
│       ├── Commands/                     # feature: emit command types
│       │   └── CommandEmitter.cs
│       ├── Events/                       # feature: emit event types
│       │   └── EventEmitter.cs
│       ├── Enums/                        # feature: emit enums for enumerated params
│       │   └── EnumEmitter.cs
│       └── Dispatch/                     # feature: emit central event parser
│           └── ParserEmitter.cs
│
└── test/
    ├── Patchbay.Eiscp.Tests/
    │   ├── Framing/                      # tests live next to feature
    │   │   └── EiscpDecoderTests.cs
    │   ├── Connection/
    │   │   └── OnkyoConnectionTests.cs
    │   ├── Discovery/
    │   │   └── EiscpDiscoveryTests.cs
    │   └── RequestResponse/
    │       └── SendAndAwaitTests.cs
    └── Patchbay.Eiscp.Generator.Tests/
        ├── Fetching/
        │   └── LockfileTests.cs
        ├── Reading/
        │   └── YamlReaderTests.cs
        ├── Commands/
        │   └── CommandEmitterTests.cs
        └── EndToEnd/
            └── SnapshotTests.cs           # full pipeline, Verify.NET
```

### Namespace policy

Following the `Microsoft.Extensions.*` style: namespace = assembly root + feature folder, no deeper unless a feature *genuinely* subdivides.

```csharp
// File: src/Patchbay.Eiscp/Framing/EiscpDecoder.cs
namespace Patchbay.Eiscp.Framing;

// File: src/Patchbay.Eiscp/Connection/OnkyoConnection.cs
namespace Patchbay.Eiscp.Connection;

// File: src/Patchbay.Eiscp/DependencyInjection/PatchbayEiscpServiceCollectionExtensions.cs
namespace Microsoft.Extensions.DependencyInjection;  // by convention — DI extensions go here so they show up on IServiceCollection without an extra using
```

The DI namespace deliberately lives under `Microsoft.Extensions.DependencyInjection`, matching the convention every Microsoft library uses for its `AddX()` extension methods.

---

## The generator project

`Patchbay.Eiscp.Generator` is a standard .NET console app, not a Roslyn source generator. Rationale:

- Full freedom to depend on YamlDotNet (Roslyn source generators can't take arbitrary NuGet deps without pain)
- Trivial to debug — just run the EXE
- Easy unit-testable — pure function over `(yamlPath, outputDir)`
- Can migrate to `IIncrementalGenerator` later if live IntelliSense on YAML edits ever becomes valuable

The generator has a small CLI with two verbs:

- **`fetch`** — downloads `eiscp-commands.yaml` from the pinned commit in `eiscp-commands.lock.json`, verifies its SHA256, writes it to a deterministic path.
- **`generate`** — reads the YAML, emits `.g.cs` files into the specified output directory.

Plus one developer-only verb:

- **`update`** — fetches `master` from upstream, computes the new SHA256, rewrites the lockfile. Used intentionally when you want to pick up upstream YAML changes; the diff in the lockfile is what reviewers look at in the PR.

```bash
# Day-to-day — happens automatically as part of the build
dotnet run --project src/Patchbay.Eiscp.Generator -- fetch
dotnet run --project src/Patchbay.Eiscp.Generator -- generate ./obj/generated

# When you want to update to latest upstream
dotnet run --project src/Patchbay.Eiscp.Generator -- update
```

The generated files end up in `obj/generated/` and become part of the `Patchbay.Eiscp` compilation via a `<Compile Include>` glob set up in the `BeforeTargets="CoreCompile"` chain.

### Lockfile format

```json
{
  "source": "https://raw.githubusercontent.com/miracle2k/onkyo-eiscp/{commit}/eiscp-commands.yaml",
  "commit": "abc123def456…",
  "sha256": "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
  "fetched": "2026-05-24"
}
```

Checked into source control. The YAML itself is **not** — it's a build artifact, fetched on demand from the pinned commit. This gives reproducible builds (everyone on every machine uses the same input) and makes upstream updates explicit (lockfile diff in the PR).

### Fetch behavior

- `fetch` is **idempotent**. If the YAML already exists at the expected path *and* its SHA256 matches the lockfile, it's a no-op. Otherwise it downloads, verifies, writes.
- Download target lives outside source control — `$(IntermediateOutputPath)eiscp-commands.yaml` (so under `obj/`, automatically gitignored).
- Network failure during `fetch` is a hard error with a clear message ("can't reach github.com — are you offline?"). No silent fallbacks.
- SHA256 mismatch is a hard error too. Either the lockfile is wrong or someone tampered with the download.

### MSBuild wiring (in `Patchbay.Eiscp.csproj`)

The library project chains two generator invocations before `CoreCompile`: first `fetch`, then `generate`.

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <GeneratorDir>$(MSBuildThisFileDirectory)..\Patchbay.Eiscp.Generator</GeneratorDir>
    <GeneratorProject>$(GeneratorDir)\Patchbay.Eiscp.Generator.csproj</GeneratorProject>
    <LockfilePath>$(GeneratorDir)\Fetching\eiscp-commands.lock.json</LockfilePath>
    <EiscpYamlPath>$(IntermediateOutputPath)eiscp-commands.yaml</EiscpYamlPath>
    <GeneratedSourcesDir>$(IntermediateOutputPath)generated</GeneratedSourcesDir>
  </PropertyGroup>

  <!-- Build the generator first; do not reference its DLL at runtime -->
  <ItemGroup>
    <ProjectReference Include="$(GeneratorProject)"
                      ReferenceOutputAssembly="false"
                      Private="false"
                      OutputItemType="GeneratorTool" />
  </ItemGroup>

  <!-- Step 1: fetch the YAML if missing/stale -->
  <Target Name="FetchEiscpYaml"
          BeforeTargets="CoreCompile"
          Inputs="$(LockfilePath);@(GeneratorTool)"
          Outputs="$(EiscpYamlPath)">
    <Exec Command="dotnet run --project &quot;$(GeneratorProject)&quot; --no-build -- fetch --lockfile &quot;$(LockfilePath)&quot; --output &quot;$(EiscpYamlPath)&quot;" />
  </Target>

  <!-- Step 2: generate C# from the YAML -->
  <Target Name="RunEiscpGenerator"
          BeforeTargets="CoreCompile"
          DependsOnTargets="FetchEiscpYaml"
          Inputs="$(EiscpYamlPath);@(GeneratorTool)"
          Outputs="$(GeneratedSourcesDir)\.generated.marker">
    <MakeDir Directories="$(GeneratedSourcesDir)" />
    <Exec Command="dotnet run --project &quot;$(GeneratorProject)&quot; --no-build -- generate --yaml &quot;$(EiscpYamlPath)&quot; --output &quot;$(GeneratedSourcesDir)&quot;" />
    <Touch Files="$(GeneratedSourcesDir)\.generated.marker" AlwaysCreate="true" />
  </Target>

  <!-- Step 3: include generated files in the compilation -->
  <Target Name="IncludeGeneratedSources"
          BeforeTargets="CoreCompile"
          DependsOnTargets="RunEiscpGenerator">
    <ItemGroup>
      <Compile Include="$(GeneratedSourcesDir)\**\*.cs" />
    </ItemGroup>
  </Target>

</Project>
```

Key flags:

- `ReferenceOutputAssembly="false"` — generator DLL is *not* a runtime dep of `Patchbay.Eiscp`. Consumers don't pull YamlDotNet (or `HttpClient` plumbing) transitively.
- `Inputs`/`Outputs` on each target — incremental build. Fetch re-runs only when the lockfile changes; generation re-runs only when the YAML changes.
- `.generated.marker` file — MSBuild's incremental check needs a concrete output file. Marker is the cheapest way.
- `--no-build` in the Exec — the `ProjectReference` already built the generator; don't re-build inside the build.

### CI verification

CI runs a `verify-lockfile` step before build that calls `fetch` against the checked-in lockfile and asserts success. This catches:

- Lockfile pointing at a commit that's been force-pushed away
- SHA256 in the lockfile not matching what GitHub serves
- Network issues in the CI environment (so you catch them in CI rather than in production builds)

This deliberately runs the *real* fetch — not a mock — because the whole point is to verify the upstream is still reachable and unchanged.

### `.gitignore`

```
**/obj/generated/
**/obj/eiscp-commands.yaml
```

Both the generated `.cs` files and the fetched YAML live under `obj/`, so they're already gitignored — but listing them explicitly makes intent obvious.

### Manual generation (offline preview)

For development ergonomics while iterating on emitters:

```bash
# Fetch once
dotnet run --project src/Patchbay.Eiscp.Generator -- fetch \
  --lockfile src/Patchbay.Eiscp.Generator/Fetching/eiscp-commands.lock.json \
  --output ./tmp/eiscp-commands.yaml

# Generate as many times as you want, no network needed
dotnet run --project src/Patchbay.Eiscp.Generator -- generate \
  --yaml ./tmp/eiscp-commands.yaml \
  --output ./tmp/generated
```

Lets you eyeball generator output without rebuilding the library, and without re-fetching.

Lets you eyeball generator output without a full library rebuild while iterating on emitters.

### Build-order gotcha

On the *very first* build after a clean checkout, IDEs (VS, Rider) occasionally try to compile `Patchbay.Eiscp` before the generator project's DLL exists. A second build fixes it. Worth knowing but not worth working around until it actually bites.

---

## Generator output shape

Two layers of API, both emitted from the YAML.

### Layer 1 — raw (hand-written, in `Commands/` and `Events/`)

Always-available escape hatch:

```csharp
new RawOnkyoCommand("MVL", "32")
```

Used internally by the framing decoder when an incoming message doesn't match a known generated event type. Never disappears; consumers can fall back to it for commands the generator missed.

### Layer 2 — strongly-typed (generated)

Generator emits one file per command into `obj/generated/Commands/` and `obj/generated/Events/`:

```csharp
// Generated from: MVL command in main zone
namespace Patchbay.Eiscp.Commands;

/// <summary>
/// Master Volume — sets the main-zone master volume level.
/// Supported on: TX-NR*, Integra DTR-*
/// </summary>
public sealed record SetMasterVolume(int Level) : IOnkyoCommand
{
    public string Code => "MVL";
    public string Parameter => Level.ToString("X2", CultureInfo.InvariantCulture);
}

public sealed record MasterVolumeQuery : IOnkyoCommand
{
    public string Code => "MVL";
    public string Parameter => "QSTN";
}
```

```csharp
// Generated from: MVL events
namespace Patchbay.Eiscp.Events;

public sealed record MasterVolumeChanged(int Level) : IOnkyoEvent
{
    internal static bool TryParse(OnkyoMessage msg, out MasterVolumeChanged? evt)
    {
        if (msg.Code != "MVL" ||
            !int.TryParse(msg.Parameter, NumberStyles.HexNumber,
                CultureInfo.InvariantCulture, out var v))
        {
            evt = null;
            return false;
        }
        evt = new MasterVolumeChanged(v);
        return true;
    }
}
```

Plus one central dispatch file:

```csharp
// Generated
namespace Patchbay.Eiscp.Events;

internal static partial class OnkyoEventParser
{
    public static IOnkyoEvent Parse(OnkyoMessage msg) => msg.Code switch
    {
        "MVL" when MasterVolumeChanged.TryParse(msg, out var e) => e!,
        "PWR" when PowerStateChanged.TryParse(msg, out var e) => e!,
        // … one arm per command
        _ => new RawOnkyoEvent(msg.Code, msg.Parameter)
    };
}
```

### Patterns the generator follows

- **Records for everything.** Value equality is free, pattern matching is clean, deduplication on the event stream is trivial.
- **One pair per command.** `SetX` (outbound) + `XChanged` (inbound). Same wire code, opposite directions. Emitted from a single YAML entry.
- **Enums for enumerated parameters.** Input selectors, listening modes, etc. Each enum value carries a `[Description]` attribute with the human-readable name from the YAML — useful for logging and CLI tools.
- **`InternalsVisibleTo` on `TryParse`** so the central dispatch can call it but consumers can't trip over half-finished parses.
- **Zone variants share an interface.** `MVL` (main) and `ZVL` (zone 2) both implement `IVolumeCommand` so consumers can write zone-generic code.

---

## Testing strategy

Two tiers in `Patchbay.Eiscp.Generator.Tests`:

**Unit tests** on emitter classes — given a parsed `CommandSpec`, does `CommandEmitter` produce the expected string? Plain string-equals tests, no MSBuild involved.

**Snapshot tests** on the full pipeline — feed the real YAML in, run the full generator, compare output tree against checked-in snapshots. [Verify.NET](https://github.com/VerifyTests/Verify) does this well; when you intentionally change emit logic, you accept the new snapshot in one command and the diff in the PR is exactly the generated code change.

`Patchbay.Eiscp.Tests` tests the runtime library against a fake `Tcp.OutgoingConnection` flow — feed in pre-baked `ByteString` frames, assert the typed events that come out.

---

## Open questions / decisions to make first

1. **Frame terminator handling.** Different firmware versions use `\r`, `\r\n`, or `\x1a`. The decoder reads via length field so this doesn't strictly matter inbound, but the encoder needs to pick one. Default to `\r\n`; make it configurable per `OnkyoEndpoint`.
2. **Per-model gating.** The YAML has compatibility flags per command per model. Enforce at compile time (huge generic explosion) or at runtime with a warning channel? Lean toward runtime — keeps the generated API flat.
3. **Zone modeling.** The generator should emit an `IZone` abstraction so consumers can write zone-generic code. Need to decide if zone is a type parameter or a property.
4. **Akka.NET vs. just Akka.Streams.** Decide whether `Patchbay.Eiscp` takes an `ActorSystem` dependency or only `IMaterializer`. Match whatever `Patchbay.Modbus` does.

---

## Things explicitly out of scope (v1)

- Serial (RS-232) ISCP support. Adds a transport abstraction layer we don't need yet.
- Cover art retrieval (`NJA` command returns image data in BMP chunks — separate feature).
- The Onkyo cloud API used by newer "Onkyo Controller" apps — different protocol entirely.

---

## Naming notes

`Patchbay.Eiscp` chosen over `Patchbay.Onkyo` because eISCP is the actual protocol and is shared by Onkyo, Integra, and Pioneer receivers. Naming after the protocol (like `Patchbay.Modbus`, `Patchbay.Mqtt`) keeps scoping honest and consistent with the rest of the family.