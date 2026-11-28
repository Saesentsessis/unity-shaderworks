using System;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// A report row's identity: pass name, stage and shader compiler platform, ordered by name (ordinal), so reports of two
	/// builds diff cleanly.
	/// </summary>
	internal readonly struct SnippetKey : IComparable<SnippetKey>, IEquatable<SnippetKey>
	{
		public readonly string Pass;
		public readonly string Stage;
		public readonly string Platform;

		public SnippetKey(string pass, string stage, string platform)
		{
			Pass = pass ?? string.Empty;
			Stage = stage ?? string.Empty;
			Platform = platform ?? string.Empty;
		}

		public int CompareTo(SnippetKey other)
		{
			var order = string.CompareOrdinal(Pass, other.Pass);
			if (order != 0)
				return order;

			order = string.CompareOrdinal(Stage, other.Stage);
			return order != 0 ? order : string.CompareOrdinal(Platform, other.Platform);
		}

		public bool Equals(SnippetKey other) => CompareTo(other) == 0;

		public override bool Equals(object obj) => obj is SnippetKey other && Equals(other);

		public override int GetHashCode() => HashCode.Combine(Pass, Stage, Platform);
	}
}
