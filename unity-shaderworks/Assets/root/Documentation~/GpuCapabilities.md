# GPU Capabilities

Assembly `Saesentsessis.Rendering.Capabilities` (runtime), namespace `Saesentsessis.Rendering.Capabilities`

What a device can do with per-instance data, as one value: the graphics API, whether it supports instancing, compute
shaders and binding constant buffers at offsets, how many structured buffers a vertex shader may read, and its
constant buffer limits. Use it to pick between structured buffers and constant buffer windows (see
[GPU Buffers](GpuBuffers.md)), and build it by hand to test that choice for devices you don't have.

## Overview

- **`GpuCapabilities.Current`** reads `SystemInfo` each time it is called; keep the value rather than reading it per
  frame. It doesn't change while a player runs.
- **Flags** (`GpuCapabilityFlags`): `Instancing`, `ComputeShaders` (and with them structured buffers),
  `SetConstantBuffer` (binding part of a constant buffer at an offset). Read them through the `Supports…`
  properties.
- **Limits:** `MaxComputeBufferInputsVertex` (structured buffers a vertex shader may read; 0 on many OpenGL ES
  drivers), `MaxConstantBufferSize` (the largest constant buffer binding) and `ConstantBufferOffsetAlignment`.
- **Checks:** `SupportsStructuredBuffers(vertexBuffers)` and `SupportsConstantBufferWindow(windowBytes)`, with the
  window sizes `MinimumConstantWindowBytes` (16 KB, the OpenGL ES 3.0 minimum) and `LargeConstantWindowBytes` (64 KB).
- **URP's preference:** `UrpPrefersConstantBuffers(deviceType)` is true on OpenGL ES 3, OpenGL Core and Switch, where
  URP 17 feeds its own light data through constant buffers even when structured buffers exist, because they are
  usually faster there. URP 14 (Unity 2022.3) uses constant buffers on every API.

> [!NOTE]
> **Structured buffers in vertex shaders are not a given.** Many OpenGL ES 3.1+ drivers (Mali among them) report no
> vertex-stage storage buffers, WebGL 2 has none, and Vulkan only guarantees 4 per stage. Check the count your shader
> reads, not just compute support.

## Example: picking the instance storage

The Glow shader declares both storages and a 64 KB window variant:

```hlsl
#pragma multi_compile_local _GLOW_STRUCTURED _GLOW_CONSTANT _GLOW_CONSTANT_LARGE
#pragma target 3.5
#pragma target 4.5 _GLOW_STRUCTURED

#if defined(_GLOW_STRUCTURED)
StructuredBuffer<float4> _GlowPositions;
StructuredBuffer<float4> _GlowColors;
#else
#if defined(_GLOW_CONSTANT_LARGE)
#define GLOW_WINDOW_ROWS 4096
#else
#define GLOW_WINDOW_ROWS 1024
#endif
cbuffer GlowRecords
{
    float4 _GlowRecords[GLOW_WINDOW_ROWS];
};
uint _GlowFirstRow;
#endif
```

`#pragma target 4.5 _GLOW_STRUCTURED` raises the target only for the structured variant, so the constant variants
still compile for OpenGL ES 3.0 (target 3.5).

The C# side picks one once, from the device's capabilities, and enables its keyword:

```csharp
using Saesentsessis.Rendering.Capabilities;
using UnityEngine;
using UnityEngine.Rendering;

namespace Example.Glow
{
	public enum GlowStorage
	{
		None,
		Structured,
		Constant,
		ConstantLarge
	}

	public static class GlowStorageChoice
	{
		/// <summary>
		/// Structured buffers the Glow vertex shader reads.
		/// </summary>
		public const int VertexBuffers = 2;

		/// <summary>
		/// The storage to draw with on a device: constant buffers first where URP prefers them, structured buffers first
		/// elsewhere, each falling back to the other; None without instancing or either storage.
		/// </summary>
		public static GlowStorage Pick(in GpuCapabilities capabilities)
		{
			if (capabilities.SupportsInstancing == false)
				return GlowStorage.None;

			var structured = capabilities.SupportsStructuredBuffers(VertexBuffers);
			var constant = capabilities.SupportsConstantBufferWindow(GpuCapabilities.MinimumConstantWindowBytes);
			var constantStorage = capabilities.SupportsConstantBufferWindow(GpuCapabilities.LargeConstantWindowBytes)
				? GlowStorage.ConstantLarge
				: GlowStorage.Constant;

			if (constant && (structured == false || GpuCapabilities.UrpPrefersConstantBuffers(capabilities.DeviceType)))
				return constantStorage;

			return structured ? GlowStorage.Structured : GlowStorage.None;
		}

		public static void Apply(Material material, GlowStorage storage)
		{
			var shader = material.shader;
			material.SetKeyword(new LocalKeyword(shader, "_GLOW_STRUCTURED"), storage == GlowStorage.Structured);
			material.SetKeyword(new LocalKeyword(shader, "_GLOW_CONSTANT"), storage == GlowStorage.Constant);
			material.SetKeyword(new LocalKeyword(shader, "_GLOW_CONSTANT_LARGE"), storage == GlowStorage.ConstantLarge);
		}
	}
}
```

```csharp
var storage = GlowStorageChoice.Pick(GpuCapabilities.Current);
if (storage == GlowStorage.None)
	Debug.LogError("Glow: this device supports neither structured buffers in vertex shaders nor constant buffer windows.");
else
	GlowStorageChoice.Apply(material, storage);
```

With a constant storage, draw through [constant buffer windows](GpuBuffers.md#example-constant-buffer-windows) of
`GpuCapabilities.LargeConstantWindowBytes` or `MinimumConstantWindowBytes`, matching the keyword.

> [!TIP]
> **Keep the variants a device can pick in player builds.** If the package strips its variants with
> [Shader Variant Stripping](ShaderVariantStripping.md), its source keeps every storage some device of the build's
> graphics APIs can pick (WebGL 2: constant only).

## Example: testing devices you don't have

`GpuCapabilities` has a public constructor, so the choice can be tested for any device:

```csharp
using NUnit.Framework;
using Saesentsessis.Rendering.Capabilities;
using UnityEngine.Rendering;

namespace Example.Glow.Tests
{
	public class GlowStorageChoiceTests
	{
		private const GpuCapabilityFlags All = GpuCapabilityFlags.Instancing | GpuCapabilityFlags.ComputeShaders
		                                                                    | GpuCapabilityFlags.SetConstantBuffer;

		private static GpuCapabilities Device(GraphicsDeviceType deviceType, GpuCapabilityFlags flags, int vertexBuffers,
			int maxConstantBuffer)
			=> new(deviceType, flags, vertexBuffers, maxConstantBuffer, 256);

		[Test]
		public void MaliOnOpenGlEs_UsesConstantBuffers()
		{
			// Mali drivers report no vertex-stage storage buffers.
			var mali = Device(GraphicsDeviceType.OpenGLES3, All, 0, GpuCapabilities.LargeConstantWindowBytes);
			Assert.AreEqual(GlowStorage.ConstantLarge, GlowStorageChoice.Pick(mali));
		}

		[Test]
		public void Vulkan_UsesStructuredBuffers()
		{
			var vulkan = Device(GraphicsDeviceType.Vulkan, All, 8, GpuCapabilities.LargeConstantWindowBytes);
			Assert.AreEqual(GlowStorage.Structured, GlowStorageChoice.Pick(vulkan));
		}

		[Test]
		public void WithoutInstancing_NothingDraws()
		{
			var old = Device(GraphicsDeviceType.OpenGLES3, GpuCapabilityFlags.None, 0, 0);
			Assert.AreEqual(GlowStorage.None, GlowStorageChoice.Pick(old));
		}
	}
}
```

## Reference

| Member                                        | Description                                                                                               |
|-----------------------------------------------|-----------------------------------------------------------------------------------------------------------|
| `GpuCapabilities.Current`                     | This device, from `SystemInfo`.                                                                           |
| `new GpuCapabilities(deviceType, flags, maxComputeBufferInputsVertex, maxConstantBufferSize, constantBufferOffsetAlignment)` | A device built by hand (tests).                                      |
| `DeviceType`                                  | The graphics API (`GraphicsDeviceType`).                                                                  |
| `Flags`                                       | `GpuCapabilityFlags`: `None`, `Instancing`, `ComputeShaders`, `SetConstantBuffer`.                        |
| `SupportsInstancing`, `SupportsComputeShaders`, `SupportsSetConstantBuffer` | The flags as properties.                                                    |
| `MaxComputeBufferInputsVertex`                | Structured buffers a vertex shader may read.                                                              |
| `MaxConstantBufferSize`                       | The largest constant buffer binding, in bytes.                                                            |
| `ConstantBufferOffsetAlignment`               | The alignment of constant buffer binding offsets, in bytes.                                               |
| `SupportsStructuredBuffers(vertexBuffers)`    | Compute shaders and at least that many vertex-stage structured buffers.                                   |
| `SupportsConstantBufferWindow(windowBytes)`   | Offset binding, a binding of at least that size, and a non-zero alignment.                                |
| `MinimumConstantWindowBytes`                  | 16 KB: the constant buffer window every OpenGL ES 3.0 device binds.                                       |
| `LargeConstantWindowBytes`                    | 64 KB: the large window most devices bind (Direct3D 11 binds exactly this much).                          |
| `UrpPrefersConstantBuffers(deviceType)`       | Whether URP feeds its own light data through constant buffers on that API (OpenGL ES 3, OpenGL Core, Switch). |
