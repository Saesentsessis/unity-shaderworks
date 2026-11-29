#if UNITY_EDITOR || FULUMA_MATCHER_WILDCARD || FULUMA_MATCHER_REGEX
using System;
using UnityEngine;

namespace DeviceMatching
{
	/// <summary>
	/// <c>Resources/DeviceMatchingCases.json</c>: devices and rules (each in regex and wildcard form) with the expected
	/// matches.
	/// </summary>
	[Serializable]
	public sealed class DeviceMatchingCases
	{
		public const string ResourceName = "DeviceMatchingCases";

		public static DeviceMatchingCases Load()
		{
			var asset = Resources.Load<TextAsset>(ResourceName);
			if (asset == null)
				throw new InvalidOperationException($"Resource '{ResourceName}' is missing.");

			return JsonUtility.FromJson<DeviceMatchingCases>(asset.text);
		}

		public string notes;
		public DeviceMatchingDevice[] devices;
		public DeviceMatchingRule[] rules;
	}
}
#endif
