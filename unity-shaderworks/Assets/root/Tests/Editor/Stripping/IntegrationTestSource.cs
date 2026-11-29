using System;
using System.Collections.Generic;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// The source the build integration test runs through the real stripper: describes the test shader only while
	/// <see cref="Active"/>, so builds of projects that compile the tests are untouched.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Set and reset by the integration test around its build.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	internal sealed class IntegrationTestSource : IShaderStrippingSource
	{
		public const string SourceId = "test.shaderworks.integration";

		private static readonly ShaderKeywordSchema[] TestSchemas = { StrippingTestShader.Schema };

		/// <summary>
		/// Whether the source describes the test shader (only during the test's build).
		/// </summary>
		public static bool Active { get; set; }

		/// <summary>
		/// The settings the next build reads.
		/// </summary>
		public static ShaderStrippingSettings TestSettings { get; set; } = new();

		public string Id => SourceId;

		public string DisplayName => "Integration Test";

		public IReadOnlyList<ShaderKeywordSchema> Schemas => Active ? TestSchemas : Array.Empty<ShaderKeywordSchema>();

		public ShaderStrippingSettings Settings => TestSettings;

		public void CollectAutomaticPatterns(StrippingContext context, ShaderKeywordSchema schema, List<VariantBits> patterns,
			List<string> sourceNames)
		{
			// Custom mode only.
		}
	}
}
