using System;

namespace Saesentsessis.Rendering.Devices.Tests
{
	/// <summary>
	/// One rule of <see cref="DeviceCases"/>: a field, its wildcard pattern (the regex form is the measurement's) and the
	/// ids of the devices it must match.
	/// </summary>
	[Serializable]
	public sealed class DeviceCaseRule
	{
		public string name;
		public string field;
		public string regex;
		public string wildcard;
		public string[] matches;
	}
}
