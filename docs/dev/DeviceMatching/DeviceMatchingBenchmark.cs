#if UNITY_EDITOR || FULUMA_MATCHER_WILDCARD || FULUMA_MATCHER_REGEX
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DeviceMatching
{
	/// <summary>
	/// Times and counts the allocations of building and matching device filter patterns, per implementation, over the
	/// cases in <c>Resources/DeviceMatchingCases.json</c>. Players run it with <c>-fulumaMatcherBenchmark</c> (logged as
	/// <c>[DeviceMatch]</c> lines, then the player quits); the Editor through <c>DeviceMatchingTools</c>.
	/// </summary>
	public static class DeviceMatchingBenchmark
	{
		public const string Argument = "-fulumaMatcherBenchmark";
		public const string LogTag = "[DeviceMatch] ";

		private static int _sink;

		public static List<string> Run(int constructIterations = 200, int matchIterations = 2000, int repetitions = 5,
			int allocationIterations = 50)
		{
			AllocationCounter.Initialize();
			var cases = DeviceMatchingCases.Load();
			var implementations = Implementations();
			var report = new List<string>
			{
				$"runtime: {Application.platform}, {SystemInfo.deviceModel}, {Backend}, {Application.unityVersion}; " +
				$"allocations: {AllocationCounter.Method}",
				$"cases: {cases.devices.Length} devices, {cases.rules.Length} rules ({cases.devices.Length * cases.rules.Length} matches per pass); " +
				$"iterations: construct {constructIterations}, match {matchIterations}, best and median of {repetitions}"
			};

			var fields = Fields(cases);

			// Cold first: the first patterns a process builds pay one-time setup (Regex's parser and caches).
			foreach (var (name, create) in implementations)
				report.Add(Cold(name, create, cases, fields));

			foreach (var (name, create) in implementations)
				report.Add(Validate(name, create, cases));

			foreach (var (name, create) in implementations)
			{
				report.Add(Warm(name, create, cases, fields, constructIterations, matchIterations, repetitions,
					allocationIterations));
			}

			report.Add($"sink {_sink}");
			return report;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void RunIfRequested()
		{
			if (Array.IndexOf(Environment.GetCommandLineArgs(), Argument) < 0)
				return;

			try
			{
				foreach (var line in Run())
					Debug.Log(LogTag + line);
			}
			catch (Exception exception)
			{
				Debug.LogError(LogTag + exception);
			}

			Debug.Log(LogTag + "done");
			Application.Quit();
		}

		private static string Backend
		{
			get
			{
#if ENABLE_IL2CPP
				return "IL2CPP";
#else
				return "Mono";
#endif
			}
		}

		private static List<(string name, Func<DeviceMatchingRule, IStringPattern> create)> Implementations()
		{
			var list = new List<(string, Func<DeviceMatchingRule, IStringPattern>)>();
#if UNITY_EDITOR || FULUMA_MATCHER_WILDCARD
			list.Add(("wildcard", rule => new WildcardPattern(rule.wildcard)));
#endif
#if UNITY_EDITOR || FULUMA_MATCHER_REGEX
			list.Add(("regex", rule => new RegexPattern(rule.regex)));
#if !ENABLE_IL2CPP
			list.Add(("regex compiled", rule => new RegexPattern(rule.regex, compiled: true)));
#endif
#endif
			return list;
		}

		/// <summary>
		/// Per rule, the matched field of every device.
		/// </summary>
		private static string[][] Fields(DeviceMatchingCases cases)
		{
			var fields = new string[cases.rules.Length][];
			for (var r = 0; r < fields.Length; r++)
			{
				fields[r] = new string[cases.devices.Length];
				for (var d = 0; d < cases.devices.Length; d++)
					fields[r][d] = cases.devices[d].Field(cases.rules[r].field);
			}

			return fields;
		}

		private static string Cold(string name, Func<DeviceMatchingRule, IStringPattern> create, DeviceMatchingCases cases,
			string[][] fields)
		{
			var patterns = new IStringPattern[cases.rules.Length];

			var allocated = AllocationCounter.Begin();
			var start = Stopwatch.GetTimestamp();
			for (var r = 0; r < patterns.Length; r++)
				patterns[r] = create(cases.rules[r]);
			var built = Stopwatch.GetTimestamp();
			var constructBytes = AllocationCounter.End(allocated);

			allocated = AllocationCounter.Begin();
			var matchStart = Stopwatch.GetTimestamp();
			for (var r = 0; r < patterns.Length; r++)
			for (var d = 0; d < fields[r].Length; d++)
				_sink += patterns[r].IsMatch(fields[r][d]) ? 1 : 0;
			var matched = Stopwatch.GetTimestamp();
			var matchBytes = AllocationCounter.End(allocated);

			return $"cold {name}: build {patterns.Length} patterns {Microseconds(built - start):F1} us ({constructBytes} B), " +
			       $"first match pass {Microseconds(matched - matchStart):F1} us ({matchBytes} B)";
		}

		private static string Validate(string name, Func<DeviceMatchingRule, IStringPattern> create, DeviceMatchingCases cases)
		{
			var wrong = new List<string>();
			foreach (var rule in cases.rules)
			{
				var pattern = create(rule);
				foreach (var device in cases.devices)
				{
					var expected = Array.IndexOf(rule.matches, device.id) >= 0;
					if (pattern.IsMatch(device.Field(rule.field)) != expected)
						wrong.Add($"{rule.name} / {device.id} (expected {(expected ? "match" : "no match")})");
				}
			}

			return wrong.Count == 0
				? $"valid {name}: every expected match, no other"
				: $"INVALID {name}: {string.Join("; ", wrong)}";
		}

		private static string Warm(string name, Func<DeviceMatchingRule, IStringPattern> create, DeviceMatchingCases cases,
			string[][] fields, int constructIterations, int matchIterations, int repetitions, int allocationIterations)
		{
			var rules = cases.rules;
			var patterns = new IStringPattern[rules.Length];
			var matchesPerPass = rules.Length * cases.devices.Length;

			var construct = new double[repetitions];
			for (var rep = 0; rep < repetitions; rep++)
			{
				var start = Stopwatch.GetTimestamp();
				for (var i = 0; i < constructIterations; i++)
				for (var r = 0; r < rules.Length; r++)
					patterns[r] = create(rules[r]);
				construct[rep] = Nanoseconds(Stopwatch.GetTimestamp() - start) / ((double)constructIterations * rules.Length);
			}

			var match = new double[repetitions];
			for (var rep = 0; rep < repetitions; rep++)
			{
				var start = Stopwatch.GetTimestamp();
				for (var i = 0; i < matchIterations; i++)
					MatchPass(patterns, fields);
				match[rep] = Nanoseconds(Stopwatch.GetTimestamp() - start) / ((double)matchIterations * matchesPerPass);
			}

			var allocated = AllocationCounter.Begin();
			for (var i = 0; i < allocationIterations; i++)
			for (var r = 0; r < rules.Length; r++)
				patterns[r] = create(rules[r]);
			var constructBytes = AllocationCounter.End(allocated) / (double)(allocationIterations * rules.Length);

			allocated = AllocationCounter.Begin();
			for (var i = 0; i < allocationIterations; i++)
				MatchPass(patterns, fields);
			var matchBytes = AllocationCounter.End(allocated) / (double)(allocationIterations * matchesPerPass);

			return $"warm {name}: build {Best(construct):F0} ns/pattern (median {Median(construct):F0}), {constructBytes:F0} B/pattern; " +
			       $"match {Best(match):F1} ns/match (median {Median(match):F1}), {matchBytes:F2} B/match";
		}

		private static void MatchPass(IStringPattern[] patterns, string[][] fields)
		{
			for (var r = 0; r < patterns.Length; r++)
			{
				var pattern = patterns[r];
				var row = fields[r];
				for (var d = 0; d < row.Length; d++)
					_sink += pattern.IsMatch(row[d]) ? 1 : 0;
			}
		}

		private static double Nanoseconds(long ticks) => ticks * (1e9 / Stopwatch.Frequency);

		private static double Microseconds(long ticks) => ticks * (1e6 / Stopwatch.Frequency);

		private static double Best(double[] values)
		{
			var best = double.MaxValue;
			foreach (var value in values)
				best = Math.Min(best, value);
			return best;
		}

		private static double Median(double[] values)
		{
			var sorted = (double[])values.Clone();
			Array.Sort(sorted);
			return sorted[sorted.Length / 2];
		}
	}
}
#endif
