#if UNITY_EDITOR || FULUMA_MATCHER_WILDCARD || FULUMA_MATCHER_REGEX
using System;

namespace DeviceMatching
{
	[Serializable]
	public sealed class DeviceMatchingRule
	{
		public string name;
		public string field;
		public string regex;
		public string wildcard;
		public string[] matches;
	}
}
#endif
