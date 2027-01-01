using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// The build targets this Editor can build for.
	/// </summary>
	internal static class InstalledBuildTargets
	{
		/// <summary>
		/// By target name (<see cref="GraphicsApiPlatforms.TargetNameOf"/>), in enum order.
		/// </summary>
		public static Dictionary<string, List<BuildTarget>> Find()
		{
			var targets = new Dictionary<string, List<BuildTarget>>(StringComparer.Ordinal);
			foreach (var field in typeof(BuildTarget).GetFields(BindingFlags.Public | BindingFlags.Static))
			{
				if (field.IsDefined(typeof(ObsoleteAttribute), false))
					continue;

				var target = (BuildTarget)field.GetValue(null);
				var group = BuildPipeline.GetBuildTargetGroup(target);
				if (group == BuildTargetGroup.Unknown || BuildPipeline.IsBuildTargetSupported(group, target) == false)
					continue;

				string name;
				try
				{
					name = GraphicsApiPlatforms.TargetNameOf(target);
				}
				catch (ArgumentException)
				{
					continue;
				}

				if (targets.TryGetValue(name, out var list) == false)
					targets.Add(name, list = new List<BuildTarget>());

				if (list.Contains(target) == false)
					list.Add(target);
			}

			return targets;
		}
	}
}
