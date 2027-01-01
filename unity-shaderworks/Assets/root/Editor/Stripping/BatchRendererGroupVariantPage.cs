using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// What the settings page shows for one tab, without drawing it (<see cref="BatchRendererGroupVariantSettingsGui"/>).
	/// </summary>
	internal sealed class BatchRendererGroupVariantPage
	{
		private const string MissingNote = "not in this project";

		public static bool HasVariants(Shader shader)
			=> shader != null && shader.keywordSpace.FindKeyword(BatchRendererGroupVariantBuild.Keyword).isValid;

		/// <summary>
		/// The names of all shaders in the project and its packages that have BatchRendererGroup variants, sorted. Loads every
		/// shader.
		/// </summary>
		/// <param name="onProgress">Gets the share done so far; returning true stops the search.</param>
		public static List<string> FindShaders(Func<float, bool> onProgress = null)
		{
			var names = new SortedSet<string>(StringComparer.Ordinal);
			var guids = AssetDatabase.FindAssets("t:Shader");
			for (var i = 0; i < guids.Length; i++)
			{
				if (onProgress != null && onProgress((float)i / guids.Length))
					break;

				var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guids[i]));
				if (HasVariants(shader))
					names.Add(shader.name);
			}

			return new List<string>(names);
		}

		private readonly Func<string, bool> _shaderExists;

		/// <param name="shaderExists">Whether the project has a shader of this name.</param>
		public BatchRendererGroupVariantPage(Func<string, bool> shaderExists)
		{
			_shaderExists = shaderExists;
		}

		/// <summary>
		/// Shaders that packages ask for.
		/// </summary>
		public List<BatchRendererGroupVariantRow> Requested { get; } = new();

		/// <summary>
		/// Other shaders that the user chose.
		/// </summary>
		public List<BatchRendererGroupVariantRow> Chosen { get; } = new();

		/// <summary>
		/// The rest of the shaders found in the project.
		/// </summary>
		public List<BatchRendererGroupVariantRow> Others { get; } = new();

		/// <summary>
		/// Whether Unity's setting keeps the variants of all shaders nobody chose or asked for.
		/// </summary>
		public bool UnityKeeps { get; private set; }

		/// <param name="targetName">The shown target, or <see cref="BatchRendererGroupVariantSettings.AllTargets"/>.</param>
		/// <param name="found">Shaders of the project (<see cref="FindShaders"/>).</param>
		public void Refresh(BatchRendererGroupVariantSettings settings, string targetName, BatchRendererGroupVariantMode mode,
			bool entitiesGraphicsInstalled, IReadOnlyDictionary<string, string> requests, IReadOnlyList<string> found)
		{
			Requested.Clear();
			Chosen.Clear();
			Others.Clear();

			var rules = new BatchRendererGroupVariantRules(settings, targetName, mode, entitiesGraphicsInstalled, requests);
			UnityKeeps = rules.UnityKeeps;

			foreach (var name in rules.NamedShaders)
				(requests.ContainsKey(name) ? Requested : Chosen).Add(CreateRow(settings, targetName, rules, name));

			var named = new HashSet<string>(rules.NamedShaders, StringComparer.Ordinal);
			foreach (var name in found)
			{
				if (named.Contains(name) == false)
					Others.Add(CreateRow(settings, targetName, rules, name));
			}
		}

		private BatchRendererGroupVariantRow CreateRow(BatchRendererGroupVariantSettings settings, string targetName,
			BatchRendererGroupVariantRules rules, string shaderName)
		{
			var decision = rules.Of(shaderName);
			var isChosenHere = settings.ChoiceOf(targetName, shaderName) != BatchRendererGroupVariantChoice.None;
			var reason = decision.Describe();

			if (decision.Reason == BatchRendererGroupVariantReason.ChosenForAllTargets && isChosenHere == false)
				reason += " on the Default tab";

			if (decision.RequestedBy != null && isChosenHere)
				reason += ", requested by " + decision.RequestedBy;

			var isMissing = _shaderExists(shaderName) == false;
			return new BatchRendererGroupVariantRow(shaderName, decision.Keep, isMissing ? MissingNote : reason, isChosenHere, isMissing);
		}
	}
}
