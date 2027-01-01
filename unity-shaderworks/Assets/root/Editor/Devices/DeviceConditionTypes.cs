using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Compilation;
#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace Saesentsessis.Rendering.Devices.Editor
{
	/// <summary>
	/// The condition classes the Add Condition menu offers: every concrete, non-generic, <c>[Serializable]</c>
	/// <see cref="IDeviceCondition"/> with a public parameterless constructor, from <see cref="TypeCache"/>, by name; only
	/// from assemblies players get (a condition from an Editor-only or test assembly would be missing there, and its rule
	/// would match no device).
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Statics: the type list, rebuilt with the domain (TypeCache is per domain).
	[NoAutoStaticsCleanup]
#endif
	internal static class DeviceConditionTypes
	{
		private static List<Type> s_types;

		public static IReadOnlyList<Type> All
		{
			get
			{
				if (s_types != null)
					return s_types;

				s_types = new List<Type>();
				var playerAssemblies = PlayerAssemblyNames();
				foreach (var type in TypeCache.GetTypesDerivedFrom<IDeviceCondition>())
				{
					if (IsOffered(type) && playerAssemblies.Contains(type.Assembly.GetName().Name))
						s_types.Add(type);
				}

				s_types.Sort((a, b) => string.CompareOrdinal(DisplayName(a), DisplayName(b)));
				return s_types;
			}
		}

		/// <summary>
		/// "Graphics API", "Text", "Number": the class name without "Condition", as the inspector shows it, with "Api"
		/// spelled "API".
		/// </summary>
		public static string DisplayName(Type type)
		{
			var name = type.Name;
			if (name.EndsWith("Condition", StringComparison.Ordinal) && name.Length > "Condition".Length)
				name = name.Substring(0, name.Length - "Condition".Length);

			var words = ObjectNames.NicifyVariableName(name).Split(' ');
			for (var i = 0; i < words.Length; i++)
			{
				if (words[i] == "Api")
					words[i] = "API";
			}

			return string.Join(" ", words);
		}

		internal static bool IsOffered(Type type)
			=> type.IsClass && type.IsAbstract == false && type.IsGenericType == false && type.IsSerializable
			   && type.GetConstructor(Type.EmptyTypes) != null && typeof(UnityEngine.Object).IsAssignableFrom(type) == false;

		/// <summary>
		/// Names of the assemblies a player build compiles (test assemblies excluded).
		/// </summary>
		private static HashSet<string> PlayerAssemblyNames()
		{
			var names = new HashSet<string>();
			foreach (var assembly in CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies))
				names.Add(assembly.name);

			return names;
		}
	}
}
