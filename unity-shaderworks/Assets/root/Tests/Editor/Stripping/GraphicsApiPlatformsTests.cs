using System;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine.Rendering;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// <see cref="GraphicsApiPlatforms"/> against the Player Settings' graphics APIs (set for the test, restored after),
	/// target names and stable platform names.
	/// </summary>
	public class GraphicsApiPlatformsTests
	{
		private const BuildTarget Windows = BuildTarget.StandaloneWindows64;

		private bool _usedDefaultApis;
		private GraphicsDeviceType[] _apis;

		private static bool EditorHasD3D12Platform => Enum.TryParse("D3D12", out ShaderCompilerPlatform _);

		[SetUp]
		public void SetUp()
		{
			_usedDefaultApis = PlayerSettings.GetUseDefaultGraphicsAPIs(Windows);
			_apis = PlayerSettings.GetGraphicsAPIs(Windows);
			PlayerSettings.SetUseDefaultGraphicsAPIs(Windows, false);
			PlayerSettings.SetGraphicsAPIs(Windows, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12, GraphicsDeviceType.Vulkan });
		}

		[TearDown]
		public void TearDown()
		{
			PlayerSettings.SetGraphicsAPIs(Windows, _apis);
			PlayerSettings.SetUseDefaultGraphicsAPIs(Windows, _usedDefaultApis);
		}

		[Test]
		public void GraphicsApisOf_ListsTheTargetsApisOfThatPlatform()
		{
			CollectionAssert.AreEqual(new[] { GraphicsDeviceType.Vulkan }, GraphicsApiPlatforms.GraphicsApisOf(Windows, ShaderCompilerPlatform.Vulkan));
			CollectionAssert.IsEmpty(GraphicsApiPlatforms.GraphicsApisOf(Windows, ShaderCompilerPlatform.Metal));
			CollectionAssert.IsEmpty(GraphicsApiPlatforms.GraphicsApisOf(Windows, ShaderCompilerPlatform.None));

			if (EditorHasD3D12Platform)
			{
				CollectionAssert.AreEqual(new[] { GraphicsDeviceType.Direct3D11 }, GraphicsApiPlatforms.GraphicsApisOf(Windows, ShaderCompilerPlatform.D3D));
			}
			else
			{
				CollectionAssert.AreEqual(new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12 },
					GraphicsApiPlatforms.GraphicsApisOf(Windows, ShaderCompilerPlatform.D3D), "Direct3D 11 and 12 share D3D before 6000.7.");
			}
		}

		[Test]
		public void Context_ForPlatform_ReadsTheBuildsApis()
		{
			var context = new StrippingContext(Windows, Array.Empty<RenderPipelineAsset>(), false).ForPlatform(ShaderCompilerPlatform.Vulkan);

			CollectionAssert.AreEqual(new[] { GraphicsDeviceType.Vulkan }, context.GraphicsApis);
			Assert.AreEqual("Standalone", context.TargetName);
			CollectionAssert.IsEmpty(new StrippingContext(Windows, Array.Empty<RenderPipelineAsset>(), false)
				.ForPlatform(ShaderCompilerPlatform.Vulkan, null).GraphicsApis, "Null APIs mean none.");
		}

		[Test]
		public void TargetNames_FollowNamedBuildTarget()
		{
			Assert.AreEqual("Standalone", GraphicsApiPlatforms.TargetNameOf(BuildTarget.StandaloneWindows64));
			Assert.AreEqual("Standalone", GraphicsApiPlatforms.TargetNameOf(BuildTarget.StandaloneLinux64));
			Assert.AreEqual("Standalone", GraphicsApiPlatforms.TargetNameOf(BuildTarget.StandaloneOSX));
			Assert.AreEqual("Android", GraphicsApiPlatforms.TargetNameOf(BuildTarget.Android));
			Assert.AreEqual("iPhone", GraphicsApiPlatforms.TargetNameOf(BuildTarget.iOS));
			Assert.AreEqual("WebGL", GraphicsApiPlatforms.TargetNameOf(BuildTarget.WebGL));
		}

		[Test]
		public void TheTable_MapsEveryApiThisEditorHas()
		{
			void Expect(string api, string platform)
			{
				if (Enum.TryParse(api, out GraphicsDeviceType apiValue) == false || Enum.TryParse(platform, out ShaderCompilerPlatform expected) == false)
					return;

				Assert.IsTrue(GraphicsApiPlatforms.TryGetCompilerPlatform(apiValue, out var actual), api);
				Assert.AreEqual(expected, actual, api);
				Assert.IsTrue(GraphicsApiPlatforms.IsMapped(api), api);
			}

			Expect("OpenGLES2", "GLES20");
			Expect("OpenGLES3", "GLES3x");
			Expect("OpenGLCore", "OpenGLCore");
			Expect("Metal", "Metal");
			Expect("Vulkan", "Vulkan");
			Expect("WebGPU", "WebGPU");
			Expect("Switch", "Switch");
			Expect("Switch2", "Switch2");
			Expect("PlayStation4", "PS4");
			Expect("PlayStation5", "PS5");
			Expect("XboxOne", "XboxOneD3D11");
			Expect("XboxOneD3D12", "XboxOneD3D12");
			Expect("GameCoreXboxSeries", "GameCoreXboxSeries");

			Assert.IsFalse(GraphicsApiPlatforms.IsMapped("Null"));
			Assert.IsFalse(GraphicsApiPlatforms.IsMapped("NotAGraphicsApi"));
			Assert.IsFalse(GraphicsApiPlatforms.IsMapped(null));
		}

		[Test]
		public void PlatformNames_AreTheSameOnEveryEditorVersion()
		{
			Assert.AreEqual("D3D", GraphicsApiPlatforms.NameOf(ShaderCompilerPlatform.D3D));
			Assert.AreEqual("GLES3x", GraphicsApiPlatforms.NameOf(ShaderCompilerPlatform.GLES3x));
			Assert.AreEqual("Vulkan", GraphicsApiPlatforms.NameOf(ShaderCompilerPlatform.Vulkan));
			Assert.AreEqual("None", GraphicsApiPlatforms.NameOf(ShaderCompilerPlatform.None));
		}
	}
}
