using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Rendering.Capabilities
{
	/// <summary>
	/// What a device can do with per-instance data: the graphics API, the yes/no capabilities and the buffer limits that
	/// decide between structured buffers and constant buffer windows. <see cref="Current"/> reads <see cref="SystemInfo"/>;
	/// tests build their own.
	/// </summary>
	public readonly struct GpuCapabilities
	{
		/// <summary>
		/// The constant buffer window every OpenGL ES 3.0 device can bind (its minimum uniform block size).
		/// </summary>
		public const int MinimumConstantWindowBytes = 16 * 1024;

		/// <summary>
		/// The large window, which most devices bind (Direct3D 11 binds exactly this much).
		/// </summary>
		public const int LargeConstantWindowBytes = 64 * 1024;

		/// <summary>
		/// This device, from <see cref="SystemInfo"/>.
		/// </summary>
		public static GpuCapabilities Current => new(SystemInfo.graphicsDeviceType, CurrentFlags,
			SystemInfo.maxComputeBufferInputsVertex, SystemInfo.maxConstantBufferSize, SystemInfo.constantBufferOffsetAlignment);

		private static GpuCapabilityFlags CurrentFlags
			=> (SystemInfo.supportsInstancing ? GpuCapabilityFlags.Instancing : GpuCapabilityFlags.None)
			   | (SystemInfo.supportsComputeShaders ? GpuCapabilityFlags.ComputeShaders : GpuCapabilityFlags.None)
			   | (SystemInfo.supportsSetConstantBuffer ? GpuCapabilityFlags.SetConstantBuffer : GpuCapabilityFlags.None);

		/// <summary>
		/// Whether URP gives <paramref name="deviceType"/> constant buffers rather than structured buffers for its own
		/// light data (a copy of URP 17's internal <c>RenderingUtils.useStructuredBuffer</c>, checked in 17.7): OpenGL ES 3,
		/// OpenGL Core and Switch, where constant buffers are usually faster even when structured buffers exist. URP 14
		/// (Unity 2022.3) uses constant buffers on every API.
		/// </summary>
		public static bool UrpPrefersConstantBuffers(GraphicsDeviceType deviceType)
			=> deviceType == GraphicsDeviceType.OpenGLES3 || deviceType == GraphicsDeviceType.OpenGLCore
			                                               || deviceType == GraphicsDeviceType.Switch;

		public readonly GraphicsDeviceType DeviceType;
		public readonly GpuCapabilityFlags Flags;

		/// <summary>
		/// Structured buffers a vertex shader can read (<c>SystemInfo.maxComputeBufferInputsVertex</c>; 0 on many OpenGL
		/// ES drivers).
		/// </summary>
		public readonly int MaxComputeBufferInputsVertex;

		/// <summary>
		/// The largest constant buffer binding in bytes (<c>SystemInfo.maxConstantBufferSize</c>).
		/// </summary>
		public readonly int MaxConstantBufferSize;

		/// <summary>
		/// The alignment of constant buffer binding offsets in bytes (<c>SystemInfo.constantBufferOffsetAlignment</c>).
		/// </summary>
		public readonly int ConstantBufferOffsetAlignment;

		public GpuCapabilities(GraphicsDeviceType deviceType, GpuCapabilityFlags flags, int maxComputeBufferInputsVertex,
			int maxConstantBufferSize, int constantBufferOffsetAlignment)
		{
			DeviceType = deviceType;
			Flags = flags;
			MaxComputeBufferInputsVertex = maxComputeBufferInputsVertex;
			MaxConstantBufferSize = maxConstantBufferSize;
			ConstantBufferOffsetAlignment = constantBufferOffsetAlignment;
		}

		public bool SupportsInstancing => (Flags & GpuCapabilityFlags.Instancing) != 0;

		public bool SupportsComputeShaders => (Flags & GpuCapabilityFlags.ComputeShaders) != 0;

		public bool SupportsSetConstantBuffer => (Flags & GpuCapabilityFlags.SetConstantBuffer) != 0;

		/// <summary>
		/// Whether a vertex shader can read <paramref name="vertexBuffers"/> structured buffers.
		/// </summary>
		public bool SupportsStructuredBuffers(int vertexBuffers)
			=> SupportsComputeShaders && MaxComputeBufferInputsVertex >= vertexBuffers;

		/// <summary>
		/// Whether constant buffer windows of <paramref name="windowBytes"/> can be bound at offsets.
		/// </summary>
		public bool SupportsConstantBufferWindow(int windowBytes)
			=> SupportsSetConstantBuffer && MaxConstantBufferSize >= windowBytes && ConstantBufferOffsetAlignment > 0;
	}
}
