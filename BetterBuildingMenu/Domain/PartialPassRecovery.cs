using System;

namespace BetterBuildingMenu.Domain
{
	/// <summary>Whether a partial pass that threw should be followed by a full pass.</summary>
	/// <remarks>
	/// A partial pass edits the live index in place, so one that throws halfway leaves it
	/// half-edited, and only a full pass rebuilds it. A full pass costs seconds of the main
	/// thread, so there is at most one per cooldown, counted from the last recovery: a fault
	/// that recurs on every prefab change must not freeze the game each time. Takes the clock
	/// as an argument so the tests need no real time.
	/// </remarks>
	public sealed class PartialPassRecovery
	{
		private readonly TimeSpan _cooldown;
		private TimeSpan? _lastRecovery;

		public PartialPassRecovery(TimeSpan cooldown)
		{
			_cooldown = cooldown;
		}

		public bool ShouldRecover(TimeSpan now)
		{
			if (_lastRecovery is { } last && now - last < _cooldown)
			{
				return false;
			}

			_lastRecovery = now;

			return true;
		}
	}
}
