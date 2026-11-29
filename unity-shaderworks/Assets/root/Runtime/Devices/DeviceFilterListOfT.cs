using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Rendering.Devices
{
	/// <summary>
	/// An ordered list of device rules, an asset in the spirit of Unity's Vulkan device filter lists: the first rule whose
	/// conditions all hold on a device decides, giving it a value or denying it; a device no rule matches gets the
	/// owner's own default. Derive a concrete list per value type and give it <c>[CreateAssetMenu]</c>:
	/// <c>class MyList : DeviceFilterList&lt;DeviceRule&lt;MyValue&gt;, MyValue&gt; { }</c>.
	/// </summary>
	/// <remarks>
	/// <b>Exceptions go above the rule they except:</b> "Adreno (TM) 640: Use Value" above "Adreno (TM) 6[0-9][0-9]:
	/// Deny" keeps the 640. One ordered list (rather than Unity's separate allow and deny lists) keeps one reading:
	/// which rule does this device hit.
	/// </remarks>
	public abstract class DeviceFilterList<TRule, TValue> : DeviceFilterList where TRule : IDeviceRule<TValue>
	{
		[SerializeField] private List<TRule> rules = new();

		[NonSerialized] private bool _hasCurrentMatch;
		[NonSerialized] private DeviceFilterMatch<TValue> _currentMatch;

		/// <summary>
		/// The rules, first match wins. Call <see cref="DeviceFilterList.ClearMatchCache"/> after changing them at runtime.
		/// </summary>
		public List<TRule> Rules => rules ??= new List<TRule>();

		public override int RuleCount => Rules.Count;

		/// <summary>
		/// The first rule <paramref name="device"/> matches; <see cref="DeviceFilterMatch{TValue}.None"/> when none does.
		/// </summary>
		public DeviceFilterMatch<TValue> Match(in DeviceDescription device)
		{
			var index = MatchIndex(device);
			if (index < 0)
				return DeviceFilterMatch<TValue>.None;

			var rule = Rules[index];
			return rule.Action == DeviceRuleAction.Deny
				? new DeviceFilterMatch<TValue>(index, true, default)
				: new DeviceFilterMatch<TValue>(index, false, rule.Value);
		}

		/// <summary>
		/// <see cref="Match"/> for this device (<see cref="DeviceDescription.Current"/>), cached: the device doesn't change
		/// while the process runs. Inspector edits clear the cache.
		/// </summary>
		public DeviceFilterMatch<TValue> MatchCurrent()
		{
			if (_hasCurrentMatch == false)
			{
				_currentMatch = Match(DeviceDescription.Current);
				_hasCurrentMatch = true;
			}

			return _currentMatch;
		}

		public override int MatchIndex(in DeviceDescription device)
		{
			for (var i = 0; i < Rules.Count; i++)
			{
				var rule = Rules[i];
				if (rule != null && DeviceConditions.AllMatch(rule.Conditions, device))
					return i;
			}

			return -1;
		}

		/// <summary>
		/// Build time, for variant stripping: the values of every Use Value rule that can match a device of
		/// <paramref name="apis"/> (empty: any API), in rule order, each once. <paramref name="fallsThrough"/> is true
		/// when some device may match no rule, so the owner's default is reachable too; a rule that matches every such
		/// device (only API conditions covering them all, or none) ends the walk. No values and no fall-through means
		/// every device is denied.
		/// </summary>
		public void CollectReachable(IReadOnlyList<GraphicsDeviceType> apis, List<TValue> values, out bool fallsThrough)
		{
			foreach (var rule in Rules)
			{
				if (rule == null)
					continue;

				var reach = DeviceConditions.Reach(rule.Conditions, apis);
				if (reach == ConditionReach.Never)
					continue;

				if (rule.Action == DeviceRuleAction.UseValue && values.Contains(rule.Value) == false)
					values.Add(rule.Value);

				if (reach == ConditionReach.Always)
				{
					fallsThrough = false;
					return;
				}
			}

			fallsThrough = true;
		}

		public override string RuleNameAt(int index)
		{
			var rule = Rules[index];
			return rule == null ? string.Empty : rule.Name ?? string.Empty;
		}

		public override DeviceRuleAction RuleActionAt(int index)
		{
			var rule = Rules[index];
			return rule == null ? DeviceRuleAction.UseValue : rule.Action;
		}

		public override void ClearMatchCache()
		{
			_hasCurrentMatch = false;
			_currentMatch = default;
		}
	}
}
