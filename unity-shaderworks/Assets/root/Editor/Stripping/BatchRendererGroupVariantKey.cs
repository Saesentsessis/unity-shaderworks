using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// The part of <see cref="StrippingKey"/> about BatchRendererGroup variants: differs whenever a build would keep others.
	/// </summary>
	internal static class BatchRendererGroupVariantKey
	{
		/// <summary>
		/// Names no build target, or builds for two targets in turn would discard each other's data: it has the choices and
		/// requests for all of them.
		/// </summary>
		/// <param name="requestsByTarget">Per target name, the shader names with who asks for them.</param>
		public static string Of(BatchRendererGroupVariantSettings settings, BatchRendererGroupVariantMode mode, bool entitiesGraphicsInstalled,
			bool applied, IReadOnlyDictionary<string, SortedDictionary<string, string>> requestsByTarget)
		{
			// Builds do what Unity's setting says, and Unity notices by itself when that changes.
			if (settings.ChoosePerShader == false)
				return string.Empty;

			var text = new StringBuilder("BatchRendererGroup ").Append(mode).Append(' ').Append(entitiesGraphicsInstalled).Append(' ')
				.Append(applied).Append('\n').Append(JsonUtility.ToJson(settings)).Append('\n');

			foreach (var target in requestsByTarget)
			{
				text.Append(target.Key).Append('\n');
				foreach (var request in target.Value)
					text.Append(request.Key).Append(": ").Append(request.Value).Append('\n');
			}

			return text.ToString();
		}
	}
}
