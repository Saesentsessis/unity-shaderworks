using System;

namespace Saesentsessis.Rendering.Devices.Tests
{
	/// <summary>
	/// One device of <see cref="DeviceCases"/>: its strings as Unity reports them.
	/// </summary>
	[Serializable]
	public sealed class DeviceCase
	{
		public string id;
		public string source;
		public string vendor;
		public string renderer;
		public string version;
		public string model;
	}
}
