#if UNITY_EDITOR || FULUMA_MATCHER_WILDCARD || FULUMA_MATCHER_REGEX
using System;
using Unity.Profiling;
using UnityEngine.Profiling;
using UnityEngine.Scripting;

namespace DeviceMatching
{
	/// <summary>
	/// Managed bytes allocated between <see cref="Begin"/> and <see cref="End"/> on this thread. Uses
	/// <c>GC.GetAllocatedBytesForCurrentThread</c> when a self-test shows it counts (Boehm, Unity's GC, returns 0); else
	/// Unity's "GC Allocated In Frame" counter (the frame doesn't advance inside one measurement); else the managed heap's
	/// growth with the GC disabled (players); otherwise nothing (<see cref="Available"/> false).
	/// </summary>
	public static class AllocationCounter
	{
		private const int ProbeBytes = 64 * 1024;

		private static int _mode = -1;
		private static ProfilerRecorder _frameAllocations;

		public static string Method => _mode switch
		{
			0 => "GC.GetAllocatedBytesForCurrentThread",
			1 => "managed heap growth with the GC disabled",
			2 => "ProfilerRecorder GC Allocated In Frame",
			3 => "managed heap growth, GC enabled (a collection inside a measurement would hide bytes)",
			_ => "unavailable"
		};

		public static bool Available => _mode >= 0;

		public static void Initialize()
		{
			if (ProbeThreadCounter())
			{
				_mode = 0;
				return;
			}

			_mode = 2;
			if (ProbeFrameCounter())
				return;

			_mode = 1;
			if (ProbeHeapGrowth())
				return;

			_mode = 3;
			if (ProbeHeapGrowth() == false)
				_mode = -1;
		}

		public static long Begin()
		{
			switch (_mode)
			{
				case 0:
					return GC.GetAllocatedBytesForCurrentThread();
				case 1:
					GarbageCollector.GCMode = GarbageCollector.Mode.Disabled;
					return Profiler.GetMonoUsedSizeLong();
				case 2:
					return _frameAllocations.CurrentValue;
				case 3:
					return Profiler.GetMonoUsedSizeLong();
				default:
					return 0;
			}
		}

		public static long End(long begin)
		{
			switch (_mode)
			{
				case 0:
					return GC.GetAllocatedBytesForCurrentThread() - begin;
				case 1:
					var used = Profiler.GetMonoUsedSizeLong();
					GarbageCollector.GCMode = GarbageCollector.Mode.Enabled;
					return used - begin;
				case 2:
					return _frameAllocations.CurrentValue - begin;
				case 3:
					return Profiler.GetMonoUsedSizeLong() - begin;
				default:
					return 0;
			}
		}

		private static bool ProbeThreadCounter()
		{
			try
			{
				var before = GC.GetAllocatedBytesForCurrentThread();
				var probe = new byte[ProbeBytes];
				var after = GC.GetAllocatedBytesForCurrentThread();
				GC.KeepAlive(probe);
				return after - before >= ProbeBytes;
			}
			catch (Exception)
			{
				return false;
			}
		}

		private static bool ProbeFrameCounter()
		{
			try
			{
				if (_frameAllocations.Valid == false)
					_frameAllocations = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");

				var begin = Begin();
				var probe = new byte[ProbeBytes];
				var grown = End(begin);
				GC.KeepAlive(probe);
				return grown >= ProbeBytes;
			}
			catch (Exception)
			{
				return false;
			}
		}

		private static bool ProbeHeapGrowth()
		{
			try
			{
				var begin = Begin();
				var probe = new byte[ProbeBytes];
				var grown = End(begin);
				GC.KeepAlive(probe);
				return grown >= ProbeBytes;
			}
			catch (Exception)
			{
				GarbageCollector.GCMode = GarbageCollector.Mode.Enabled;
				return false;
			}
		}
	}
}
#endif
