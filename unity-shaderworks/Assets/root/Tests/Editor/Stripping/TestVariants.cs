using System;
using System.Collections.Generic;
using UnityEditor.Rendering;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// <see cref="IVariantList"/> over a <see cref="TestVariantSet"/>: decodes by keyword name.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: test data.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	internal readonly struct TestVariants : IVariantList
	{
		private static readonly string[] AllTestKeywords = { "_TEST_A", "_TEST_B", "_TEST_SOFT" };

		private readonly TestVariantSet _set;

		public TestVariants(TestVariantSet set)
		{
			_set = set;
		}

		public int Count => _set.Items.Count;

		public ShaderCompilerPlatform PlatformOf(int index) => _set.Items[index].Platform;

		public ICollection<string> PassKeywords(in SnippetInfo snippet, ShaderCompilerPlatform platform)
		{
			_set.Lookups.Add($"{snippet.Subshader}/{snippet.Pass}/{snippet.Stage}/{platform}");
			if (_set.ThrowOn == platform)
				throw new InvalidOperationException("Keyword lookup failure.");

			return new HashSet<string>(_set.Declared?.Invoke(snippet, platform) ?? AllTestKeywords, StringComparer.Ordinal);
		}

		public bool TryDecode(int index, PassLayout layout, out VariantBits bits)
			=> layout.TryDecode(new KeywordNameQuery(_set.Items[index].Keywords, layout.SlotKeywords), out bits);

		public void Move(int from, int to) => _set.Items[to] = _set.Items[from];

		public void Truncate(int count) => _set.Items.RemoveRange(count, _set.Items.Count - count);
	}
}
