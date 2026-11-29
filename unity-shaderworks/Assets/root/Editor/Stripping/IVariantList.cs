using System.Collections.Generic;
using UnityEditor.Rendering;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// The variants of one snippet as <see cref="ShaderState"/> strips them: a build's <c>ShaderCompilerData</c> list
	/// (<see cref="CompilerDataVariants"/>), or plain data in tests.
	/// </summary>
	internal interface IVariantList
	{
		int Count { get; }

		ShaderCompilerPlatform PlatformOf(int index);

		/// <summary>
		/// The keywords the snippet's pass and stage declare on <paramref name="platform"/>.
		/// </summary>
		ICollection<string> PassKeywords(in SnippetInfo snippet, ShaderCompilerPlatform platform);

		/// <summary>
		/// The variant at <paramref name="index"/> in <paramref name="layout"/>'s terms; false when it doesn't fit.
		/// </summary>
		bool TryDecode(int index, PassLayout layout, out VariantBits bits);

		/// <summary>
		/// Copies the variant at <paramref name="from"/> over the one at <paramref name="to"/> (<paramref name="to"/> is
		/// never after <paramref name="from"/>).
		/// </summary>
		void Move(int from, int to);

		/// <summary>
		/// Removes every variant from <paramref name="count"/> on.
		/// </summary>
		void Truncate(int count);
	}
}
