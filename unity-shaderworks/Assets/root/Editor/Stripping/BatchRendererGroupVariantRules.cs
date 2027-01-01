using System;
using System.Collections.Generic;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Which shaders keep their BatchRendererGroup variants in a build for one target. The first of these with an answer
	/// decides: the user's choice for the target, the user's choice for all targets, Unity's setting if it is Strip All, a
	/// package's request, Unity's setting.
	/// </summary>
	internal sealed class BatchRendererGroupVariantRules
	{
		private readonly BatchRendererGroupVariantSelection _targetSelection;
		private readonly BatchRendererGroupVariantSelection _allTargetsSelection;
		private readonly IReadOnlyDictionary<string, string> _requests;
		private readonly BatchRendererGroupVariantMode _mode;

		/// <param name="requests">Shader names with the packages that ask for them (<see cref="BatchRendererGroupVariantRequests"/>).</param>
		public BatchRendererGroupVariantRules(BatchRendererGroupVariantSettings settings, string targetName,
			BatchRendererGroupVariantMode mode, bool entitiesGraphicsInstalled, IReadOnlyDictionary<string, string> requests)
		{
			_targetSelection = string.IsNullOrEmpty(targetName) ? null : settings.Find(targetName);
			_allTargetsSelection = settings.Find(BatchRendererGroupVariantSettings.AllTargets);
			_requests = requests;
			_mode = mode;
			UnityKeeps = mode == BatchRendererGroupVariantMode.KeepAll
			             || (mode == BatchRendererGroupVariantMode.KeepIfEntitiesGraphics && entitiesGraphicsInstalled);

			var names = new SortedSet<string>(requests.Keys, StringComparer.Ordinal);
			AddNames(names, _targetSelection);
			AddNames(names, _allTargetsSelection);
			NamedShaders = new List<string>(names);

			foreach (var name in NamedShaders)
			{
				if (Of(name).Keep == UnityKeeps)
					continue;

				DiffersFromUnity = true;
				break;
			}
		}

		/// <summary>
		/// Whether Unity's own setting keeps the variants of every shader.
		/// </summary>
		public bool UnityKeeps { get; }

		/// <summary>
		/// The shaders that were chosen or asked for, sorted. All others get Unity's answer.
		/// </summary>
		public IReadOnlyList<string> NamedShaders { get; }

		/// <summary>
		/// Whether any shader gets another answer than Unity's. If none does, a build has nothing to do.
		/// </summary>
		public bool DiffersFromUnity { get; }

		/// <summary>
		/// Whether Unity would strip variants that have to be kept, so its setting has to be switched for the build.
		/// </summary>
		public bool NeedsSwitch => DiffersFromUnity && UnityKeeps == false;

		public BatchRendererGroupVariantDecision Of(string shaderName)
		{
			_requests.TryGetValue(shaderName, out var requestedBy);

			var choice = _targetSelection?.ChoiceOf(shaderName) ?? BatchRendererGroupVariantChoice.None;
			if (choice != BatchRendererGroupVariantChoice.None)
				return new BatchRendererGroupVariantDecision(choice == BatchRendererGroupVariantChoice.Keep,
					BatchRendererGroupVariantReason.ChosenForTarget, requestedBy);

			choice = _allTargetsSelection?.ChoiceOf(shaderName) ?? BatchRendererGroupVariantChoice.None;
			if (choice != BatchRendererGroupVariantChoice.None)
				return new BatchRendererGroupVariantDecision(choice == BatchRendererGroupVariantChoice.Keep,
					BatchRendererGroupVariantReason.ChosenForAllTargets, requestedBy);

			if (requestedBy == null)
				return new BatchRendererGroupVariantDecision(UnityKeeps, BatchRendererGroupVariantReason.UnitySetting, null);

			return _mode == BatchRendererGroupVariantMode.StripAll
				? new BatchRendererGroupVariantDecision(false, BatchRendererGroupVariantReason.RequestRefused, requestedBy)
				: new BatchRendererGroupVariantDecision(true, BatchRendererGroupVariantReason.Requested, requestedBy);
		}

		private static void AddNames(SortedSet<string> names, BatchRendererGroupVariantSelection selection)
		{
			if (selection == null)
				return;

			names.UnionWith(selection.Kept);
			names.UnionWith(selection.Stripped);
		}
	}
}
