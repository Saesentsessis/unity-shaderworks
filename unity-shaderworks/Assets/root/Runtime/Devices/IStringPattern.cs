namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// A compiled text pattern of a <see cref="TextCondition"/>. The syntax lives behind it (today only
	/// <see cref="WildcardPattern"/>), so the conditions don't depend on it.
	/// </summary>
	internal interface IStringPattern
	{
		/// <summary>
		/// Whether the whole of <paramref name="text"/> matches (false for null).
		/// </summary>
		bool IsMatch(string text);
	}
}
