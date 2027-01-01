using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// A short text that differs whenever a build would strip differently for a reason no asset in the player shows:
	/// settings, shader variant collections, schemas and package versions. The same in every Editor session.
	/// </summary>
	/// <remarks>
	/// Render pipeline assets and renderer features aren't part of it: they are in the player, so Unity sees them change.
	/// </remarks>
	internal static class StrippingKey
	{
		/// <param name="batchRendererGroupVariants">What decides about them (<see cref="BatchRendererGroupVariantKey"/>).</param>
		public static string Of(IReadOnlyList<IShaderStrippingSource> sources, string batchRendererGroupVariants = "")
		{
			var text = new StringBuilder();
			AppendVersion(text, typeof(StrippingKey));
			text.Append(batchRendererGroupVariants);
			foreach (var source in sources)
			{
				try
				{
					Append(text, source);
				}
				catch (Exception exception)
				{
					// The build itself reports it and keeps the source's variants.
					text.Append(source.GetType().FullName).Append(' ').Append(exception.GetType().Name).Append('\n');
				}
			}

			return Hash128.Compute(text.ToString()).ToString();
		}

		private static void Append(StringBuilder text, IShaderStrippingSource source)
		{
			if (source.Schemas.Count == 0)
				return;

			AppendVersion(text, source.GetType());
			foreach (var schema in source.Schemas)
				Append(text, schema);

			var settings = source.Settings;
			if (settings == null)
				return;

			// All of them: a build that is asked for a new report has to strip again to write it.
			text.Append(EditorJsonUtility.ToJson(settings)).Append('\n');
			foreach (var collection in settings.Collections)
			{
				if (collection == null)
					continue;

				var path = AssetDatabase.GetAssetPath(collection);
				text.Append(path).Append(' ').Append(AssetDatabase.GetAssetDependencyHash(path).ToString()).Append('\n');
			}
		}

		private static void Append(StringBuilder text, ShaderKeywordSchema schema)
		{
			text.Append(schema.Id).Append(' ').Append(schema.ShaderName).Append('\n');
			foreach (var group in schema.Groups)
			{
				text.Append(group.Id);
				foreach (var value in group.Values)
					text.Append(' ').Append(value.Id);

				text.Append('\n');
			}
		}

		private static void AppendVersion(StringBuilder text, Type type)
			=> text.Append(type.FullName).Append(' ').Append(PackageInfo.FindForAssembly(type.Assembly)?.version).Append('\n');
	}
}
