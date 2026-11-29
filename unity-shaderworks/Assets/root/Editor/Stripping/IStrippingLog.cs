namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Where <see cref="ShaderState"/> reports its warnings: the build's <see cref="StrippingSession"/> (once per message),
	/// or a list in tests.
	/// </summary>
	internal interface IStrippingLog
	{
		void Warn(string message);
	}
}
