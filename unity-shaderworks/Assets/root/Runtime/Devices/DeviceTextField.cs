namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// A text field of <see cref="DeviceDescription"/> that a <see cref="TextCondition"/> matches.
	/// </summary>
	public enum DeviceTextField
	{
		/// <summary>
		/// The GPU vendor (<c>SystemInfo.graphicsDeviceVendor</c>): "ARM", "Qualcomm", "NVIDIA"…
		/// </summary>
		Vendor = 0,

		/// <summary>
		/// The GPU name (<c>SystemInfo.graphicsDeviceName</c>): "Mali-G52 MC2", "Adreno (TM) 640"…
		/// </summary>
		Renderer = 1,

		/// <summary>
		/// The graphics API and driver version (<c>SystemInfo.graphicsDeviceVersion</c>): "OpenGL ES 3.2 v1.r49p1-…",
		/// "Vulkan 1.3.128 [0x80000000]"…
		/// </summary>
		Version = 2,

		/// <summary>
		/// The device model (<c>SystemInfo.deviceModel</c>): "samsung SM-S911B", "Google Pixel 8"…
		/// </summary>
		Model = 3
	}
}
