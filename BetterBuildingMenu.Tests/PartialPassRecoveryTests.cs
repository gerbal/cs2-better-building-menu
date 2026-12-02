using BetterBuildingMenu.Domain;

using System;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// A partial pass edits the live index in place, so one that throws halfway leaves it
	/// half-edited. A full pass rebuilds it, but costs seconds: never more than one per
	/// cooldown, so a fault that recurs on every change cannot freeze the game repeatedly.
	/// </summary>
	public sealed class PartialPassRecoveryTests
	{
		private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(5);
		private static readonly TimeSpan T0 = TimeSpan.FromSeconds(100);

		[Fact]
		public void TheFirstFailureRecovers()
		{
			Assert.True(new PartialPassRecovery(Cooldown).ShouldRecover(T0));
		}

		[Fact]
		public void AFailureWithinTheCooldownDoesNot()
		{
			var recovery = new PartialPassRecovery(Cooldown);
			recovery.ShouldRecover(T0);

			Assert.False(recovery.ShouldRecover(T0 + TimeSpan.FromSeconds(1)));
			Assert.False(recovery.ShouldRecover(T0 + Cooldown - TimeSpan.FromTicks(1)));
		}

		[Fact]
		public void AFailureAfterTheCooldownRecoversAgain()
		{
			var recovery = new PartialPassRecovery(Cooldown);
			recovery.ShouldRecover(T0);

			Assert.True(recovery.ShouldRecover(T0 + Cooldown));
		}

		[Fact]
		public void ARefusedFailureDoesNotRestartTheCooldown()
		{
			// Counted from the last recovery, not the last failure, or a steady
			// stream of failures would never be recovered again.
			var recovery = new PartialPassRecovery(Cooldown);
			recovery.ShouldRecover(T0);
			recovery.ShouldRecover(T0 + TimeSpan.FromMinutes(4));

			Assert.True(recovery.ShouldRecover(T0 + Cooldown));
		}
	}
}
