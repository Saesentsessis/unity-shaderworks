using System.Collections.Generic;
using UnityEditor;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// The package of the real build tests: asks for shaders only while a test set some, so builds of projects that compile
	/// the tests are untouched.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Set and reset by the tests around their builds.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	internal sealed class BatchRendererGroupBuildTestSource : IBatchRendererGroupVariantSource
	{
		public const string Name = "Build Test";

		public static string[] ShaderNames { get; set; }

		public string DisplayName => Name;

		public void CollectShaders(BuildTarget target, List<string> shaderNames)
		{
			if (ShaderNames != null)
				shaderNames.AddRange(ShaderNames);
		}
	}
}
