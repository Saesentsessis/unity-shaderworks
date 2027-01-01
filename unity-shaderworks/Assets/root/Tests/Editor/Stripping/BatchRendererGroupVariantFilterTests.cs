using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using NUnit.Framework;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// Removing variants from a build's list; uppercase letters stand for BatchRendererGroup variants.
	/// </summary>
	public class BatchRendererGroupVariantFilterTests
	{
		[TestCase("", 0, "")]
		[TestCase("abc", 0, "abc")]
		[TestCase("aBc", 1, "ac")]
		[TestCase("ABcD", 3, "c")]
		[TestCase("aBCd", 2, "ad")]
		[TestCase("abC", 1, "ab")]
		[TestCase("ABC", 3, "")]
		public void CountAndRemove_KeepTheOrderOfTheOthers(string variants, int count, string kept)
		{
			// Unity hands over a List; other implementations of the interface have to work as well.
			foreach (var list in new IList<char>[] { variants.ToList(), new ObservableCollection<char>(variants) })
			{
				Assert.AreEqual(count, BatchRendererGroupVariantFilter.Count(list, char.IsUpper));
				BatchRendererGroupVariantFilter.Remove(list, char.IsUpper);
				Assert.AreEqual(kept, new string(list.ToArray()), list.GetType().Name);
			}
		}
	}
}
