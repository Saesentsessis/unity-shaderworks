# GPU Buffers

Assembly `Saesentsessis.Rendering.Buffers` (runtime), namespace `Saesentsessis.Rendering.Buffers`

Helpers for feeding per-instance data to the GPU every frame without stalls or per-frame allocations: a
`GraphicsBuffer` filled by a job through `LockBufferForWrite`, a ring of buffers so the CPU never writes the one the GPU
is reading, partial uploads of changed elements, and constant buffers drawn from in windows on devices without
structured buffers.

## Overview

| Need                                                        | Use                                                                                  |
|-------------------------------------------------------------|--------------------------------------------------------------------------------------|
| Data that changes every frame, written by a job             | `GraphicsBufferRing` of `GraphicsBufferWriter`s, created from a `GraphicsBufferDescriptor` |
| One buffer written now and then, filled by a job            | `GraphicsBufferWriter`                                                               |
| Data that changes here and there, uploaded with `SetData`   | `DirtyRange` → `BufferRange`                                                         |
| More instances than one constant buffer binding holds       | `ConstantBufferWindowLayout` → `ConstantBufferWindow`                                |

- **Locked writes.** `LockBufferForWrite` maps a region of the buffer for the CPU; `UnlockBufferAfterWrite` hands it
  to the driver. A job can fill the region in between, but only if the unlock waits for that job. The writer pairs the
  buffer with the job's handle and unlocks only through `Complete()` or `Dispose()`, which complete the job first,
  and it unlocks exactly the bytes it locked.
- **Rings.** The GPU runs one to two frames behind the CPU. Writing the buffer it is still reading makes the driver
  stall or copy behind your back. A ring writes the next buffer each time; with three, the buffer being written hasn't
  been used for two frames.
- **No per-frame allocations.** Buffers are created once. Writes reuse them, and the copy job is a Burst `MemCpy`.

> [!IMPORTANT]
> **Buffers written through a writer need `GraphicsBuffer.UsageFlags.LockBufferForWrite`.** A ring, and a writer
> created from a descriptor (with collections checks on), refuse a descriptor without it with an `ArgumentException`.

## Example: per-frame data from a job

A swarm of glowing quads whose positions a Burst job computes every frame, drawn with one instanced call:

```csharp
using Saesentsessis.Rendering.Buffers;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Example.Glow
{
	public sealed class GlowSwarm : MonoBehaviour
	{
		private static readonly int PositionsId = Shader.PropertyToID("_GlowPositions");

		[SerializeField] private Mesh mesh;
		[SerializeField] private Material material;
		[SerializeField] private int count = 1024;

		private GraphicsBufferRing _positions;
		private NativeArray<float4> _cpuPositions;
		private MaterialPropertyBlock _properties;

		private void OnEnable()
		{
			var descriptor = new GraphicsBufferDescriptor(GraphicsBuffer.Target.Structured,
				GraphicsBuffer.UsageFlags.LockBufferForWrite, count, sizeof(float) * 4);

			_positions = new GraphicsBufferRing(3, descriptor);
			_cpuPositions = new NativeArray<float4>(count, Allocator.Persistent);
			_properties = new MaterialPropertyBlock();
		}

		private void Update()
		{
			var move = new MoveJob { Positions = _cpuPositions, Time = Time.time }.Schedule(count, 64);

			// Locks the next buffer and copies into it after the move job, on a worker.
			_positions.ScheduleWrite(_cpuPositions, 0, move);
		}

		private void LateUpdate()
		{
			// Waits for the jobs and unlocks, before the GPU reads the buffer.
			_positions.CompleteAll();

			_properties.SetBuffer(PositionsId, _positions.Current);
			Graphics.DrawMeshInstancedProcedural(mesh, 0, material, new Bounds(transform.position, Vector3.one * 100f),
				count, _properties);
		}

		private void OnDisable()
		{
			// Completes the pending copy, which reads _cpuPositions, before the array goes.
			_positions.Dispose();
			_cpuPositions.Dispose();
		}

		[BurstCompile]
		private struct MoveJob : IJobParallelFor
		{
			public NativeArray<float4> Positions;
			public float Time;

			public void Execute(int index)
			{
				var angle = Time + index * 0.01f;
				Positions[index] = new float4(math.cos(angle) * 10f, index * 0.01f, math.sin(angle) * 10f, 1f);
			}
		}
	}
}
```

The shader reads its instance's position:

```hlsl
StructuredBuffer<float4> _GlowPositions;

Varyings GlowVertex(Attributes input, uint instanceID : SV_InstanceID)
{
    float3 center = _GlowPositions[instanceID].xyz;
    ...
}
```

- **`ScheduleWrite` advances the ring** and returns the copy's handle; chain later jobs on it if they need the copy
  done. If the lock fails, the ring stays on its current buffer.
- **The copy reads the source through a pointer.** Keep the array alive and unchanged until the write completes; with
  collections checks on, a source range outside the array throws.
- **`Current`** is the buffer last written: bind it for drawing after `CompleteAll`.
- **Complete before the GPU needs the data.** Any point between scheduling and the draw works: `LateUpdate` here, or
  `RenderPipelineManager.beginContextRendering` to give the job the whole frame.

> [!WARNING]
> **The ring and the writer are mutable structs.** Keep them in a field and call them there; a copy tracks its pending
> write separately, and completing one copy doesn't unlock the other.

### Writing straight into the locked region

Skip the copy when a job can write the data in place:

```csharp
var region = _positions.BeginWriteNext<float4>(count);
var fill = new MoveJob { Positions = region, Time = Time.time }.Schedule(count, 64);
_positions.EndWrite(fill);
```

The region stays valid until the ring unlocks it (`CompleteAll`), so the job must be done by then, which `CompleteAll`
guarantees. Several `EndWrite` calls for one region are all waited for.

## Example: uploading changed elements

For data that changes now and then, `SetData` of the changed elements is cheaper than a full upload, and `DirtyRange`
keeps them as one interval:

```csharp
private GraphicsBuffer _colors;
private NativeArray<Color32> _cpuColors;
private DirtyRange _dirtyColors;

public void SetColor(int index, Color32 color)
{
	_cpuColors[index] = color;
	_dirtyColors.Mark(index);
}

private void UploadColors()
{
	var range = _dirtyColors.Consume(_cpuColors.Length);
	if (range.IsEmpty)
		return;

	_colors.SetData(_cpuColors, range.Index, range.Index, range.Length);
}
```

`Consume(length)` hands out the interval up to the array's current length (elements removed since they were marked
are not uploaded) and empties it. Scattered changes upload the elements between them too, as one call.

## Example: constant buffer windows

Some devices read no structured buffers in vertex shaders (many OpenGL ES 3 drivers, WebGL 2). Their per-instance
data goes through constant buffers instead, which bind at most a device limit (16 KB on every OpenGL ES 3.0 device,
64 KB on most) at aligned offsets. A buffer of any size is drawn from in **windows**: each draw binds one window and
reads its instances from a row inside it.

Records are `float4` rows (`ConstantBufferWindowLayout.RowBytes`, 16 bytes), here 2 rows per instance:

```csharp
using Saesentsessis.Rendering.Buffers;
using Saesentsessis.Rendering.Capabilities;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Example.Glow
{
	public sealed class GlowConstantDraw
	{
		private const int RowsPerInstance = 2;

		private static readonly int RecordsId = Shader.PropertyToID("GlowRecords");
		private static readonly int FirstRowId = Shader.PropertyToID("_GlowFirstRow");

		private readonly ConstantBufferWindowLayout _layout;
		private readonly GraphicsBuffer _records;
		private readonly MaterialPropertyBlock _properties = new();

		public GlowConstantDraw(int maxInstances, int windowBytes)
		{
			var capabilities = GpuCapabilities.Current;
			_layout = new ConstantBufferWindowLayout(windowBytes / ConstantBufferWindowLayout.RowBytes,
				capabilities.ConstantBufferOffsetAlignment / ConstantBufferWindowLayout.RowBytes);

			// One window past the last record, so every window is fully backed.
			_records = new GraphicsBuffer(GraphicsBuffer.Target.Constant,
				_layout.BackingRows(maxInstances * RowsPerInstance), ConstantBufferWindowLayout.RowBytes);
		}

		public void Upload(NativeArray<float4> rows) => _records.SetData(rows);

		public void Draw(Mesh mesh, Material material, Bounds bounds, int instances)
		{
			var instance = 0;
			while (instance < instances)
			{
				var window = _layout.Window(instance * RowsPerInstance, RowsPerInstance);
				if (window.ItemCount == 0)
					break;

				var drawn = math.min(window.ItemCount, instances - instance);
				_properties.SetConstantBuffer(RecordsId, _records, window.ByteOffset, window.ByteSize);
				_properties.SetInteger(FirstRowId, window.LocalRow);
				Graphics.DrawMeshInstancedProcedural(mesh, 0, material, bounds, drawn, _properties);

				instance += drawn;
			}
		}

		public void Dispose() => _records.Release();
	}
}
```

The shader declares one window of rows under the name the C# side binds, and its first row:

```hlsl
#if defined(_GLOW_CONSTANT_LARGE)
#define GLOW_WINDOW_ROWS 4096   // 64 KB
#else
#define GLOW_WINDOW_ROWS 1024   // 16 KB
#endif

cbuffer GlowRecords
{
    float4 _GlowRecords[GLOW_WINDOW_ROWS];
};

uint _GlowFirstRow;

Varyings GlowVertex(Attributes input, uint instanceID : SV_InstanceID)
{
    uint row = _GlowFirstRow + instanceID * 2;
    float3 center = _GlowRecords[row].xyz;
    float4 color = _GlowRecords[row + 1];
    ...
}
```

- **The window's size must match the shader's array** (`GLOW_WINDOW_ROWS` × 16 bytes); pick both from the device's
  capabilities (see [GPU Capabilities](GpuCapabilities.md)).
- **The alignment in rows** is the device's offset alignment divided by 16, which is exact for the power-of-two
  alignments devices report.
- **Records stay dense.** Alignment costs at most `AlignmentRows - 1` rows at the start of a window, never padding
  between records.
- **The property block is copied when the draw is recorded**, so one block serves every window.
- **`ItemCount` 0** only happens when the offset alignment leaves no room for one instance in a window; stop rather
  than loop.

> [!IMPORTANT]
> **Size the buffer with `BackingRows`.** Every window binds its full size, also the last one; OpenGL leaves a binding
> that runs past the buffer's end undefined.

> [!NOTE]
> In shaders that include URP's or SRP Core's libraries, `CBUFFER_START(GlowRecords)` / `CBUFFER_END` declare the same
> block.

## Reference

| Type                         | Members                                                                                                                                                                                  |
|------------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `GraphicsBufferDescriptor`   | `Target`, `Usage`, `Count`, `Stride`; `Create()` makes a buffer (the caller releases it).                                                                                                  |
| `GraphicsBufferWriter`       | `new(buffer)` (takes ownership) or `new(descriptor)`; `Buffer`, `IsCreated`, `IsLocked`; `BeginWrite<T>(range)` + `EndWrite(handle)`; `ScheduleWrite<T>(src, dstIndex, dependency)` and `ScheduleWrite<T>(src, srcRange, dstIndex, dependency)`; `Complete()`; `Dispose()` (completes and unlocks, then releases). |
| `GraphicsBufferRing`         | `new(length, descriptor)`; `Length`, `Current`, `IsCreated`; `BeginWriteNext<T>(elements or range)` + `EndWrite(handle)`; `ScheduleWrite<T>(...)` (both forms); `CompleteAll()`; `Dispose()`. |
| `BufferRange`                | `Index`, `Length`, `End`, `IsEmpty`; `Invalid` (empty at 0); equality.                                                                                                                     |
| `DirtyRange`                 | `Mark(index)`, `Consume(length)` → `BufferRange`, `Reset()`, `IsEmpty`.                                                                                                                   |
| `ConstantBufferWindowLayout` | `new(windowRows, alignmentRows)`; `RowBytes` (16), `WindowRows`, `AlignmentRows`, `WindowBytes`; `Window(firstRow, rowsPerItem)`; `BackingRows(rows)`.                                    |
| `ConstantBufferWindow`       | `ByteOffset`, `ByteSize`, `LocalRow`, `ItemCount`.                                                                                                                                        |

`ScheduleWrite`, `BeginWrite` and `BeginWriteNext` complete a previous write into the same buffer first. That stalls
only when a buffer is written twice before its write completes, which a ring of enough buffers avoids.
