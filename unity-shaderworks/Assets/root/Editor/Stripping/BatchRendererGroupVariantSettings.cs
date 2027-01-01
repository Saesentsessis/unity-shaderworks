using System;
using System.Collections.Generic;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// The project's choices about BatchRendererGroup variants in player builds. Holds only what the user chose, never what
	/// follows from it: packages added later and changes of Unity's setting then take effect by themselves.
	/// </summary>
	[Serializable]
	internal sealed class BatchRendererGroupVariantSettings
	{
		/// <summary>
		/// Layout version of the serialized data, for future migrations.
		/// </summary>
		public const int CurrentVersion = 1;

		/// <summary>
		/// The target name of choices for every build target.
		/// </summary>
		public const string AllTargets = "";

		[SerializeField] private int version = CurrentVersion;
		[SerializeField] private bool choosePerShader;
		[SerializeField] private bool logSummary = true;
		[SerializeField] private bool writeReport = true;
		[SerializeField] private List<BatchRendererGroupVariantSelection> selections = new();

		public int Version => version;

		/// <summary>
		/// Whether player builds decide per shader. Off, they do what Unity's setting says and never touch anything.
		/// </summary>
		public bool ChoosePerShader
		{
			get => choosePerShader;
			set => choosePerShader = value;
		}

		public bool LogSummary
		{
			get => logSummary;
			set => logSummary = value;
		}

		public bool WriteReport
		{
			get => writeReport;
			set => writeReport = value;
		}

		/// <summary>
		/// The choices per build target, only of those that have any.
		/// </summary>
		public IReadOnlyList<BatchRendererGroupVariantSelection> Selections => SelectionList;

		private List<BatchRendererGroupVariantSelection> SelectionList => selections ??= new List<BatchRendererGroupVariantSelection>();

		/// <summary>
		/// What was chosen for exactly this target (or for <see cref="AllTargets"/>).
		/// </summary>
		public BatchRendererGroupVariantChoice ChoiceOf(string targetName, string shaderName)
			=> Find(targetName)?.ChoiceOf(shaderName) ?? BatchRendererGroupVariantChoice.None;

		/// <summary>
		/// Ticks or unticks a shader for exactly this target (or for <see cref="AllTargets"/>), or takes the choice back.
		/// </summary>
		public void Choose(string targetName, string shaderName, BatchRendererGroupVariantChoice choice)
		{
			if (string.IsNullOrEmpty(shaderName))
				throw new ArgumentException("A choice needs a shader name.", nameof(shaderName));

			var selection = Find(targetName);
			if (selection == null)
			{
				if (choice == BatchRendererGroupVariantChoice.None)
					return;

				selection = new BatchRendererGroupVariantSelection(targetName);
				SelectionList.Add(selection);
				SelectionList.Sort((a, b) => string.CompareOrdinal(a?.Target, b?.Target));
			}

			selection.Choose(shaderName, choice);
			if (selection.IsEmpty)
				SelectionList.Remove(selection);
		}

		/// <summary>
		/// The choices of exactly this target (or of <see cref="AllTargets"/>), or null.
		/// </summary>
		public BatchRendererGroupVariantSelection Find(string targetName)
		{
			foreach (var selection in SelectionList)
			{
				if (selection != null && string.Equals(selection.Target, targetName, StringComparison.Ordinal))
					return selection;
			}

			return null;
		}
	}
}
