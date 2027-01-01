using System;
using System.Collections.Generic;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// One build's BatchRendererGroup variants, as written to <c>Logs/ShaderStripping/batch-renderer-group.json</c>. Entries
	/// are sorted, so reports of two builds diff cleanly.
	/// </summary>
	[Serializable]
	internal sealed class BatchRendererGroupVariantReport
	{
		public const string FileName = "batch-renderer-group";

		public string buildTarget;
		public string time;

		/// <summary>
		/// Unity's own setting, as it is outside the build.
		/// </summary>
		public string unitySetting;

		/// <summary>
		/// Whether it was switched to Keep All for the build.
		/// </summary>
		public bool switched;

		public List<ShaderEntry> shaders = new();

		/// <summary>
		/// Chosen or requested shaders that the build didn't contain.
		/// </summary>
		public List<string> notInBuild = new();

		[Serializable]
		public sealed class ShaderEntry
		{
			public string shader;
			public bool keep;
			public string reason;

			/// <summary>
			/// The BatchRendererGroup variants Unity and the render pipeline left.
			/// </summary>
			public long variants;

			public long kept;
		}
	}
}
