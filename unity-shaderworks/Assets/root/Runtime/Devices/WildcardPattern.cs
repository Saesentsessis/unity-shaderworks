using System;
using System.Collections.Generic;

namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// Case-insensitive whole-string wildcard pattern: <c>*</c> any run, <c>?</c> one character, <c>[0-9a-f]</c> one
	/// character of a class (single characters and ranges of digits or letters; <c>\</c> escapes inside too; no negation),
	/// <c>|</c> between alternatives (none empty), <c>\</c> escapes the next character. Parsed once; matching
	/// allocates nothing (two-pointer wildcard matching, back to the last <c>*</c> on a mismatch, so no backtracking
	/// blow-up). Chosen over <c>System.Text.RegularExpressions</c> after a measurement (ShaderWorks'
	/// <c>docs/dev/PerPlatformStripping.md</c>, section 9).
	/// </summary>
	internal sealed class WildcardPattern : IStringPattern
	{
		private const byte Literal = 0;
		private const byte AnyOne = 1;
		private const byte AnyRun = 2;
		private const byte Class = 3;

		/// <summary>
		/// The pattern compiled, or false with what's wrong in <paramref name="error"/>.
		/// </summary>
		public static bool TryParse(string pattern, out WildcardPattern compiled, out string error)
		{
			try
			{
				compiled = new WildcardPattern(pattern);
				error = null;
				return true;
			}
			catch (ArgumentException exception)
			{
				compiled = null;
				error = exception.Message;
				return false;
			}
		}

		private static int ParseClass(string pattern, int open, List<char> ranges, out int start, out int count)
		{
			// In pairs (low, high).
			start = ranges.Count / 2;
			var i = open + 1;
			if (i < pattern.Length && (pattern[i] == '^' || pattern[i] == '!'))
				throw new ArgumentException($"The class at {open} starts with '{pattern[i]}': negated classes aren't " +
				                            "supported (escape it as \\" + pattern[i] + " to match it).");

			while (i < pattern.Length && pattern[i] != ']')
			{
				var low = ClassCharacter(pattern, ref i);
				var high = low;
				if (i + 2 < pattern.Length && pattern[i + 1] == '-' && pattern[i + 2] != ']')
				{
					i += 2;
					high = ClassCharacter(pattern, ref i);
					CheckRange(open, low, high);
				}

				ranges.Add(char.ToLowerInvariant(low));
				ranges.Add(char.ToLowerInvariant(high));
				i++;
			}

			if (i == pattern.Length)
				throw new ArgumentException($"'[' at {open} is never closed.");

			count = ranges.Count / 2 - start;
			if (count == 0)
				throw new ArgumentException($"The class at {open} is empty.");

			return i;
		}

		/// <summary>
		/// The class character at <paramref name="i"/>, after a <c>\</c> if it is one (moving <paramref name="i"/> to it).
		/// </summary>
		private static char ClassCharacter(string pattern, ref int i)
		{
			if (pattern[i] != '\\')
				return pattern[i];

			if (++i == pattern.Length)
				throw new ArgumentException("The pattern ends with an escape.");

			return pattern[i];
		}

		/// <summary>
		/// A range is two digits or two letters, in order (letters ignore case: <c>A-z</c> is <c>a-z</c>).
		/// </summary>
		private static void CheckRange(int open, char low, char high)
		{
			var digits = char.IsDigit(low) && char.IsDigit(high);
			var letters = char.IsLetter(low) && char.IsLetter(high);
			if (digits == false && letters == false)
				throw new ArgumentException($"The range {low}-{high} in the class at {open} isn't digits or letters.");

			if (char.ToLowerInvariant(high) < char.ToLowerInvariant(low))
				throw new ArgumentException($"The range {low}-{high} in the class at {open} is reversed.");
		}

		/// <summary>
		/// ASCII without a table lookup; the rest through the invariant culture.
		/// </summary>
		private static char ToLower(char c)
		{
			if (c < 0x80)
				return c is >= 'A' and <= 'Z' ? (char)(c | 0x20) : c;

			return char.ToLowerInvariant(c);
		}

		private readonly byte[] _kinds;
		private readonly char[] _chars;
		private readonly int[] _classStarts;
		private readonly int[] _classCounts;
		private readonly char[] _ranges;
		private readonly int[] _alternativeEnds;

		/// <exception cref="ArgumentException">The pattern is malformed: an unclosed, empty or negated class, a reversed range
		/// or one mixing digits and letters, an empty alternative, a trailing escape.</exception>
		public WildcardPattern(string pattern)
		{
			if (pattern == null)
				throw new ArgumentNullException(nameof(pattern));

			var kinds = new List<byte>(pattern.Length);
			var chars = new List<char>(pattern.Length);
			var classStarts = new List<int>(pattern.Length);
			var classCounts = new List<int>(pattern.Length);
			var ranges = new List<char>();
			var ends = new List<int>(2);

			for (var i = 0; i < pattern.Length; i++)
			{
				var c = pattern[i];
				switch (c)
				{
					case '|':
						if (kinds.Count == (ends.Count > 0 ? ends[^1] : 0))
							throw new ArgumentException($"The alternative before '|' at {i} is empty.");

						ends.Add(kinds.Count);
						continue;
					case '*':
						// Consecutive stars are one.
						if (kinds.Count == 0 || kinds[^1] != AnyRun || (ends.Count > 0 && ends[^1] == kinds.Count))
							Add(AnyRun, '\0', 0, 0);
						continue;
					case '?':
						Add(AnyOne, '\0', 0, 0);
						continue;
					case '[':
						i = ParseClass(pattern, i, ranges, out var start, out var count);
						Add(Class, '\0', start, count);
						continue;
					case '\\':
						if (++i == pattern.Length)
							throw new ArgumentException("The pattern ends with an escape.");
						c = pattern[i];
						break;
				}

				Add(Literal, char.ToLowerInvariant(c), 0, 0);
			}

			if (ends.Count > 0 && kinds.Count == ends[^1])
				throw new ArgumentException("The last alternative, after the final '|', is empty.");

			ends.Add(kinds.Count);

			_kinds = kinds.ToArray();
			_chars = chars.ToArray();
			_classStarts = classStarts.ToArray();
			_classCounts = classCounts.ToArray();
			_ranges = ranges.ToArray();
			_alternativeEnds = ends.ToArray();

			void Add(byte kind, char literal, int start, int count)
			{
				kinds.Add(kind);
				chars.Add(literal);
				classStarts.Add(start);
				classCounts.Add(count);
			}
		}

		public bool IsMatch(string text)
		{
			if (text == null)
				return false;

			var start = 0;
			foreach (var end in _alternativeEnds)
			{
				if (MatchesAlternative(text, start, end))
					return true;

				start = end;
			}

			return false;
		}

		private bool MatchesAlternative(string text, int start, int end)
		{
			var token = start;
			var position = 0;
			var starToken = -1;
			var starPosition = 0;

			while (position < text.Length)
			{
				if (token < end && _kinds[token] == AnyRun)
				{
					starToken = token++;
					starPosition = position;
				}
				else if (token < end && Accepts(token, ToLower(text[position])))
				{
					token++;
					position++;
				}
				else if (starToken >= 0)
				{
					token = starToken + 1;
					position = ++starPosition;
				}
				else
				{
					return false;
				}
			}

			while (token < end && _kinds[token] == AnyRun)
				token++;

			return token == end;
		}

		private bool Accepts(int token, char lower)
		{
			switch (_kinds[token])
			{
				case Literal:
					return _chars[token] == lower;
				case AnyOne:
					return true;
				default:
					var first = _classStarts[token] * 2;
					var last = first + _classCounts[token] * 2;
					for (var r = first; r < last; r += 2)
					{
						if (lower >= _ranges[r] && lower <= _ranges[r + 1])
							return true;
					}

					return false;
			}
		}
	}
}
