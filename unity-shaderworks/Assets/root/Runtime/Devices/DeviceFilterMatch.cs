namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// Which rule of a device filter list a device hit (<see cref="DeviceFilterList{TRule, TValue}.Match"/>).
	/// <c>default</c> is <see cref="None"/>: no rule matched.
	/// </summary>
	public readonly struct DeviceFilterMatch<TValue>
	{
		/// <summary>
		/// No rule matched: the owner's own default applies.
		/// </summary>
		public static DeviceFilterMatch<TValue> None => default;

		/// <summary>
		/// The matching rule's index plus one, so that <c>default</c> means no match.
		/// </summary>
		private readonly int _indexPlusOne;

		private readonly bool _denied;
		private readonly TValue _value;

		/// <param name="index">The matching rule's index; -1 for no match.</param>
		/// <param name="denied">Whether the matching rule denies the device.</param>
		/// <param name="value">The matching rule's value (ignored when denied or unmatched).</param>
		public DeviceFilterMatch(int index, bool denied, TValue value)
		{
			_indexPlusOne = index < 0 ? 0 : index + 1;
			_denied = _indexPlusOne > 0 && denied;
			_value = _indexPlusOne > 0 && denied == false ? value : default;
		}

		/// <summary>
		/// The matching rule's index (0-based); -1 when none matched.
		/// </summary>
		public int Index => _indexPlusOne - 1;

		/// <summary>
		/// A rule matched.
		/// </summary>
		public bool Matched => _indexPlusOne > 0;

		/// <summary>
		/// The matching rule denies the device. Whether that turns the effect off here is
		/// <see cref="DeviceFilterList{TRule, TValue}.IsDeniedHere"/> (Deny rules apply in players only).
		/// </summary>
		public bool Denied => _denied;

		/// <summary>
		/// A Use Value rule matched: use <see cref="Value"/>.
		/// </summary>
		public bool HasValue => _indexPlusOne > 0 && _denied == false;

		/// <summary>
		/// The matching Use Value rule's value; <c>default</c> when none matched or the rule denies.
		/// </summary>
		public TValue Value => _value;
	}
}
