using System;

namespace Saesentsessis.Rendering.Capabilities
{
	/// <summary>
	/// The yes/no capabilities of <see cref="GpuCapabilities"/>, as reported by <c>SystemInfo</c>.
	/// </summary>
	/// <remarks>
	/// Read them with bit tests (<c>(flags &amp; GpuCapabilityFlags.Instancing) != 0</c>) or <see cref="GpuCapabilities"/>'
	/// properties, not <c>Enum.HasFlag</c>, which boxes.
	/// </remarks>
	[Flags]
	public enum GpuCapabilityFlags
	{
		None = 0,

		/// <summary>
		/// GPU instancing (<c>SystemInfo.supportsInstancing</c>).
		/// </summary>
		Instancing = 1 << 0,

		/// <summary>
		/// Compute shaders, and with them structured buffers (<c>SystemInfo.supportsComputeShaders</c>).
		/// </summary>
		ComputeShaders = 1 << 1,

		/// <summary>
		/// Binding part of a constant buffer at an offset (<c>SystemInfo.supportsSetConstantBuffer</c>).
		/// </summary>
		SetConstantBuffer = 1 << 2
	}
}
