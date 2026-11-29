namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// How many variants there were, how many were kept, and how many didn't fit the schema (kept as well).
	/// </summary>
	public struct VariantCounts
	{
		/// <summary>
		/// Sums, saturating at <c>long.MaxValue</c> (counts of huge passes can't wrap negative).
		/// </summary>
		public static VariantCounts operator +(VariantCounts a, VariantCounts b) => new()
		{
			Variants = AddSaturated(a.Variants, b.Variants),
			Kept = AddSaturated(a.Kept, b.Kept),
			Unrecognized = AddSaturated(a.Unrecognized, b.Unrecognized)
		};

		private static long AddSaturated(long a, long b) => b > 0 && a > long.MaxValue - b ? long.MaxValue : a + b;

		public long Variants;
		public long Kept;
		public long Unrecognized;

		public VariantCounts(long variants, long kept, long unrecognized)
		{
			Variants = variants;
			Kept = kept;
			Unrecognized = unrecognized;
		}
	}
}
