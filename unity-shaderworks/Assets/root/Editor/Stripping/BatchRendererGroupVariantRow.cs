namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// One shader on the settings page (<see cref="BatchRendererGroupVariantPage"/>).
	/// </summary>
	internal readonly struct BatchRendererGroupVariantRow
	{
		public readonly string ShaderName;

		/// <summary>
		/// What a build for the shown target does with the shader.
		/// </summary>
		public readonly bool Keep;

		/// <summary>
		/// Why, in words.
		/// </summary>
		public readonly string Reason;

		/// <summary>
		/// Whether the user chose it on the shown tab, so that the choice can be taken back there.
		/// </summary>
		public readonly bool IsChosenHere;

		/// <summary>
		/// Whether the project has no such shader (a package that was removed, a renamed shader).
		/// </summary>
		public readonly bool IsMissing;

		public BatchRendererGroupVariantRow(string shaderName, bool keep, string reason, bool isChosenHere, bool isMissing)
		{
			ShaderName = shaderName;
			Keep = keep;
			Reason = reason;
			IsChosenHere = isChosenHere;
			IsMissing = isMissing;
		}
	}
}
