using NUnit.Framework;

namespace Saesentsessis.Rendering.Buffers.Tests
{
	/// <summary>
	/// <see cref="ConstantBufferWindowLayout"/> (CPU only).
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: test data.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public class ConstantBufferWindowTests
	{
		// A 16 KB window (1024 rows) at a 256-byte offset alignment (16 rows).
		private static readonly ConstantBufferWindowLayout Layout = new(1024, 16);

		[Test]
		public void Window_AtAnAlignedRow_StartsThere()
		{
			var window = Layout.Window(0, 2);

			Assert.AreEqual(0, window.ByteOffset);
			Assert.AreEqual(16 * 1024, window.ByteSize);
			Assert.AreEqual(0, window.LocalRow);
			Assert.AreEqual(512, window.ItemCount);
		}

		[Test]
		public void Window_BetweenAlignedRows_StartsAtTheOneBelow()
		{
			var window = Layout.Window(1000, 3);

			Assert.AreEqual(992 * ConstantBufferWindowLayout.RowBytes, window.ByteOffset);
			Assert.AreEqual(8, window.LocalRow);
			Assert.AreEqual((1024 - 8) / 3, window.ItemCount);
			Assert.AreEqual(0, window.ByteOffset % 256, "Offsets stay aligned.");
		}

		[Test]
		public void Window_WithoutRoomForOneItem_HoldsNone()
		{
			// An alignment wider than the window: an item past the window's end can't be reached.
			var layout = new ConstantBufferWindowLayout(4, 8);

			Assert.AreEqual(0, layout.Window(7, 2).ItemCount);
			Assert.AreEqual(0, layout.Window(0, 0).ItemCount, "No rows per item: nothing to draw.");
		}

		[Test]
		public void Layout_ClampsTheAlignment_AndSizesTheBacking()
		{
			var layout = new ConstantBufferWindowLayout(1024, 0);

			Assert.AreEqual(1, layout.AlignmentRows, "An alignment below one row means any row.");
			var window = layout.Window(5, 2);
			Assert.AreEqual(5 * ConstantBufferWindowLayout.RowBytes, window.ByteOffset, "Any row is aligned.");
			Assert.AreEqual(0, window.LocalRow);
			Assert.AreEqual(1024 + 300, layout.BackingRows(300));
			Assert.AreEqual(16 * 1024, layout.WindowBytes);
		}

		[Test]
		public void WalkingTheWindows_VisitsEveryItemOnce_InsideTheBacking()
		{
			var random = new System.Random(31);
			for (var round = 0; round < 500; round++)
			{
				var windowRows = random.Next(1, 300);
				var alignmentRows = 1 << random.Next(0, 6);
				var rowsPerItem = random.Next(1, 5);
				var items = random.Next(0, 2000);
				var layout = new ConstantBufferWindowLayout(windowRows, alignmentRows);
				var backingBytes = layout.BackingRows(items * rowsPerItem) * ConstantBufferWindowLayout.RowBytes;

				var item = 0;
				var draws = 0;
				while (item < items)
				{
					var window = layout.Window(item * rowsPerItem, rowsPerItem);
					if (window.ItemCount == 0)
						break;

					var drawn = System.Math.Min(window.ItemCount, items - item);
					Assert.AreEqual(0, window.ByteOffset % (alignmentRows * ConstantBufferWindowLayout.RowBytes), $"Round {round}: aligned.");
					Assert.LessOrEqual(window.ByteOffset + window.ByteSize, backingBytes, $"Round {round}: inside the backing.");
					Assert.LessOrEqual(window.LocalRow + drawn * rowsPerItem, windowRows, $"Round {round}: the items fit the window.");
					Assert.AreEqual(item * rowsPerItem, window.ByteOffset / ConstantBufferWindowLayout.RowBytes + window.LocalRow,
						$"Round {round}: the first item is where it was asked for.");

					item += drawn;
					Assert.Less(++draws, 100000, $"Round {round}: the walk ends.");
				}

				// Only a window too small for one aligned item stops early.
				if (item < items)
					Assert.Less(windowRows, alignmentRows - 1 + rowsPerItem, $"Round {round}.");
			}
		}

		[Test]
		public void Window_OnTheLastRowOfAnAlignmentBlock_AndAnItemLargerThanTheWindow()
		{
			var window = Layout.Window(15, 2);
			Assert.AreEqual(0, window.ByteOffset);
			Assert.AreEqual(15, window.LocalRow);
			Assert.AreEqual((1024 - 15) / 2, window.ItemCount);

			Assert.AreEqual(0, new ConstantBufferWindowLayout(4, 1).Window(0, 5).ItemCount, "An item larger than the window.");
		}
	}
}
