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
		/// The rules, first match wins (indices are 0-based). Call <see cref="DeviceFilterList.ClearMatchCache"/> after
		/// changing them from a script.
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
		/// Whether <paramref name="match"/> turns the owner's effect off in this process: a Deny rule matched and Deny
		/// rules apply here (<see cref="DeviceFilterList.DenyApplies"/>: always in players).
		/// </summary>
		public bool IsDeniedHere(in DeviceFilterMatch<TValue> match) => match.Denied && DenyApplies;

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
		/// Build time, for variant stripping: appends to <paramref name="values"/> the value of every Use Value rule that can
		/// match a device of <paramref name="apis"/> (empty or null: any API), in rule order, each once (compared with the
		/// default equality comparer, also against what <paramref name="values"/> already holds).
		/// <paramref name="fallsThrough"/> is true when some device may match no rule, so the owner's default is reachable
		/// too; a rule that matches every such device (only API conditions covering them all, or none) ends the walk. No
		/// values and no fall-through means every device is denied.
		/// </summary>
		/// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
		public void CollectReachable(IReadOnlyList<GraphicsDeviceType> apis, List<TValue> values, out bool fallsThrough)
		{
			if (values == null)
				throw new ArgumentNullException(nameof(values));

			foreach (var rule in Rules)
			{
				if (rule == null)
					continue;

				var reach = DeviceConditions.Reach(rule.Conditions, apis);
				if (reach == ConditionReach.Never)
					continue;

				// Anything but Deny gives a value, as in Match (an unknown stored action included).
				if (rule.Action != DeviceRuleAction.Deny && values.Contains(rule.Value) == false)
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

		public override bool CollectErrors(List<string> errors)
		{
			var before = errors.Count;
			for (var i = 0; i < Rules.Count; i++)
			{
				var rule = Rules[i];
				if (rule == null || rule.Conditions == null)
					continue;

				for (var c = 0; c < rule.Conditions.Count; c++)
				{
					var condition = rule.Conditions[c];
					if (condition == null)
						errors.Add($"{DescribeRule(i)}, condition {c}: its class no longer exists, so the rule matches no device.");
					else if (condition is TextCondition text && text.Error != null)
						errors.Add($"{DescribeRule(i)}, condition {c}: {text.Error} The rule matches no device.");
				}
			}

			return errors.Count > before;
		}

		protected override void ResetMatchCache()
		{
			_hasCurrentMatch = false;
			_currentMatch = default;
		}
	}
}
