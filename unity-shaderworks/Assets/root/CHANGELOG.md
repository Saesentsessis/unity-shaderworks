# Changelog

## [0.3.0] - 2027-01-01

### Added

- **Device filter lists** (new runtime assembly `Saesentsessis.Rendering.Devices`, inspector in
  `Saesentsessis.Rendering.Devices.Editor`): `DeviceFilterList<TRule, TValue>`, an asset of ordered rules that give a
  device a value or deny it (first match wins), with `Match`, a cached `MatchCurrent`, `IsDeniedHere`, a `Changed`
  event, `CollectErrors` (rules that can't work as written) and, for variant stripping, `CollectReachable` (the values
  a set of graphics APIs can reach). Rules (`DeviceRule<TValue>`, `IDeviceRule<TValue>`) hold their conditions by
  `[SerializeReference]`: `GraphicsApiCondition`, `TextCondition` (case-insensitive wildcard patterns: `*`, `?`,
  classes of characters and digit or letter ranges, `|`, `\` escapes) and `NumberCondition` (Android API level, shader
  level, graphics and system memory), plus any `IDeviceCondition` class of your own. `DeviceDescription` (from
  `SystemInfo`, or built by hand). Deny rules apply in players only; Apply Deny In Editor previews them, kept in the
  project's user settings, never in the asset.
- **BatchRendererGroup variants per shader:** Unity keeps the variants `BatchRendererGroup` draws with
  (`DOTS_INSTANCING_ON`) for every shader of a player or for none. The new page Project Settings > ShaderWorks >
  BatchRendererGroup keeps them for the shaders you tick, per build target, and strips the others. Packages ask for their
  shaders with `IBatchRendererGroupVariantSource`: those are kept unless you untick them or Unity's setting is Strip All.
  Off by default; while it is off, a build only warns if a package asks for variants that Unity strips. Unity's setting
  is switched for the time of the build only and not changed on disk. One log line and a report
  (`Logs/ShaderStripping/batch-renderer-group.json`) per build. Asset bundles still get what Unity's setting says.
- Documentation: guides for device filter lists and BatchRendererGroup variants.

## [0.2.2] - 2026-12-31

### Fixed

- **Changed stripping settings had no effect on incremental player builds:** Unity reused the last build's data, so the
  player kept its old variants (a variant newly kept in Custom mode was still missing) until something else in the player
  changed or a clean build was made. A player build after a change of stripping settings, listed shader variant
  collections, schemas or package versions now packs its data and strips again. Builds without such a change stay
  incremental; scripts-only builds never repack.

### Changed

- The package now names its exact minimum Unity version, 2022.3.20f1 (`unityRelease` in `package.json`).

## [0.2.1] - 2026-12-02

### Added

- **Preview per stage:** `StrippingPreview.StageCounts` counts each shader stage (vertex, fragment, then geometry, hull
  and domain where a pass has them) over the keywords that stage declares, so groups declared with
  `multi_compile_fragment` / `_vertex` multiply only their stage. `StageVariantCounts` (`Stage`, `Counts`). The settings
  page shows a line per stage under each preview. `Counts` is unchanged: one per combination of a pass's keywords.
  Per platform it shows what Unity declares there: on Vulkan and OpenGL ES 3 (2022.3) the vertex stage also declares
  fragment-only groups.

## [0.2.0] - 2026-11-29

### Added

- **GPU buffers** (new runtime assembly `Saesentsessis.Rendering.Buffers`): `GraphicsBufferWriter` (a locked region
  filled by a job and unlocked only after it completes), `GraphicsBufferRing` (one buffer written per frame, created
  from a `GraphicsBufferDescriptor`), `BufferRange`, `DirtyRange` and `ConstantBufferWindowLayout` /
  `ConstantBufferWindow` (constant buffers drawn from in aligned, fully backed windows).
- **GPU capabilities** (new runtime assembly `Saesentsessis.Rendering.Capabilities`): `GpuCapabilities` (graphics API,
  `GpuCapabilityFlags`, vertex-stage structured buffer inputs, constant buffer size and offset alignment; `Current`
  from `SystemInfo`), `SupportsStructuredBuffers`, `SupportsConstantBufferWindow`, the 16 KB and 64 KB window sizes,
  and `UrpPrefersConstantBuffers`.
- **Documentation** (`Documentation~/`): a guide with examples and a reference for each tool (Shader Variant
  Stripping, GPU Buffers, GPU Capabilities), linked from the README with a Key Types table.
- **Per-platform stripping:** rules are made once per shader and shader compiler platform of the build, and pass
  layouts are read per platform. `StrippingContext` gains `CompilerPlatform`, `GraphicsApis` (the build's graphics APIs
  that compile for it), `TargetName` and `ForPlatform`; sources are asked once per platform through the same
  `IShaderStrippingSource.CollectAutomaticPatterns`.
- `GraphicsApiPlatforms`: the compiler platform of each graphics API (Direct3D 11 and 12 share `D3D` until the Editor
  has `D3D12`; OpenGL ES 3 covers WebGL 2), the build's APIs per platform and the names per-target settings use.
- **Custom mode per platform:** `CustomSelection`, a default selection (`ShaderStrippingSettings.DefaultSelection`,
  stored in the 0.1 field) and overrides per build target and per graphics API (`AddOverride`, `FindOverride`,
  `RemoveOverride`, `SelectionFor`, `GetCustomPattern(schema, context)`). A new override starts as a copy of what it
  replaces. The settings page shows them as tabs, with an "Override for…" toggle per target and API.
- **Preview per platform:** the settings page counts each shader compiler platform separately, for the active target or,
  in Custom mode, the shown tab's target (and graphics API). `StrippingPreview` gains `Context` and `StripsEverything`.
- **Report per platform:** each shader's report lists every compiler platform with its graphics APIs, users, reason to
  keep everything and whether it stripped everything, under names that don't change between Editor versions.

### Changed

- A source that names what uses a shader but adds no pattern now strips every variant on that platform (nothing draws
  with it there) instead of keeping everything; the summary and the report say so, and no "every variant was stripped"
  warning is logged for it.
- The report's shader-level `keptEverythingBecause` lists `platform: reason` per platform; the "kept every variant"
  and "every variant was stripped" warnings are logged per platform.
- Stripping a snippet decides every variant before changing the list, and an error while stripping keeps the
  snippet's variants and logs a warning instead of escaping the build callback.
- The session follows the variants' build target (`ShaderCompilerData.buildTarget`) instead of the active one.
- "Import from Automatic" fills the shown selection from what Automatic keeps for its target (and graphics API),
  without counting variants; it is disabled on a tab whose target isn't installed or whose API isn't mapped.
- OpenGL ES 2 maps to its compiler platform; overrides of APIs the Editor doesn't map apply to the target's platforms
  without a mapped API.
- Preview sums saturate instead of wrapping; per-platform previews read every shader stage's keywords.
- **Faster preview counting:** passes up to 65,536 variants are enumerated incrementally (2–4× faster); larger passes are
  counted from their patterns (exact, microseconds for a handful of patterns at any variant count), falling back to
  enumeration when the patterns overlap into too many boxes. A pass that can be counted neither way (over ~67 million
  variants) is reported as too large to count instead of freezing the settings page.

## [0.1.1] - 2026-11-24

### Fixed

- The installer `.unitypackage` added the package template's OpenUPM scopes instead of ShaderWorks', so the package it
  added couldn't be resolved. It now adds exactly `com.saesentsessis.unity-shaderworks`.

## [0.1.0] - 2026-11-24

### Added

- **Shader variant stripping** (`Saesentsessis.Shaders.Stripping.Editor`): keyword schemas
  with stable ids and former ids for renames, `IShaderStrippingSource` for packages, Automatic and Custom modes,
  excluded combinations, shader variant collections, a Burst variant count preview, a summary log line per shader and
  a JSON report per source in `Logs/ShaderStripping/`. Unrecognized variants are kept.
- Requires Unity 2022.3 or newer; dependencies on `com.unity.burst` 1.8.25, `com.unity.collections` 2.6.2 and
  `com.unity.mathematics` 1.3.3.
