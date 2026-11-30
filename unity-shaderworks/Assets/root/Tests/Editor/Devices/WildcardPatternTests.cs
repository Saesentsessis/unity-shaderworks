using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Saesentsessis.Rendering.Devices.Tests
{
	/// <summary>
	/// The wildcard syntax of text conditions: whole-string, case-insensitive matching with runs, single characters,
	/// classes, alternatives and escapes, and the errors of malformed patterns.
	/// </summary>
	public class WildcardPatternTests
	{
		[TestCase("Mali-G52 MC2", "Mali-G52 MC2", true)]
		[TestCase("mali-g52 mc2", "Mali-G52 MC2", true)]
		[TestCase("Mali-G52", "Mali-G52 MC2", false)]
		[TestCase("Mali-G52*", "Mali-G52 MC2", true)]
		[TestCase("*G52*", "Mali-G52 MC2", true)]
		[TestCase("*", "", true)]
		[TestCase("", "", true)]
		[TestCase("", "x", false)]
		[TestCase("?", "", false)]
		[TestCase("Mali-G??", "Mali-G52", true)]
		[TestCase("Mali-G??", "Mali-G5", false)]
		[TestCase("Adreno (TM) 6[0-9][0-9]", "Adreno (TM) 640", true)]
		[TestCase("Adreno (TM) 6[0-9][0-9]", "Adreno (TM) 6a0", false)]
		[TestCase("[a-cX]*", "xylophone", true)]
		[TestCase("[a-cX]*", "dog", false)]
		[TestCase("ARM|Qualcomm", "qualcomm", true)]
		[TestCase("ARM|Qualcomm", "ARM Mali", false)]
		[TestCase("a*b*c", "aXXbYYc", true)]
		[TestCase("a*b*c", "aXXbYYcd", false)]
		[TestCase("*a*a*a*a*b", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", false)]
		[TestCase(@"\*literal", "*literal", true)]
		[TestCase(@"\*literal", "Xliteral", false)]
		[TestCase(@"a\|b", "a|b", true)]
		[TestCase("Ä*", "äpfel", true)]
		[TestCase(@"[\]]", "]", true)]
		[TestCase(@"[a\-z]", "-", true)]
		[TestCase(@"[a\-z]", "z", true)]
		[TestCase(@"[a\-z]", "b", false)]
		[TestCase("[a|b]", "|", true)]
		[TestCase("[A-z]x", "Qx", true)]
		[TestCase("*|*", "", true)]
		[TestCase("a*|b", "b", true)]
		[TestCase("a*|b", "ab", true)]
		[TestCase("**", "anything", true)]
		[TestCase(@"\\", "\\", true)]
		[TestCase(@"\[0x8*", "[0x80000000]", true)]
		[TestCase(@"\^3", "^3", true)]
		public void Matches_TheWholeStringIgnoringCase(string pattern, string text, bool expected)
		{
			Assert.AreEqual(expected, new WildcardPattern(pattern).IsMatch(text));
		}

		[Test]
		public void Null_NeverMatches()
		{
			Assert.IsFalse(new WildcardPattern("*").IsMatch(null));
		}

		[TestCase("[0-9")]
		[TestCase("[]")]
		[TestCase("[9-0]")]
		[TestCase("[Z-a]")]
		[TestCase("[0-z]")]
		[TestCase("[a-9]")]
		[TestCase("[^0-9]")]
		[TestCase("[!a]")]
		[TestCase(@"[a\")]
		[TestCase("ARM|")]
		[TestCase("|ARM")]
		[TestCase("a||b")]
		[TestCase(@"trailing\")]
		public void Malformed_PatternsReportTheirError(string pattern)
		{
			Assert.Throws<ArgumentException>(() => _ = new WildcardPattern(pattern));
			Assert.IsFalse(WildcardPattern.TryParse(pattern, out var compiled, out var error));
			Assert.IsNull(compiled);
			Assert.IsNotEmpty(error);
			StringAssert.DoesNotContain(pattern, error, "The pattern is right above the message: it isn't repeated.");
		}

		// The matcher measurement's rules, against its devices: exactly the expected ones match.
		[Test]
		public void CapturedCases_MatchExactlyTheirDevices()
		{
			var cases = DeviceCases.Load();
			Assert.AreEqual(12, cases.devices.Length);
			Assert.AreEqual(15, cases.rules.Length);
			foreach (var rule in cases.rules)
			{
				var pattern = new WildcardPattern(rule.wildcard);
				var field = DeviceCases.FieldOf(rule.field);
				var matched = new List<string>();
				foreach (var device in cases.devices)
				{
					if (pattern.IsMatch(DeviceCases.DescriptionOf(device).TextOf(field)))
						matched.Add(device.id);
				}

				CollectionAssert.AreEquivalent(rule.matches, matched, rule.name);
			}
		}
	}
}
