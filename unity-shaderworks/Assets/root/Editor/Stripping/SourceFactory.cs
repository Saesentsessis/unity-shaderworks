using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Creates what packages implement for the stripper.
	/// </summary>
	internal static class SourceFactory
	{
		/// <summary>
		/// One instance of every implementation of <typeparamref name="T"/> in the project with a public parameterless
		/// constructor, in a stable order (by type name); one that can't be created is logged and skipped.
		/// </summary>
		/// <param name="consequence">What skipping one means, for the log.</param>
		public static List<T> CreateAll<T>(string consequence) where T : class
		{
			var types = new List<Type>();
			foreach (var type in TypeCache.GetTypesDerivedFrom<T>())
			{
				if (type.IsAbstract == false && type.IsInterface == false && type.ContainsGenericParameters == false
				    && type.GetConstructor(Type.EmptyTypes) != null)
					types.Add(type);
			}

			types.Sort((a, b) => string.CompareOrdinal(a.FullName, b.FullName));

			var sources = new List<T>(types.Count);
			foreach (var type in types)
			{
				try
				{
					sources.Add((T)Activator.CreateInstance(type));
				}
				catch (Exception exception)
				{
					Debug.LogError($"{StrippingSession.LogPrefix}Couldn't create {type.FullName}; {consequence}.\n{exception}");
				}
			}

			return sources;
		}
	}
}
