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
	/// <summary>
	/// Which shader compiler platform compiles a graphics API's shaders, the build target names overrides are stored
	/// under, and stable platform names for logs and reports.
	/// </summary>
	/// <remarks>
	/// Several APIs can share a compiler platform: Direct3D 11 and 12 share <c>D3D</c> until the Editor has a
	/// <c>D3D12</c> platform (6000.7), and OpenGL ES 3 covers WebGL 2. Entries are matched by name, so APIs and platforms
	/// that an Editor version lacks are simply absent.
	/// </remarks>
#if UNITY_6000_5_OR_NEWER
	// Immutable: the graphics API table and platform names, built once from the Editor's own enums.
	[NoAutoStaticsCleanup]
#endif
	public static class GraphicsApiPlatforms
	{
		private static readonly GraphicsApiPlatformName[] Names =
		{
			new("Direct3D11", "D3D", "D3D11"),
			new("Direct3D12", "D3D12", "D3D"),
			new("OpenGLES3", "GLES3x"),
			new("OpenGLES2", "GLES20"),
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
		/// One name per platform value: <c>ToString</c> of a value with two names (6000.7's <c>D3D11</c> = <c>D3D</c>)
		/// isn't guaranteed to pick the same one, and reports must not change between Editor versions.
		/// </summary>
		private static readonly Dictionary<ShaderCompilerPlatform, string> PlatformNames = CreatePlatformNames();

		/// <summary>
		/// The compiler platform of <paramref name="api"/>; false for APIs this table doesn't know.
		/// </summary>
		public static bool TryGetCompilerPlatform(GraphicsDeviceType api, out ShaderCompilerPlatform platform)
			=> Table.TryGetValue(api, out platform);

		/// <summary>
		/// Whether <paramref name="graphicsApi"/> (a <c>GraphicsDeviceType</c> name) is an API of this Editor that the table
		/// maps to a compiler platform.
		/// </summary>
		public static bool IsMapped(string graphicsApi)
			=> Enum.TryParse(graphicsApi, out GraphicsDeviceType api) && Table.ContainsKey(api);

		/// <summary>
		/// The platform's stable name (<c>D3D</c>, <c>GLES3x</c>, <c>Vulkan</c>…), the same on every Editor version.
		/// </summary>
		public static string NameOf(ShaderCompilerPlatform platform)
			=> PlatformNames.TryGetValue(platform, out var name) ? name : platform.ToString();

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

		private static Dictionary<ShaderCompilerPlatform, string> CreatePlatformNames()
		{
			var names = new Dictionary<ShaderCompilerPlatform, string>();
			foreach (var name in Enum.GetNames(typeof(ShaderCompilerPlatform)))
			{
				var platform = (ShaderCompilerPlatform)Enum.Parse(typeof(ShaderCompilerPlatform), name);

				// The older name wins where an Editor added an alias.
				if (names.ContainsKey(platform) == false || name == "D3D")
					names[platform] = name;
			}

			return names;
		}
	}
}
