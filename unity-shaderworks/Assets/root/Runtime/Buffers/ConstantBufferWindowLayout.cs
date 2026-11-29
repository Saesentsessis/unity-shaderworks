namespace Saesentsessis.Rendering.Buffers
{
	/// <summary>
	/// How a constant buffer larger than one binding is drawn from in windows: each draw binds a fixed-size window at an
	/// aligned offset and reads its items from a row inside it. Rows are <see cref="RowBytes"/> (one <c>float4</c>).
	/// </summary>
	/// <remarks>
	/// <b>Why windows.</b> Graphics APIs bind constant buffers in ranges of at most a device limit (16 KB is the OpenGL
	/// ES 3.0 minimum, 64 KB is common), at offsets that are multiples of an alignment (often 256 bytes). Items stay
	/// densely packed in the buffer; alignment costs at most <c>AlignmentRows - 1</c> rows of each window.
	/// <para>
	/// <b>Size the buffer with <see cref="BackingRows"/>.</b> Every window is bound at its full size, so the buffer needs a
	/// window of rows past the last item: OpenGL leaves a binding that runs past the buffer's end undefined.
	/// </para>
	/// </remarks>
	public readonly struct ConstantBufferWindowLayout
	{
		/// <summary>
		/// Bytes per row.
		/// </summary>
		public const int RowBytes = 16;

		/// <summary>
		/// Rows one window binds.
		/// </summary>
		public readonly int WindowRows;

		/// <summary>
		/// The offset alignment in rows (at least 1).
		/// </summary>
		public readonly int AlignmentRows;

		/// <param name="windowRows">Rows one window binds (the window's bytes / <see cref="RowBytes"/>).</param>
		/// <param name="alignmentRows">The device's constant buffer offset alignment in rows (its bytes /
		/// <see cref="RowBytes"/>); values below 1 mean 1.</param>
		public ConstantBufferWindowLayout(int windowRows, int alignmentRows)
		{
			WindowRows = windowRows;
			AlignmentRows = alignmentRows < 1 ? 1 : alignmentRows;
		}

		public int WindowBytes => WindowRows * RowBytes;

		/// <summary>
		/// The rows a buffer holding <paramref name="rows"/> rows of items needs, so that every window bound from it is
		/// fully backed.
		/// </summary>
		public int BackingRows(int rows) => rows + WindowRows;

		/// <summary>
		/// The window that holds the item starting at <paramref name="firstRow"/>, and how many items of
		/// <paramref name="rowsPerItem"/> rows fit in it from there. Draw that many (or fewer), then ask again from the
		/// next item's row.
		/// </summary>
		public ConstantBufferWindow Window(int firstRow, int rowsPerItem)
		{
			var start = firstRow / AlignmentRows * AlignmentRows;
			var localRow = firstRow - start;
			var fit = rowsPerItem > 0 ? (WindowRows - localRow) / rowsPerItem : 0;

			return new ConstantBufferWindow(start * RowBytes, WindowBytes, localRow, fit > 0 ? fit : 0);
		}
	}
}
