using BetterBuildingMenu.Domain;
using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>The game's Base game, Mods and pack toggles arm the first unlocked asset of the open
	/// category when nothing is armed (ToolbarUISystem.GetFirstUnlockedItem); the Content facet drives them.</summary>
	public sealed class ContentToggleGuardTests
	{
		[Fact]
		public void KeepsTheMenuOpenWhileTheToggleRuns()
		{
			var guard = new ContentToggleGuard();
			Assert.False(guard.KeepsMenuOpen);

			guard.Arm(hadPrefab: false);
			Assert.True(guard.KeepsMenuOpen);

			guard.Settle(prefabArmedNow: true);
			Assert.False(guard.KeepsMenuOpen);
		}

		[Fact]
		public void DisarmsWhatTheToggleArmedWhenNothingWasArmedBefore()
		{
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: false);

			Assert.True(guard.Settle(prefabArmedNow: true));
		}

		[Fact]
		public void LeavesAnAssetThePlayerHadArmed()
		{
			// The toggle re-arms the player's own asset, or the closest one in the packs.
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: true);

			Assert.False(guard.Settle(prefabArmedNow: true));
		}

		[Fact]
		public void DoesNothingWhenTheToggleArmedNothing()
		{
			// A gamepad toggle does not update the tool.
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: false);

			Assert.False(guard.Settle(prefabArmedNow: false));
		}

		[Fact]
		public void SettlesOnce()
		{
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: false);
			guard.Settle(prefabArmedNow: true);

			Assert.False(guard.Settle(prefabArmedNow: true));
		}
	}
}
