using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// What device filter conditions can test about a device: its graphics API, four strings and four numbers.
	/// <see cref="Current"/> reads <see cref="SystemInfo"/>; tests build their own.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Statics: the description of this device, read once; SystemInfo doesn't change while the process runs.
	[NoAutoStaticsCleanup]
#endif
	public readonly struct DeviceDescription
	{
		private static bool s_hasCurrent;
		private static DeviceDescription s_current;

		/// <summary>
		/// This device, read from <see cref="SystemInfo"/> on first use and kept for the process (the strings allocate).
		/// </summary>
		public static DeviceDescription Current
		{
			get
			{
				if (s_hasCurrent == false)
				{
					s_current = new DeviceDescription(SystemInfo.graphicsDeviceType, SystemInfo.graphicsDeviceVendor,
						SystemInfo.graphicsDeviceName, SystemInfo.graphicsDeviceVersion, SystemInfo.deviceModel,
						AndroidApiLevelOf(SystemInfo.operatingSystem), SystemInfo.graphicsShaderLevel,
						SystemInfo.graphicsMemorySize, SystemInfo.systemMemorySize);
					s_hasCurrent = true;
				}

				return s_current;
			}
		}

		/// <summary>
		/// The API level in an Android <c>SystemInfo.operatingSystem</c> string ("Android OS 13 / API-33 (…)"); 0 when
		/// it names none.
		/// </summary>
		public static int AndroidApiLevelOf(string operatingSystem)
		{
			const string marker = "API-";
			if (string.IsNullOrEmpty(operatingSystem))
				return 0;

			var start = operatingSystem.IndexOf(marker, System.StringComparison.Ordinal);
			if (start < 0)
				return 0;

			var level = 0;
			for (var i = start + marker.Length; i < operatingSystem.Length; i++)
			{
				var c = operatingSystem[i];
				if (c < '0' || c > '9' || level > 100_000)
					break;

				level = level * 10 + (c - '0');
			}

			return level;
		}

		public readonly GraphicsDeviceType Api;

		/// <summary>
		/// <see cref="DeviceTextField.Vendor"/>.
		/// </summary>
		public readonly string Vendor;

		/// <summary>
		/// <see cref="DeviceTextField.Renderer"/>: the GPU name.
		/// </summary>
		public readonly string Renderer;

		/// <summary>
		/// <see cref="DeviceTextField.Version"/>: the graphics API and driver version.
		/// </summary>
		public readonly string Version;

		/// <summary>
		/// <see cref="DeviceTextField.Model"/>.
		/// </summary>
		public readonly string Model;

		public readonly int AndroidApiLevel;
		public readonly int ShaderLevel;
		public readonly int GraphicsMemoryMb;
		public readonly int SystemMemoryMb;

		public DeviceDescription(GraphicsDeviceType api, string vendor, string renderer, string version, string model,
			int androidApiLevel, int shaderLevel, int graphicsMemoryMb, int systemMemoryMb)
		{
			Api = api;
			Vendor = vendor;
			Renderer = renderer;
			Version = version;
			Model = model;
			AndroidApiLevel = androidApiLevel;
			ShaderLevel = shaderLevel;
			GraphicsMemoryMb = graphicsMemoryMb;
			SystemMemoryMb = systemMemoryMb;
		}

		/// <summary>
		/// The text in <paramref name="field"/>; empty when it wasn't filled (a hand-built or <c>default</c> description),
		/// so <c>*</c> still matches it.
		/// </summary>
		public string TextOf(DeviceTextField field) => (field switch
		{
			DeviceTextField.Vendor => Vendor,
			DeviceTextField.Renderer => Renderer,
			DeviceTextField.Version => Version,
			DeviceTextField.Model => Model,
			_ => null
		}) ?? string.Empty;

		/// <summary>
		/// The number in <paramref name="field"/> (0 when unknown).
		/// </summary>
		public int NumberOf(DeviceNumberField field) => field switch
		{
			DeviceNumberField.AndroidApiLevel => AndroidApiLevel,
			DeviceNumberField.ShaderLevel => ShaderLevel,
			DeviceNumberField.GraphicsMemoryMb => GraphicsMemoryMb,
			DeviceNumberField.SystemMemoryMb => SystemMemoryMb,
			_ => 0
		};

		public override string ToString() => $"{Api}, {Vendor}, {Renderer}, {Version}, {Model}";
	}
}
