namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// A number field of <see cref="DeviceDescription"/> that a <see cref="NumberCondition"/> compares.
	/// </summary>
	public enum DeviceNumberField
	{
		/// <summary>
		/// The Android API level (33 for Android 13), read from <c>SystemInfo.operatingSystem</c>; 0 elsewhere.
		/// </summary>
		AndroidApiLevel = 0,

		/// <summary>
		/// The graphics shader level (<c>SystemInfo.graphicsShaderLevel</c>: 35 for shader model 3.5, 45, 50…).
		/// </summary>
		ShaderLevel = 1,

		/// <summary>
		/// Graphics memory in megabytes (<c>SystemInfo.graphicsMemorySize</c>).
		/// </summary>
		GraphicsMemoryMb = 2,

		/// <summary>
		/// System memory in megabytes (<c>SystemInfo.systemMemorySize</c>).
		/// </summary>
		SystemMemoryMb = 3
	}
}
