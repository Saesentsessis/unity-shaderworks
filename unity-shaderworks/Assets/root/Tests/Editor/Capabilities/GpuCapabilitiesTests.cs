using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Rendering.Capabilities.Tests
{
	/// <summary>
	/// <see cref="GpuCapabilities"/>' flags and support checks, on hand-built devices (CPU only).
	/// </summary>
	public class GpuCapabilitiesTests
	{
		private const GpuCapabilityFlags All = GpuCapabilityFlags.Instancing | GpuCapabilityFlags.ComputeShaders
		                                                                    | GpuCapabilityFlags.SetConstantBuffer;

		private static GpuCapabilities Device(GpuCapabilityFlags flags = All, int vertexBuffers = 8,
			int maxConstantBuffer = GpuCapabilities.LargeConstantWindowBytes, int alignment = 256)
			=> new(GraphicsDeviceType.Vulkan, flags, vertexBuffers, maxConstantBuffer, alignment);

		[Test]
		public void Flags_ReadAsProperties()
		{
			var instancingOnly = Device(GpuCapabilityFlags.Instancing);

			Assert.IsTrue(instancingOnly.SupportsInstancing);
			Assert.IsFalse(instancingOnly.SupportsComputeShaders);
			Assert.IsFalse(instancingOnly.SupportsSetConstantBuffer);
			Assert.IsTrue(Device().SupportsComputeShaders && Device().SupportsSetConstantBuffer);
		}

		[Test]
		public void StructuredBuffers_NeedComputeShadersAndEnoughVertexInputs()
		{
			Assert.IsTrue(Device(vertexBuffers: 5).SupportsStructuredBuffers(5));
			Assert.IsFalse(Device(vertexBuffers: 4).SupportsStructuredBuffers(5), "A Vulkan driver at the spec minimum of 4.");
			Assert.IsFalse(Device(vertexBuffers: 0).SupportsStructuredBuffers(1), "OpenGL ES drivers that report none.");
			Assert.IsFalse(Device(GpuCapabilityFlags.Instancing, 8).SupportsStructuredBuffers(5), "No compute shaders.");
		}

		[Test]
		public void ConstantBufferWindows_NeedTheFlagTheSizeAndAnAlignment()
		{
			Assert.IsTrue(Device().SupportsConstantBufferWindow(GpuCapabilities.LargeConstantWindowBytes));
			Assert.IsTrue(Device(maxConstantBuffer: GpuCapabilities.MinimumConstantWindowBytes)
				.SupportsConstantBufferWindow(GpuCapabilities.MinimumConstantWindowBytes));
			Assert.IsFalse(Device(maxConstantBuffer: GpuCapabilities.MinimumConstantWindowBytes)
				.SupportsConstantBufferWindow(GpuCapabilities.LargeConstantWindowBytes));
			Assert.IsFalse(Device(GpuCapabilityFlags.Instancing).SupportsConstantBufferWindow(GpuCapabilities.MinimumConstantWindowBytes));
			Assert.IsFalse(Device(alignment: 0).SupportsConstantBufferWindow(GpuCapabilities.MinimumConstantWindowBytes));
		}

		[Test]
		public void UrpPrefersConstantBuffers_OnOpenGlAndSwitch()
		{
			Assert.IsTrue(GpuCapabilities.UrpPrefersConstantBuffers(GraphicsDeviceType.OpenGLES3));
			Assert.IsTrue(GpuCapabilities.UrpPrefersConstantBuffers(GraphicsDeviceType.OpenGLCore));
			Assert.IsTrue(GpuCapabilities.UrpPrefersConstantBuffers(GraphicsDeviceType.Switch));
			Assert.IsFalse(GpuCapabilities.UrpPrefersConstantBuffers(GraphicsDeviceType.Vulkan));
			Assert.IsFalse(GpuCapabilities.UrpPrefersConstantBuffers(GraphicsDeviceType.Direct3D11));
			Assert.IsFalse(GpuCapabilities.UrpPrefersConstantBuffers(GraphicsDeviceType.Metal));
		}

		[Test]
		public void Current_ReadsSystemInfo()
		{
			var current = GpuCapabilities.Current;

			Assert.AreEqual(SystemInfo.graphicsDeviceType, current.DeviceType);
			Assert.AreEqual(SystemInfo.supportsInstancing, current.SupportsInstancing);
			Assert.AreEqual(SystemInfo.supportsComputeShaders, current.SupportsComputeShaders);
			Assert.AreEqual(SystemInfo.supportsSetConstantBuffer, current.SupportsSetConstantBuffer);
			Assert.AreEqual(SystemInfo.maxComputeBufferInputsVertex, current.MaxComputeBufferInputsVertex);
			Assert.AreEqual(SystemInfo.maxConstantBufferSize, current.MaxConstantBufferSize);
			Assert.AreEqual(SystemInfo.constantBufferOffsetAlignment, current.ConstantBufferOffsetAlignment);
		}

		[Test]
		public void Checks_AtTheirBoundaries_AndOnADefaultDevice()
		{
			Assert.IsTrue(Device(maxConstantBuffer: 1000).SupportsConstantBufferWindow(1000), "Exactly the window's size.");
			Assert.IsFalse(Device(maxConstantBuffer: 999).SupportsConstantBufferWindow(1000));
			Assert.IsTrue(Device(vertexBuffers: 0).SupportsStructuredBuffers(0), "Zero buffers need only compute shaders.");
			Assert.IsFalse(Device(GpuCapabilityFlags.Instancing, 8).SupportsStructuredBuffers(0), "Without compute shaders: none.");

			var nothing = default(GpuCapabilities);
			Assert.IsFalse(nothing.SupportsInstancing);
			Assert.IsFalse(nothing.SupportsStructuredBuffers(1));
			Assert.IsFalse(nothing.SupportsConstantBufferWindow(GpuCapabilities.MinimumConstantWindowBytes));
		}
	}
}
