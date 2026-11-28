using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine.Rendering;
#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace Saesentsessis.Shaders.Stripping
{
#if UNITY_6000_5_OR_NEWER
	// Immutable: the graphics API table, built once from the Editor's own enums.
	[NoAutoStaticsCleanup]
#endif
	/// <summary>
	/// Which shader compiler platform compiles a graphics API's shaders, and the build target names overrides are stored
	/// under.
	/// </summary>
	/// <remarks>
	/// Several APIs can share a compiler platform: Direct3D 11 and 12 share <c>D3D</c> until the Editor has a
	/// <c>D3D12</c> platform (6000.7), and OpenGL ES 3 covers WebGL 2. Entries are matched by name, so APIs and platforms
	/// that an Editor version lacks are simply absent.
	/// </remarks>
	public static class GraphicsApiPlatforms
	{
		private static readonly GraphicsApiPlatformName[] Names =
		{
			new("Direct3D11", "D3D"),
			new("Direct3D12", "D3D12", "D3D"),
			new("OpenGLES3", "GLES3x"),
			new("OpenGLCore", "OpenGLCore"),
			new("Metal", "Metal"),
			new("Vulkan", "Vulkan"),
			new("WebGPU", "WebGPU"),
			new("Switch", "Switch"),
			new("Switch2", "Switch2"),
			new("PlayStation4", "PS4"),
			new("PlayStation5", "PS5"),
			new("PlayStation5NGGC", "PS5NGGC"),
			new("XboxOne", "XboxOneD3D11"),
			new("XboxOneD3D12", "XboxOneD3D12"),
			new("GameCoreXboxOne", "GameCoreXboxOne"),
			new("GameCoreXboxSeries", "GameCoreXboxSeries")
		};

		private static readonly Dictionary<GraphicsDeviceType, ShaderCompilerPlatform> Table = CreateTable();

		/// <summary>
		/// The compiler platform of <paramref name="api"/>; false for APIs this table doesn't know.
		/// </summary>
		public static bool TryGetCompilerPlatform(GraphicsDeviceType api, out ShaderCompilerPlatform platform)
			=> Table.TryGetValue(api, out platform);

		/// <summary>
		/// The graphics APIs of <paramref name="target"/>'s player settings that compile for <paramref name="platform"/>,
		/// in the player settings' order. Empty for <c>None</c> or a platform none of them uses.
		/// </summary>
		public static List<GraphicsDeviceType> GraphicsApisOf(BuildTarget target, ShaderCompilerPlatform platform)
		{
			var apis = new List<GraphicsDeviceType>();
			if (platform == ShaderCompilerPlatform.None)
				return apis;

			foreach (var api in PlayerSettings.GetGraphicsAPIs(target))
			{
				if (TryGetCompilerPlatform(api, out var apiPlatform) && apiPlatform == platform && apis.Contains(api) == false)
					apis.Add(api);
			}

			return apis;
		}

		/// <summary>
		/// The name overrides are stored under for <paramref name="target"/>: its <see cref="NamedBuildTarget"/>'s name
		/// (Standalone, Android, iPhone, WebGL…).
		/// </summary>
		public static string TargetNameOf(BuildTarget target)
			=> NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target)).TargetName;

		private static Dictionary<GraphicsDeviceType, ShaderCompilerPlatform> CreateTable()
		{
			var table = new Dictionary<GraphicsDeviceType, ShaderCompilerPlatform>();
			foreach (var name in Names)
			{
				if (Enum.TryParse(name.Api, out GraphicsDeviceType api) == false)
					continue;

				if (Enum.TryParse(name.Platform, out ShaderCompilerPlatform platform)
				    || (name.Fallback != null && Enum.TryParse(name.Fallback, out platform)))
					table[api] = platform;
			}

			return table;
		}
	}
}
