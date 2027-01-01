using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// What packages ask for through <see cref="IBatchRendererGroupVariantSource"/>.
	/// </summary>
	internal static class BatchRendererGroupVariantRequests
	{
		public static List<IBatchRendererGroupVariantSource> CreateSources()
			=> SourceFactory.CreateAll<IBatchRendererGroupVariantSource>("the BatchRendererGroup variants it needs are not kept");

		/// <summary>
		/// The requested shader names for <paramref name="target"/>, sorted, each with the packages that ask for it
		/// ("Unity XPBD, Other"). A source that fails is left out as a whole.
		/// </summary>
		/// <param name="logErrors">Off where the same sources are asked again and again.</param>
		public static SortedDictionary<string, string> Collect(IReadOnlyList<IBatchRendererGroupVariantSource> sources, BuildTarget target,
			bool logErrors = true)
		{
			var requests = new SortedDictionary<string, string>(StringComparer.Ordinal);
			var names = new List<string>();
			foreach (var source in sources)
			{
				names.Clear();
				string displayName;
				try
				{
					displayName = source.DisplayName;
					source.CollectShaders(target, names);
				}
				catch (Exception exception)
				{
					if (logErrors)
						Debug.LogError($"{StrippingSession.LogPrefix}{source.GetType().FullName} couldn't name its shaders; the " +
						               $"BatchRendererGroup variants it needs are not kept.\n{exception}");

					continue;
				}

				if (string.IsNullOrEmpty(displayName))
					displayName = source.GetType().FullName;

				foreach (var name in new SortedSet<string>(names, StringComparer.Ordinal))
				{
					if (string.IsNullOrEmpty(name))
						continue;

					requests[name] = requests.TryGetValue(name, out var others) ? others + ", " + displayName : displayName;
				}
			}

			return requests;
		}
	}
}
