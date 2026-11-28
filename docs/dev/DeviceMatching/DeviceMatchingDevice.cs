#if UNITY_EDITOR || FULUMA_MATCHER_WILDCARD || FULUMA_MATCHER_REGEX
using System;

namespace DeviceMatching
{
	[Serializable]
	public sealed class DeviceMatchingDevice
	{
		public string id;
		public string source;
		public string vendor;
		public string renderer;
		public string version;
		public string model;

		public string Field(string name) => name switch
		{
			"vendor" => vendor,
			"renderer" => renderer,
			"version" => version,
			"model" => model,
			_ => throw new ArgumentException($"Unknown field '{name}'.")
		};
	}
}
#endif
