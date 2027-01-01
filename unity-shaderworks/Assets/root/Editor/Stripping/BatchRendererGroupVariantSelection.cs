using System;
using System.Collections.Generic;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// The shaders the user ticked and unticked for one build target, or for all of them. Stored by name, sorted, so that the
	/// settings file changes only where a choice changed; names of missing shaders stay.
	/// </summary>
	[Serializable]
	internal sealed class BatchRendererGroupVariantSelection
	{
		private static void Set(List<string> sortedNames, string shaderName, bool contained)
		{
			var index = sortedNames.BinarySearch(shaderName, StringComparer.Ordinal);
			if (contained && index < 0)
				sortedNames.Insert(~index, shaderName);
			else if (contained == false && index >= 0)
				sortedNames.RemoveAt(index);
		}

		[SerializeField] private string target;
		[SerializeField] private List<string> kept = new();
		[SerializeField] private List<string> stripped = new();

		public BatchRendererGroupVariantSelection(string target)
		{
			this.target = target;
		}

		/// <summary>
		/// The build target's name (<see cref="GraphicsApiPlatforms.TargetNameOf"/>), or empty for every target.
		/// </summary>
		public string Target => target ?? string.Empty;

		public IReadOnlyList<string> Kept => KeptNames;

		public IReadOnlyList<string> Stripped => StrippedNames;

		public bool IsEmpty => KeptNames.Count == 0 && StrippedNames.Count == 0;

		private List<string> KeptNames => kept ??= new List<string>();

		private List<string> StrippedNames => stripped ??= new List<string>();

		public BatchRendererGroupVariantChoice ChoiceOf(string shaderName)
		{
			// Not by binary search: a merge in version control may have mixed up the order.
			if (KeptNames.Contains(shaderName))
				return BatchRendererGroupVariantChoice.Keep;

			return StrippedNames.Contains(shaderName) ? BatchRendererGroupVariantChoice.Strip : BatchRendererGroupVariantChoice.None;
		}

		public void Choose(string shaderName, BatchRendererGroupVariantChoice choice)
		{
			KeptNames.Sort(StringComparer.Ordinal);
			StrippedNames.Sort(StringComparer.Ordinal);
			Set(KeptNames, shaderName, choice == BatchRendererGroupVariantChoice.Keep);
			Set(StrippedNames, shaderName, choice == BatchRendererGroupVariantChoice.Strip);
		}
	}
}
