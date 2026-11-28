namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// One row of <see cref="GraphicsApiPlatforms"/>' table, by enum names: a graphics API, the shader compiler platform
	/// that compiles its shaders, and the platform to use where the Editor lacks that one.
	/// </summary>
	internal readonly struct GraphicsApiPlatformName
	{
		public readonly string Api;
		public readonly string Platform;

		/// <summary>
		/// Used when <see cref="Platform"/> isn't in this Editor's enum, or null.
		/// </summary>
		public readonly string Fallback;

		public GraphicsApiPlatformName(string api, string platform, string fallback = null)
		{
			Api = api;
			Platform = platform;
			Fallback = fallback;
		}
	}
}
