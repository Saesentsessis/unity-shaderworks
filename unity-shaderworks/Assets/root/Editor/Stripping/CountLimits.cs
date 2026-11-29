namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// When <see cref="PassVariantCounter"/> enumerates, counts from boxes, or gives up (tests pass small ones).
	/// </summary>
	internal readonly struct CountLimits
	{
		/// <summary>
		/// The preview's limits, measured on an i5-11400F: enumeration ~15-75 ns per variant (Burst), a box attempt bounded
		/// to tens of milliseconds.
		/// </summary>
		public static CountLimits Default => new(1L << 16, 4096, 1L << 20, 1L << 26);

		/// <summary>
		/// Passes with at most this many variants are enumerated (a few milliseconds).
		/// </summary>
		public readonly long EnumerationLimit;

		/// <summary>
		/// The most disjoint boxes a box count may build.
		/// </summary>
		public readonly int MaxBoxes;

		/// <summary>
		/// The most box subtractions a box count may do.
		/// </summary>
		public readonly long MaxSubtractions;

		/// <summary>
		/// The most variants a pass is enumerated with when box counting gives up (about 2 s with Burst); past it the pass
		/// isn't counted.
		/// </summary>
		public readonly long EnumerationCeiling;

		public CountLimits(long enumerationLimit, int maxBoxes, long maxSubtractions, long enumerationCeiling)
		{
			EnumerationLimit = enumerationLimit;
			MaxBoxes = maxBoxes;
			MaxSubtractions = maxSubtractions;
			EnumerationCeiling = enumerationCeiling;
		}
	}
}
