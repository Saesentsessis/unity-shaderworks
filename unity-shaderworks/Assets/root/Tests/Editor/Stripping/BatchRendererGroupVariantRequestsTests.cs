using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// How packages' requests are collected, good ones and broken ones.
	/// </summary>
	public class BatchRendererGroupVariantRequestsTests
	{
		private const BuildTarget Target = BuildTarget.StandaloneWindows64;

		private static string Collect(params IBatchRendererGroupVariantSource[] sources)
			=> string.Join("; ", BatchRendererGroupVariantRequests.Collect(sources, Target).Select(request => $"{request.Key}: {request.Value}"));

		[Test]
		public void Collect_SeveralPackages_SortsShadersAndNamesEveryPackage()
			=> Assert.AreEqual("A: One, Two; B: One; C: Two",
				Collect(new BatchRendererGroupRequestTestSource("One", "B", "A"), new BatchRendererGroupRequestTestSource("Two", "C", "A")));

		[Test]
		public void Collect_RepeatedAndEmptyNames_AreIgnored()
			=> Assert.AreEqual("A: One", Collect(new BatchRendererGroupRequestTestSource("One", "A", null, "A", string.Empty)));

		[Test]
		public void Collect_WithoutPackagesOrShaders_IsEmpty()
		{
			Assert.AreEqual(string.Empty, Collect());
			Assert.AreEqual(string.Empty, Collect(new BatchRendererGroupRequestTestSource("One")));
		}

		[Test]
		public void Collect_AsksForTheBuildTarget()
		{
			var source = new BatchRendererGroupRequestTestSource("One", (target, names) => names.Add(target.ToString()));

			Assert.AreEqual("StandaloneWindows64: One", Collect(source));
			Assert.AreEqual("Android", BatchRendererGroupVariantRequests.Collect(new[] { source }, BuildTarget.Android).Keys.Single());
		}

		[Test]
		public void Collect_APackageThatThrows_IsLoggedAndLeavesTheOthersAlone()
		{
			var broken = new BatchRendererGroupRequestTestSource("Broken", (_, names) =>
			{
				names.Add("Half");
				throw new InvalidOperationException("test");
			});
			LogAssert.Expect(LogType.Error, new Regex("BatchRendererGroupRequestTestSource couldn't name its shaders"));

			Assert.AreEqual("A: One", Collect(broken, new BatchRendererGroupRequestTestSource("One", "A")));
			Assert.IsEmpty(BatchRendererGroupVariantRequests.Collect(new[] { broken }, Target, false), "The settings page asks quietly.");
			LogAssert.NoUnexpectedReceived();
		}

		[TestCase(null)]
		[TestCase("")]
		public void Collect_APackageWithoutAName_IsNamedByItsType(string displayName)
			=> Assert.AreEqual("A: " + typeof(BatchRendererGroupRequestTestSource).FullName,
				Collect(new BatchRendererGroupRequestTestSource(displayName, "A")));

		[Test]
		public void CreateSources_FindsPublicConstructorsOnly()
		{
			var sources = BatchRendererGroupVariantRequests.CreateSources();

			Assert.IsTrue(sources.Any(source => source is BatchRendererGroupBuildTestSource));
			Assert.IsFalse(sources.Any(source => source is BatchRendererGroupRequestTestSource));
		}
	}
}
