using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// <see cref="IVariantList"/> over the list a build hands <c>IPreprocessShaders</c>: keywords from
	/// <c>ShaderUtil.GetPassKeywords</c>, decoding through the shader's local keywords.
	/// </summary>
	internal readonly struct CompilerDataVariants : IVariantList
	{
		private readonly Shader _shader;
		private readonly IList<ShaderCompilerData> _data;

		/// <summary>
		/// Each layout's slot keywords as the shader's local keywords, shared by every snippet of the shader.
		/// </summary>
		private readonly Dictionary<PassLayout, LocalKeyword[]> _slots;

		public CompilerDataVariants(Shader shader, IList<ShaderCompilerData> data, Dictionary<PassLayout, LocalKeyword[]> slots)
		{
			_shader = shader;
			_data = data;
			_slots = slots;
		}

		public int Count => _data.Count;

		public ShaderCompilerPlatform PlatformOf(int index) => _data[index].shaderCompilerPlatform;

		public ICollection<string> PassKeywords(in SnippetInfo snippet, ShaderCompilerPlatform platform)
		{
			// Per platform: pragmas inside #if SHADER_API_MOBILE / SHADER_API_DESKTOP can declare different keywords.
			var keywords = ShaderUtil.GetPassKeywords(_shader, new PassIdentifier(snippet.Subshader, snippet.Pass), snippet.Stage,
				platform);
			var names = new HashSet<string>(StringComparer.Ordinal);
			foreach (var keyword in keywords)
				names.Add(keyword.name);

			return names;
		}

		public bool TryDecode(int index, PassLayout layout, out VariantBits bits)
			=> layout.TryDecode(new KeywordSetQuery(_data[index].shaderKeywordSet, SlotsOf(layout)), out bits);

		public void Move(int from, int to) => _data[to] = _data[from];

		public void Truncate(int count)
		{
			if (_data is List<ShaderCompilerData> list)
			{
				list.RemoveRange(count, list.Count - count);
				return;
			}

			for (var i = _data.Count - 1; i >= count; i--)
				_data.RemoveAt(i);
		}

		private LocalKeyword[] SlotsOf(PassLayout layout)
		{
			if (_slots.TryGetValue(layout, out var slots))
				return slots;

			slots = new LocalKeyword[layout.SlotKeywords.Count];
			for (var s = 0; s < slots.Length; s++)
				slots[s] = new LocalKeyword(_shader, layout.SlotKeywords[s]);

			_slots.Add(layout, slots);
			return slots;
		}
	}
}
