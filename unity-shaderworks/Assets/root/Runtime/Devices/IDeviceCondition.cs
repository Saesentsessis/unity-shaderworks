using System.Collections.Generic;
using UnityEngine.Rendering;

namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// One test a device filter rule makes (all of a rule's conditions must hold). Implement it in a
	/// <c>[Serializable]</c> class with a public parameterless constructor: rules hold conditions by
	/// <c>[SerializeReference]</c>, and the list inspector offers every such class in its Add Condition menu.
	/// </summary>
	public interface IDeviceCondition
	{
		/// <summary>
		/// Whether it holds on <paramref name="device"/>.
		/// </summary>
		bool Matches(in DeviceDescription device);

		/// <summary>
		/// Build time: whether it can hold on a device of one of <paramref name="apis"/> (empty: any API).
		/// <see cref="ConditionReach.Always"/> only when it holds on every such device, as an API set covering them all;
		/// conditions on strings or numbers say <see cref="ConditionReach.Maybe"/>.
		/// </summary>
		ConditionReach Reach(IReadOnlyList<GraphicsDeviceType> apis);
	}
}
