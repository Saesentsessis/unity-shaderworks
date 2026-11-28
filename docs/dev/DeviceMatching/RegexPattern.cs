#if UNITY_EDITOR || FULUMA_MATCHER_REGEX
using System.Text.RegularExpressions;

namespace DeviceMatching
{
	/// <summary>
	/// A .NET regular expression, case-insensitive and culture-invariant; <c>IsMatch</c> searches (anchor with ^ and $).
	/// <paramref name="compiled"/> only changes anything where the runtime can emit code (Mono in the Editor); IL2CPP
	/// ignores it.
	/// </summary>
	public sealed class RegexPattern : IStringPattern
	{
		private readonly Regex _regex;

		public RegexPattern(string pattern, bool compiled = false)
		{
			var options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
			if (compiled)
				options |= RegexOptions.Compiled;

			_regex = new Regex(pattern, options);
		}

		public bool IsMatch(string text) => text != null && _regex.IsMatch(text);
	}
}
#endif
