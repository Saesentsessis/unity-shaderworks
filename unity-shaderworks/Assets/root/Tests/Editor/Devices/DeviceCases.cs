using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Rendering.Devices.Tests
{
	/// <summary>
	/// <c>DeviceMatchingCases.json</c>, from the matcher measurement (ShaderWorks' <c>docs/dev/DeviceMatching/</c>): 12
	/// devices (4 captured from the user's phones and PC, 8 representative) and 15 text rules with the devices each must
	/// match.
	/// </summary>
	[Serializable]
	public sealed class DeviceCases
	{
		public const string FilePath = "Packages/com.saesentsessis.unity-shaderworks/Tests/Editor/Devices/DeviceMatchingCases.json";

		public static DeviceCases Load() => JsonUtility.FromJson<DeviceCases>(File.ReadAllText(Path.GetFullPath(FilePath)));

		/// <summary>
		/// The case's device; its API from the version string, the numbers 0.
		/// </summary>
		public static DeviceDescription DescriptionOf(DeviceCase device)
		{
			var version = device.version ?? string.Empty;
			var api = version.StartsWith("Vulkan", StringComparison.Ordinal) ? GraphicsDeviceType.Vulkan
				: version.StartsWith("OpenGL ES", StringComparison.Ordinal) ? GraphicsDeviceType.OpenGLES3
				: version.StartsWith("Direct3D 12", StringComparison.Ordinal) ? GraphicsDeviceType.Direct3D12
				: version.StartsWith("Direct3D 11", StringComparison.Ordinal) ? GraphicsDeviceType.Direct3D11
				: version.StartsWith("Metal", StringComparison.Ordinal) ? GraphicsDeviceType.Metal
				: GraphicsDeviceType.Null;
			return new DeviceDescription(api, device.vendor, device.renderer, device.version, device.model, 0, 0, 0, 0);
		}

		public static DeviceTextField FieldOf(string name) => name switch
		{
			"vendor" => DeviceTextField.Vendor,
			"renderer" => DeviceTextField.Renderer,
			"version" => DeviceTextField.Version,
			"model" => DeviceTextField.Model,
			_ => throw new ArgumentException($"Unknown field '{name}'.")
		};

		public string notes;
		public DeviceCase[] devices;
		public DeviceCaseRule[] rules;
	}
}
