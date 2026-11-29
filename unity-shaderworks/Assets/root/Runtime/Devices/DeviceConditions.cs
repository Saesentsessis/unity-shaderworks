using System.Collections.Generic;
using UnityEngine.Rendering;

namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// How a rule's conditions combine (AND), shared by <see cref="DeviceRule"/> and lists of any
	/// <see cref="IDeviceRule{TValue}"/>.
	/// </summary>
	internal static class DeviceConditions
	{
		/// <summary>
		/// Whether every condition holds on <paramref name="device"/> (true for none; a null entry holds nowhere).
		/// </summary>
		public static bool AllMatch(IReadOnlyList<IDeviceCondition> conditions, in DeviceDescription device)
		{
			if (conditions == null)
				return true;

			for (var i = 0; i < conditions.Count; i++)
			{
				var condition = conditions[i];
				if (condition == null || condition.Matches(device) == false)
					return false;
			}

			return true;
		}

		/// <summary>
		/// Never if a condition can't hold on <paramref name="apis"/> (a null entry can't), Always if every one always holds
		/// (or there are none), else Maybe.
		/// </summary>
		public static ConditionReach Reach(IReadOnlyList<IDeviceCondition> conditions, IReadOnlyList<GraphicsDeviceType> apis)
		{
			var reach = ConditionReach.Always;
			if (conditions == null)
				return reach;

			for (var i = 0; i < conditions.Count; i++)
			{
				var condition = conditions[i];
				var conditionReach = condition == null ? ConditionReach.Never : condition.Reach(apis);
				if (conditionReach == ConditionReach.Never)
					return ConditionReach.Never;

				if (conditionReach == ConditionReach.Maybe)
					reach = ConditionReach.Maybe;
			}

			return reach;
		}
	}
}
