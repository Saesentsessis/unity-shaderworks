#if UNITY_EDITOR || FULUMA_MATCHER_WILDCARD || FULUMA_MATCHER_REGEX
namespace DeviceMatching
{
	/// <summary>
	/// One device filter text pattern (vendor, GPU name, driver string, device model). Prototype for the matcher
	/// measurement (ShaderWorks' docs/dev/PerPlatformStripping.md); the implementations are swapped behind it.
	/// </summary>
	public interface IStringPattern
	{
		bool IsMatch(string text);
	}
}
#endif
