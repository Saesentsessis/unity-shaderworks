using System;
using System.Collections.Generic;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// One build's stripping for one source, as written to <c>Logs/ShaderStripping/&lt;source id&gt;.json</c>. Entries are
	/// sorted, so reports of two builds diff cleanly.
	/// </summary>
	[Serializable]
	internal sealed class ShaderStrippingReport
	{
		public string source;
		public string buildTarget;
		public string time;
		public List<ShaderEntry> shaders = new();

		[Serializable]
		public sealed class ShaderEntry
		{
			public string shader;
			public string mode;
			public List<string> keptFor = new();

			/// <summary>
			/// Why nothing was stripped, or empty.
			/// </summary>
			public string keptEverythingBecause;

			public long variants;
			public long kept;
			public long unrecognized;

			/// <summary>
			/// The rules of each shader compiler platform the build compiled the shader for, sorted by name.
			/// </summary>
			public List<PlatformEntry> platforms = new();

			public List<SnippetEntry> snippets = new();
		}

		[Serializable]
		public sealed class PlatformEntry
		{
			public string platform;

			/// <summary>
			/// The build's graphics APIs that compile for the platform, comma-separated.
			/// </summary>
			public string graphicsApis;

			public List<string> keptFor = new();
			public string keptEverythingBecause;

			/// <summary>
			/// Whether every variant was stripped on purpose: what uses the shader draws nothing on this platform.
			/// </summary>
			public bool strippedEverything;
		}

		[Serializable]
		public sealed class SnippetEntry
		{
			public string pass;
			public string stage;
			public string platform;
			public long variants;
			public long kept;
			public long unrecognized;
		}
	}
}
