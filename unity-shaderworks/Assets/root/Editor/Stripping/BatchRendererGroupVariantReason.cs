namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// What decided about a shader's BatchRendererGroup variants.
	/// </summary>
	internal enum BatchRendererGroupVariantReason
	{
		/// <summary>
		/// Nobody chose the shader or asked for it: as without ShaderWorks.
		/// </summary>
		UnitySetting,

		/// <summary>
		/// The user's choice for the build's target.
		/// </summary>
		ChosenForTarget,

		/// <summary>
		/// The user's choice for every target.
		/// </summary>
		ChosenForAllTargets,

		/// <summary>
		/// A package asked for the shader.
		/// </summary>
		Requested,

		/// <summary>
		/// A package asked for the shader, but Unity's setting is Strip All, which somebody chose on purpose.
		/// </summary>
		RequestRefused
	}
}
