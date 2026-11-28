using System;
using System.Collections.Generic;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// <see cref="StrippingMode.Custom"/>: one set of ticked keyword values. The settings hold a default selection and
	/// optional overrides per build target and per graphics API inside a target (<see cref="ShaderStrippingSettings"/>).
	/// </summary>
	/// <remarks>
	/// Stores what is denied (rather than what is kept), so values a package adds later are kept. Targets and APIs are
	/// stored by name (<see cref="GraphicsApiPlatforms.TargetNameOf"/>, <c>GraphicsDeviceType</c> names); an override for
	/// a target or API this Editor doesn't know is kept and never applies.
	/// </remarks>
	[Serializable]
	public sealed class CustomSelection
	{
		[SerializeField] private string target = string.Empty;
		[SerializeField] private string graphicsApi = string.Empty;
		[SerializeField] private List<DeniedValues> denied = new();

		internal CustomSelection(string target, string graphicsApi, List<DeniedValues> denied = null)
		{
			this.target = target ?? string.Empty;
			this.graphicsApi = graphicsApi ?? string.Empty;
			this.denied = denied ?? new List<DeniedValues>();
		}

		/// <summary>
		/// The build target's name, or empty for the default selection.
		/// </summary>
		public string Target => target ?? string.Empty;

		/// <summary>
		/// The graphics API's name (<c>GraphicsDeviceType</c>), or empty for a whole target (and the default selection).
		/// </summary>
		public string GraphicsApi => graphicsApi ?? string.Empty;

		public bool IsDefault => Target.Length == 0;

		internal List<DeniedValues> Denied => denied ??= new List<DeniedValues>();

		/// <summary>
		/// Whether the value is not kept.
		/// </summary>
		public bool IsDenied(ShaderKeywordSchema schema, int groupIndex, int valueIndex)
		{
			var entry = Find(schema, schema.Groups[groupIndex]);
			if (entry == null)
				return false;

			var value = schema.Groups[groupIndex].Values[valueIndex];
			foreach (var id in entry.ValueIds)
			{
				if (value.Matches(id))
					return true;
			}

			return false;
		}

		/// <summary>
		/// Stops keeping the value.
		/// </summary>
		public void Deny(ShaderKeywordSchema schema, int groupIndex, int valueIndex) => Set(schema, groupIndex, valueIndex, true);

		/// <summary>
		/// Keeps the value again.
		/// </summary>
		public void Keep(ShaderKeywordSchema schema, int groupIndex, int valueIndex) => Set(schema, groupIndex, valueIndex, false);

		/// <summary>
		/// The pattern of the ticked values (every value of a group without saved choices).
		/// </summary>
		public VariantBits GetPattern(ShaderKeywordSchema schema)
		{
			var pattern = schema.AllValues;
			for (var g = 0; g < schema.Groups.Count; g++)
			{
				var group = schema.Groups[g];
				var kept = group.AllValues;
				for (var v = 0; v < group.Count; v++)
				{
					if (IsDenied(schema, g, v))
						kept &= ~(1UL << v);
				}

				pattern = schema.WithValues(pattern, group, kept);
			}

			return pattern;
		}

		/// <summary>
		/// Ticks exactly the values of <paramref name="pattern"/>, per group.
		/// </summary>
		public void SetPattern(ShaderKeywordSchema schema, in VariantBits pattern)
		{
			for (var g = 0; g < schema.Groups.Count; g++)
			{
				var values = schema.GetValues(pattern, g);
				for (var v = 0; v < schema.Groups[g].Count; v++)
					Set(schema, g, v, (values & (1UL << v)) == 0UL);
			}
		}

		/// <summary>
		/// Replaces this selection's choices with <paramref name="other"/>'s (a new override starts as what it replaces).
		/// </summary>
		public void CopyFrom(CustomSelection other)
		{
			Denied.Clear();
			foreach (var entry in other.Denied)
			{
				if (entry == null)
					continue;

				var copy = new DeniedValues(entry.SchemaId, entry.GroupId);
				copy.ValueIds.AddRange(entry.ValueIds);
				Denied.Add(copy);
			}
		}

		internal bool Is(string targetName, string apiName)
			=> string.Equals(Target, targetName ?? string.Empty, StringComparison.Ordinal)
			   && string.Equals(GraphicsApi, apiName ?? string.Empty, StringComparison.Ordinal);

		private void Set(ShaderKeywordSchema schema, int groupIndex, int valueIndex, bool isDenied)
		{
			var group = schema.Groups[groupIndex];
			var value = group.Values[valueIndex];
			var entry = Find(schema, group);

			if (entry == null)
			{
				if (isDenied == false)
					return;

				entry = new DeniedValues(schema.Id, group.Id);
				Denied.Add(entry);
			}

			entry.Canonicalize(schema, group);
			entry.ValueIds.RemoveAll(value.Matches);

			if (isDenied)
				entry.ValueIds.Add(value.Id);
		}

		private DeniedValues Find(ShaderKeywordSchema schema, KeywordGroup group)
		{
			foreach (var entry in Denied)
			{
				if (entry != null && schema.Matches(entry.SchemaId) && group.Matches(entry.GroupId))
					return entry;
			}

			return null;
		}
	}
}
