# Changelog

## [Unreleased]

### Added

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
- A source that names what uses a shader but adds no pattern strips every variant on that platform (nothing draws with
  it there) instead of keeping everything; the summary and the report say so, and the "every variant was stripped"
  warning stays silent.
- The preview counts each graphics API of the active target separately. The report lists each platform's APIs, users,
  reasons to keep everything and whether it stripped everything.

### Changed

- "Import from Automatic" fills the shown selection from what Automatic keeps for its target (and graphics API).

## [0.1.1] - 2026-11-24

### Fixed

- The installer `.unitypackage` added the package template's OpenUPM scopes instead of ShaderWorks', so the package it
  added couldn't be resolved. It now adds exactly `com.saesentsessis.unity-shaderworks`.

## [0.1.0] - 2026-11-24

### Added

- **Shader variant stripping** (`Saesentsessis.Shaders.Stripping.Editor`), first used in Fuluma 0.1.0: keyword schemas
  with stable ids and former ids for renames, `IShaderStrippingSource` for packages, Automatic and Custom modes,
  excluded combinations, shader variant collections, a Burst variant count preview, a summary log line per shader and
  a JSON report per source in `Logs/ShaderStripping/`. Unrecognized variants are kept.
- Requires Unity 2022.3 or newer; dependencies on `com.unity.burst` 1.8.25, `com.unity.collections` 2.6.2 and
  `com.unity.mathematics` 1.3.3.
