# ShaderWorks

[![OpenUPM](https://img.shields.io/npm/v/com.saesentsessis.unity-shaderworks?label=OpenUPM&registry_uri=https://package.openupm.com&labelColor=333A41 'OpenUPM package')](https://openupm.com/packages/com.saesentsessis.unity-shaderworks/)
[![Releases](https://img.shields.io/github/release/Saesentsessis/unity-shaderworks.svg)](https://github.com/Saesentsessis/unity-shaderworks/releases)
[![License](https://img.shields.io/github/license/Saesentsessis/unity-shaderworks?label=License&labelColor=333A41)](https://github.com/Saesentsessis/unity-shaderworks/blob/main/LICENSE)

Shader and GPU tools for Unity: editor tooling such as shader variant stripping, and runtime helpers for GPU buffers,
device capabilities and per-device rules. Each tool is its own assembly, so a package takes only what it uses.

## Tools

### Shader variant stripping

Assembly `Saesentsessis.Shaders.Stripping.Editor`, namespace `Saesentsessis.Shaders.Stripping`.

Strips a package's shader variants in player builds, driven by keyword schemas the package describes. It is a
framework for package authors: a package implements `IShaderStrippingSource` (its shaders' keyword schemas, its
settings, and what its features use), and the stripper only ever touches the shaders of those schemas
([BatchRendererGroup variants](#batchrenderergroup-variants) are the one exception, if you turn it on).

- **Per platform**: rules are made once per shader compiler platform of the build (Vulkan, OpenGL ES 3, Direct3D,
  Metal…), so a source can keep different variants per graphics API (`StrippingContext.CompilerPlatform`,
  `StrippingContext.GraphicsApis`).
- **Automatic** mode keeps the variants the build's features use (the source reports one keep pattern per feature),
  plus every variant listed in shader variant collections. A source that reports nothing keeps everything; a source
  that names its features but reports no pattern for a platform strips everything there (they draw nothing on it).
- **Custom** mode keeps the ticked values of every keyword group: a default selection, plus optional overrides per
  build target and per graphics API inside a target, like Unity's per-platform settings. The most specific one applies;
  a compiler platform shared by two overridden APIs (Direct3D 11 and 12 before Unity 6000.7) keeps both selections'
  values.
- **Excluded combinations** apply in both modes and on every platform: every variant with all of an entry's picked
  values is stripped.
- **Preview**: how many variants a build keeps, per shader compiler platform and per shader stage (a
  `multi_compile_fragment` group multiplies only the fragment stage), without building: for the active target, or the
  shown Custom tab's target (Burst jobs count them: small passes one by one, large ones from their patterns).
- **Logs and reports**: one summary line per shader per build, and a JSON report per source in
  `Logs/ShaderStripping/<source id>.json`, with each platform's rules.
- Settings (`ShaderStrippingSettings`) are serializable and drawn by `ShaderStrippingSettingsGui`, so a package can
  put them on its own Project Settings page.

Stripping only affects player and asset bundle builds; the Editor always has every variant. Anything the stripper
doesn't recognize is kept (it fails open).

Guide and examples: [Shader Variant Stripping](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/ShaderVariantStripping.md).

### BatchRendererGroup variants

Same assembly as shader variant stripping.

`BatchRendererGroup` draws nothing in a player without its own shader variants (`DOTS_INSTANCING_ON`), and Unity keeps them
for every shader or for none. With **Project Settings > ShaderWorks > BatchRendererGroup** you choose per shader and build
target. Packages can ask for their shaders (`IBatchRendererGroupVariantSource`); your own choice always comes first.

- Off by default: builds then do what Unity's setting says.
- Works with Unity's setting on Keep All too, to drop shaders that are never drawn like that.
- One log line and a JSON report per build say what was kept and why.

> [!TIP]
> **Packages you install can ask for BatchRendererGroup variants, and those are kept automatically** once this is on. Every
> kept variant makes the build larger and stays in memory. Look through the page before you build, and untick the shaders
> of parts you don't use.

Guide: [BatchRendererGroup Variants](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/BatchRendererGroupVariants.md).

### GPU buffers

Assembly `Saesentsessis.Rendering.Buffers`, namespace `Saesentsessis.Rendering.Buffers` (runtime).

Helpers for filling `GraphicsBuffer`s from jobs without stalls or per-frame allocations.

- `GraphicsBufferWriter`: one buffer plus the write still in flight into it. It locks a region
  (`LockBufferForWrite`), lets a job fill it (or schedules a Burst copy from a `NativeArray`), and unlocks only after
  that job completes, so the driver never gets a region a worker is still writing.
- `GraphicsBufferRing`: a rotation of identical buffers, one written per frame, so the CPU never writes the buffer the
  GPU is still reading. Three buffers cover the usual one-to-two frame depth. Created from a `GraphicsBufferDescriptor`
  (target, usage, count, stride).
- `BufferRange` and `DirtyRange`: a run of elements, and the changed elements of a buffer as one interval for a single
  `SetData`.
- `ConstantBufferWindowLayout`: drawing from a constant buffer larger than one binding, in fixed-size windows at
  aligned offsets (`MaterialPropertyBlock.SetConstantBuffer`). It returns each window's offset, the first item's row in
  it and how many items fit, and sizes the buffer so every window is fully backed.

Guide and examples: [GPU Buffers](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/GpuBuffers.md).

### GPU capabilities

Assembly `Saesentsessis.Rendering.Capabilities`, namespace `Saesentsessis.Rendering.Capabilities` (runtime).

- `GpuCapabilities`: what a device can do with per-instance data, read from `SystemInfo` (`Current`) or built by hand
  in tests: the graphics API, instancing / compute shader / constant buffer binding support (`GpuCapabilityFlags`),
  vertex-stage structured buffer inputs, the largest constant buffer binding and its offset alignment.
- `SupportsStructuredBuffers(vertexBuffers)` and `SupportsConstantBufferWindow(windowBytes)`, with the 16 KB (OpenGL
  ES 3.0 minimum) and 64 KB window sizes.
- `UrpPrefersConstantBuffers(deviceType)`: the graphics APIs where URP 17 feeds its own light data through constant
  buffers rather than structured buffers (OpenGL ES 3, OpenGL Core, Switch).

Guide and examples: [GPU Capabilities](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/GpuCapabilities.md).

### Device filter lists

Assemblies `Saesentsessis.Rendering.Devices` (runtime) and `Saesentsessis.Rendering.Devices.Editor`, namespace
`Saesentsessis.Rendering.Devices`.

- `DeviceFilterList<TRule, TValue>`: an asset of ordered rules that pick a value per device or deny it, in the spirit
  of Unity's Vulkan device filter lists. The first rule whose conditions all hold decides; exceptions go above the
  rule they except.
- Conditions on the graphics API, the GPU vendor, name and driver version, the device model (case-insensitive
  wildcard patterns: `Adreno (TM) 6[0-9][0-9]`), the Android API level, shader level and memory. Your own
  `IDeviceCondition` classes appear in the inspector's Add Condition menu.
- Deny rules apply in players only, with a per-machine toggle to preview them in the Editor.
- `CollectReachable`: the values a build's graphics APIs can reach, so variant stripping keeps exactly those.

Guide and examples: [Device Filter Lists](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/DeviceFilterLists.md).

## Key Types

| Type | Description | Documentation |
|------|-------------|---------------|
| `IShaderStrippingSource` | What a package implements: its shaders' keyword schemas, its settings, and the variants its features use per graphics API. | [Shader Variant Stripping](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/ShaderVariantStripping.md) |
| `ShaderKeywordSchema` | One shader's keyword groups and values, with stable ids and former ids for renames. | [Shader Variant Stripping](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/ShaderVariantStripping.md#2-the-schema) |
| `ShaderStrippingSettings` | The package's stripping settings: mode, Custom selections per target and graphics API, exclusions, logs and reports. | [Shader Variant Stripping](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/ShaderVariantStripping.md#custom-mode) |
| `ShaderStrippingSettingsGui` | Draws the settings on the package's own Project Settings page, with a preview per shader compiler platform and stage. | [Shader Variant Stripping](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/ShaderVariantStripping.md#6-the-project-settings-page) |
| `IBatchRendererGroupVariantSource` | How a package asks for the BatchRendererGroup variants of the shaders it draws with. | [BatchRendererGroup Variants](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/BatchRendererGroupVariants.md#for-package-authors) |
| `GraphicsBufferWriter` | One graphics buffer plus the job writing into its locked region; unlocks only after the job completes. | [GPU Buffers](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/GpuBuffers.md) |
| `GraphicsBufferRing` | A rotation of buffers, one written per frame, so the CPU never writes what the GPU is reading. | [GPU Buffers](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/GpuBuffers.md#example-per-frame-data-from-a-job) |
| `DirtyRange` | The changed elements of a buffer as one interval, for a single `SetData`. | [GPU Buffers](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/GpuBuffers.md#example-uploading-changed-elements) |
| `ConstantBufferWindowLayout` | Draws from a constant buffer larger than one binding, in aligned, fully backed windows. | [GPU Buffers](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/GpuBuffers.md#example-constant-buffer-windows) |
| `GpuCapabilities` | What a device can do with per-instance data: instancing, structured buffers in vertex shaders, constant buffer windows. | [GPU Capabilities](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/GpuCapabilities.md) |
| `DeviceFilterList<TRule, TValue>` | Ordered device rules: the first match gives the device a value or denies it; `CollectReachable` for stripping. | [Device Filter Lists](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/DeviceFilterLists.md) |
| `DeviceRule<TValue>` | A rule: a name, Use Value or Deny, and conditions held by `[SerializeReference]`. | [Device Filter Lists](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/DeviceFilterLists.md#example-rules-from-code-and-tests) |
| `IDeviceCondition` | One test on a device; built in: `GraphicsApiCondition`, `TextCondition` (wildcards), `NumberCondition`. | [Device Filter Lists](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/DeviceFilterLists.md#overview) |
| `DeviceDescription` | A device's graphics API, GPU and model strings and numbers, from `SystemInfo` or built by hand. | [Device Filter Lists](https://github.com/Saesentsessis/unity-shaderworks/blob/main/unity-shaderworks/Assets/root/Documentation~/DeviceFilterLists.md#devicedescription) |

## Requirements

- Unity **2022.3.20f1** or newer
- [`com.unity.burst`](https://docs.unity3d.com/Packages/com.unity.burst@latest) **1.8.25** or newer
- [`com.unity.collections`](https://docs.unity3d.com/Packages/com.unity.collections@latest) **2.6.2** or newer
- [`com.unity.mathematics`](https://docs.unity3d.com/Packages/com.unity.mathematics@latest) **1.3.3** or newer

## Installation

### Method 1: OpenUPM (Recommended)

You can install this package via the [OpenUPM](https://openupm.com/) CLI:

```bash
openupm add com.saesentsessis.unity-shaderworks
```

Or manually add the scoped registry to your `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.saesentsessis.unity-shaderworks": "0.2.2"
  },
  "scopedRegistries": [
    {
      "name": "OpenUPM",
      "url": "https://package.openupm.com",
      "scopes": [
        "com.saesentsessis"
      ]
    }
  ]
}
```

### Method 2: Unity package installer

1. Download the latest `.unitypackage` from [GitHub Releases page](https://github.com/Saesentsessis/unity-shaderworks/releases).
   - _Direct Link:_ [ShaderWorks-Installer.unitypackage](https://github.com/Saesentsessis/unity-shaderworks/releases/download/0.2.2/ShaderWorks-Installer.unitypackage)
2. Import the downloaded package into your Unity project.
3. The installer will automatically configure OpenUPM in your `manifest.json` file and install the package dependencies.

### Method 3: Install via Git URL

1. Open Unity and navigate to `Window` -> `Package Manager`.
2. Click on the `+` icon in the top left corner and select `Add package from git URL...`.
3. ```
   https://github.com/Saesentsessis/unity-shaderworks.git?path=unity-shaderworks/Assets/root
   ```
4. Click Add.

You can specify exact release version of this package like this:

```
https://github.com/Saesentsessis/unity-shaderworks.git?path=unity-shaderworks/Assets/root#0.2.2
```

## Used by

- [Fuluma](https://github.com/Saesentsessis/Fuluma): fake volumetric lights for URP; uses the variant stripping, the GPU
  buffers and the GPU capabilities.

## License

Licensed under the [MIT License](LICENSE).
