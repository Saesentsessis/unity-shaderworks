using System;
using System.Collections.Generic;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Counts and removes BatchRendererGroup variants in the list a build hands the stripper. Generic, since Unity's entries
	/// can't be made in tests.
	/// </summary>
	internal static class BatchRendererGroupVariantFilter
	{
		public static int Count<T>(IList<T> variants, Predicate<T> isBatchRendererGroup)
		{
			var count = 0;
			for (var i = 0; i < variants.Count; i++)
			{
				if (isBatchRendererGroup(variants[i]))
					count++;
			}

			return count;
		}

		/// <summary>
		/// Removes them, keeping the order of the others.
		/// </summary>
		public static void Remove<T>(IList<T> variants, Predicate<T> isBatchRendererGroup)
		{
			var kept = 0;
			for (var i = 0; i < variants.Count; i++)
			{
				var variant = variants[i];
				if (isBatchRendererGroup(variant) == false)
					variants[kept++] = variant;
			}

			if (variants is List<T> list)
			{
				list.RemoveRange(kept, list.Count - kept);
				return;
			}

			for (var i = variants.Count - 1; i >= kept; i--)
				variants.RemoveAt(i);
		}
	}
}
