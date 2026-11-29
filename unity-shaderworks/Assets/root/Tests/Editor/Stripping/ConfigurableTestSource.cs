using System;
using System.Collections.Generic;
using UnityEditor.Rendering;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// A source for the tests whose answer per compiler platform is set by the test: patterns, names without patterns
	/// ("draws nothing"), or an exception. Counts how often it was asked, per platform.
	/// </summary>
	internal sealed class ConfigurableTestSource : IShaderStrippingSource
	{
		private readonly Dictionary<ShaderCompilerPlatform, VariantBits[]> _patterns = new();
		private readonly HashSet<ShaderCompilerPlatform> _drawsNothing = new();
		private readonly HashSet<ShaderCompilerPlatform> _throws = new();
		private readonly ShaderKeywordSchema[] _schemas;
		private VariantBits[] _defaultPatterns = Array.Empty<VariantBits>();

		/// <param name="schema">The one schema the source describes.</param>
		public ConfigurableTestSource(ShaderKeywordSchema schema)
		{
			_schemas = new[] { schema };
		}

		public string Id => "test.configurable";

		public string DisplayName => "Configurable Test";

		public IReadOnlyList<ShaderKeywordSchema> Schemas => _schemas;

		public ShaderStrippingSettings Settings { get; } = new();

		public Dictionary<ShaderCompilerPlatform, int> Calls { get; } = new();

		/// <summary>
		/// Whether the source names its users (on by default); off, it adds patterns only.
		/// </summary>
		public bool AddsNames { get; set; } = true;

		/// <summary>
		/// Patterns for every platform without its own answer.
		/// </summary>
		public void KeepEverywhere(params VariantBits[] patterns) => _defaultPatterns = patterns;

		public void Keep(ShaderCompilerPlatform platform, params VariantBits[] patterns) => _patterns[platform] = patterns;

		public void DrawNothing(ShaderCompilerPlatform platform) => _drawsNothing.Add(platform);

		public void Throw(ShaderCompilerPlatform platform) => _throws.Add(platform);

		public void CollectAutomaticPatterns(StrippingContext context, ShaderKeywordSchema schema, List<VariantBits> patterns,
			List<string> sourceNames)
		{
			var platform = context.CompilerPlatform;
			Calls.TryGetValue(platform, out var calls);
			Calls[platform] = calls + 1;

			if (_throws.Contains(platform))
				throw new InvalidOperationException("Test source failure.");

			if (AddsNames)
				sourceNames.Add("feature");

			if (_drawsNothing.Contains(platform))
				return;

			patterns.AddRange(_patterns.TryGetValue(platform, out var own) ? own : _defaultPatterns);
		}
	}
}
