namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// How <see cref="PassVariantCounter"/> counted a pass.
	/// </summary>
	internal enum CountMethod
	{
		/// <summary>
		/// Small enough to enumerate.
		/// </summary>
		Enumerated,

		/// <summary>
		/// Counted from the patterns.
		/// </summary>
		Boxes,

		/// <summary>
		/// The box count hit a limit; enumerated instead.
		/// </summary>
		BoxesThenEnumerated,

		/// <summary>
		/// The box count hit a limit and the pass is past the enumeration ceiling: only its variants are known.
		/// </summary>
		Uncounted
	}
}
