namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// Whether a condition can hold on the devices of some graphics APIs, as far as a build can tell
	/// (<see cref="IDeviceCondition.Reach"/>): only the API is known before a device runs the player.
	/// </summary>
	public enum ConditionReach
	{
		/// <summary>
		/// It holds on no device of those APIs.
		/// </summary>
		Never = 0,

		/// <summary>
		/// It may hold on some devices: only the device itself can tell.
		/// </summary>
		Maybe = 1,

		/// <summary>
		/// It holds on every device of those APIs.
		/// </summary>
		Always = 2
	}
}
