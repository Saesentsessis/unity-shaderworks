using System;
using System.Collections.Generic;
using UnityEditor;
#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace Saesentsessis.Rendering.Devices.Editor
{
	/// <summary>
	/// The condition classes the Add Condition menu offers: every concrete, non-generic, <c>[Serializable]</c>
	/// <see cref="IDeviceCondition"/> with a public parameterless constructor, from <see cref="TypeCache"/>, by name.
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
				foreach (var type in TypeCache.GetTypesDerivedFrom<IDeviceCondition>())
				{
					if (IsOffered(type))
						s_types.Add(type);
				}

				s_types.Sort((a, b) => string.CompareOrdinal(DisplayName(a), DisplayName(b)));
				return s_types;
			}
		}

		/// <summary>
		/// "Graphics API", "Text", "Number": the class name without "Condition", as the inspector shows it.
		/// </summary>
		public static string DisplayName(Type type)
		{
			var name = type.Name;
			if (name.EndsWith("Condition", StringComparison.Ordinal) && name.Length > "Condition".Length)
				name = name.Substring(0, name.Length - "Condition".Length);

			return ObjectNames.NicifyVariableName(name);
		}

		internal static bool IsOffered(Type type)
			=> type.IsClass && type.IsAbstract == false && type.IsGenericType == false && type.IsSerializable
			   && type.GetConstructor(Type.EmptyTypes) != null && typeof(UnityEngine.Object).IsAssignableFrom(type) == false;
	}
}
