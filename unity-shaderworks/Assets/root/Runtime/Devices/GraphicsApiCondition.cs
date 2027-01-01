using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// Holds on devices whose graphics API is one of <see cref="Apis"/>; on every device when the set is empty. The only
	/// condition a build can decide (<see cref="Reach"/>).
	/// </summary>
	[Serializable]
	public sealed class GraphicsApiCondition : IDeviceCondition
	{
		[SerializeField] private List<GraphicsDeviceType> apis = new();

		public GraphicsApiCondition()
		{
		}

		public GraphicsApiCondition(params GraphicsDeviceType[] apis)
		{
			this.apis = apis == null ? new List<GraphicsDeviceType>() : new List<GraphicsDeviceType>(apis);
		}

		/// <summary>
		/// The APIs it holds on; empty means every API.
		/// </summary>
		public List<GraphicsDeviceType> Apis => apis ??= new List<GraphicsDeviceType>();

		public bool Matches(in DeviceDescription device) => Apis.Count == 0 || Apis.Contains(device.Api);

		/// <summary>
		/// Always when the set is empty or holds every API of <paramref name="buildApis"/>, Never when it holds none of
		/// them, else Maybe. Maybe for an empty <paramref name="buildApis"/> (any API), unless the set is empty.
		/// </summary>
		public ConditionReach Reach(IReadOnlyList<GraphicsDeviceType> buildApis)
		{
			if (Apis.Count == 0)
				return ConditionReach.Always;

			if (buildApis == null || buildApis.Count == 0)
				return ConditionReach.Maybe;

			var contained = 0;
			foreach (var api in buildApis)
			{
				if (Apis.Contains(api))
					contained++;
			}

			return contained == buildApis.Count ? ConditionReach.Always
				: contained == 0 ? ConditionReach.Never
				: ConditionReach.Maybe;
		}

		public override string ToString() => Apis.Count == 0 ? "Any graphics API" : $"Graphics API is {string.Join(" or ", Apis)}";
	}
}
