namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// The schema of <c>Shaders/StrippingTest.shader</c>: group <c>type</c> (none, A, B) in the first pass, group
	/// <c>soft</c> (off, on) in both; and of <c>Shaders/StageStrippingTest.shader</c> (<see cref="StageSchema"/>): one pass,
	/// <c>type</c> declared for the fragment stage only, <c>soft</c> for the vertex stage only.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: test data.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	internal static class StrippingTestShader
	{
		public const string Name = "Hidden/ShaderWorksTests/Stripping";
		public const int TypeNone = 0;
		public const int TypeA = 1;
		public const int TypeB = 2;

		public static readonly KeywordGroup Type = new("type", "Type", new[]
		{
			KeywordValue.None("None"),
			KeywordValue.Of("_TEST_A", "A"),
			KeywordValue.Of("_TEST_B", "B")
		});

		public static readonly KeywordGroup Soft = new("soft", "Soft", new[] { KeywordValue.None("Off"), KeywordValue.Of("_TEST_SOFT", "On") });

		public static readonly ShaderKeywordSchema Schema = new("strippingTest", Name, "Stripping Test", new[] { Type, Soft });

		public const string StageName = "Hidden/ShaderWorksTests/StageStripping";

		public static readonly ShaderKeywordSchema StageSchema = new("stageStrippingTest", StageName, "Stage Stripping Test",
			new[] { Type, Soft });
	}
}
