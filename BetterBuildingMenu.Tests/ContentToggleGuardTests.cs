using BetterBuildingMenu.Domain;
using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>The game's Base game, Mods and pack toggles arm the first unlocked asset of the open
	/// category when nothing is armed (ToolbarUISystem.GetFirstUnlockedItem), and swap a card BBM armed
	/// for another (cm-tzku); the Content facet drives them.</summary>
	public sealed class ContentToggleGuardTests
	{
		private const int Card = 90;
		private const int Other = 4242;

		private static bool Keeps(int card) => true;
		private static bool Drops(int card) => false;

		[Fact]
		public void KeepsTheMenuOpenWhileTheToggleRuns()
		{
			var guard = new ContentToggleGuard();
			Assert.False(guard.KeepsMenuOpen);

			guard.Arm(hadPrefab: false);
			Assert.True(guard.KeepsMenuOpen);

			guard.Settle(armedNow: Other, Keeps);
			Assert.False(guard.KeepsMenuOpen);
		}

		[Fact]
		public void DisarmsWhatTheToggleArmedWhenNothingWasArmedBefore()
		{
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: false);

			Assert.Equal(ContentToggleOutcome.Disarm, guard.Settle(armedNow: Other, Keeps));
		}

		[Fact]
		public void LeavesAnAssetThePlayerArmedInVanillasOwnUi()
		{
			// The game's binding is current for those, so its setters keep the asset or pick the
			// closest one in the packs, as vanilla does.
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: true);

			Assert.Equal(ContentToggleOutcome.Nothing, guard.Settle(armedNow: Other, Keeps));
		}

		[Fact]
		public void DoesNothingWhenTheToggleArmedNothing()
		{
			// A gamepad toggle does not update the tool.
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: false);

			Assert.Equal(ContentToggleOutcome.Nothing, guard.Settle(armedNow: 0, Keeps));
		}

		[Fact]
		public void SettlesOnce()
		{
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: false);
			guard.Settle(armedNow: Other, Keeps);

			Assert.Equal(ContentToggleOutcome.Nothing, guard.Settle(armedNow: Other, Keeps));
		}

		[Fact]
		public void PutsBackTheCardBbmArmedWhenTheToggleSwappedIt()
		{
			// cm-tzku: the setters start from the toolbar's selectedAsset binding, which a BBM arm
			// never updates, so they armed something else though the card still showed.
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: true, armedCard: Card);

			Assert.Equal(ContentToggleOutcome.Rearm, guard.Settle(armedNow: Other, Keeps));
			Assert.Equal(Card, guard.Card);
		}

		[Fact]
		public void PutsBackTheCardWhenTheToggleDisarmedIt()
		{
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: true, armedCard: Card);

			Assert.Equal(ContentToggleOutcome.Rearm, guard.Settle(armedNow: 0, Keeps));
		}

		[Fact]
		public void DisarmsTheGamesPickWhenTheCardShouldGo()
		{
			// Hidden by the new selection, or the game would rewrite the packs to its own on arming it.
			// The game's pick came from its stale selectedAsset binding, which can be anything the
			// player chose in the vanilla toolbar long before, a road under the building menu.
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: true, armedCard: Card);

			Assert.Equal(ContentToggleOutcome.Disarm, guard.Settle(armedNow: Other, Drops));
		}

		[Fact]
		public void DisarmsWhenTheToggleDisarmedACardThatShouldGo()
		{
			// The tool is already the default one, but a tool switch raises no prefab event, so the
			// armed id is cleared only by the Disarm outcome.
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: true, armedCard: Card);

			Assert.Equal(ContentToggleOutcome.Disarm, guard.Settle(armedNow: 0, Drops));
		}

		[Fact]
		public void LeavesTheCardWhereTheToggleKeptIt()
		{
			// Off the gamepad the setter armed what the game's own rule kept: the binding named the card.
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: true, armedCard: Card);
			var asked = false;

			Assert.Equal(ContentToggleOutcome.Nothing, guard.Settle(armedNow: Card, _ => asked = true));
			Assert.False(asked);
		}

		[Fact]
		public void JudgesTheCardTheGamepadLeftArmed()
		{
			// With the gamepad the setters leave the tool alone (updateTool is false), so the card
			// still being armed says nothing about whether the new selection keeps it: one the rail
			// no longer shows would stay armed and hidden.
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: true, armedCard: Card);
			Assert.Equal(ContentToggleOutcome.Disarm, guard.Settle(armedNow: Card, Drops, toolLeftAlone: true));

			guard.Arm(hadPrefab: true, armedCard: Card);
			Assert.Equal(ContentToggleOutcome.Nothing, guard.Settle(armedNow: Card, Keeps, toolLeftAlone: true));
		}

		[Fact]
		public void ForgetsTheCardOnceSettled()
		{
			var guard = new ContentToggleGuard();
			guard.Arm(hadPrefab: true, armedCard: Card);
			guard.Settle(armedNow: Other, Keeps);

			guard.Arm(hadPrefab: true);
			Assert.Equal(ContentToggleOutcome.Nothing, guard.Settle(armedNow: Other, Keeps));
		}

		// ---- Which card stays: shown by the new selection, and armable without losing the packs ----

		private const int Chicago = 51013;
		private const int Hotels = 36916;

		private static VanillaAssetFacts PackLess() => new(null, null, hasPackBuffer: false, isModAsset: false);
		private static VanillaAssetFacts InPack(int pack) => new(null, new[] { pack }, hasPackBuffer: true, isModAsset: false);
		private static VanillaAssetFacts ModAsset() => new(null, null, hasPackBuffer: false, isModAsset: true);

		private static VanillaToolbarSelection After(bool vanilla = false, bool mods = false, params int[] packs) =>
			new(null, packs, vanilla, mods);

		[Fact]
		public void KeepsACardTheGamesRuleStillPasses()
		{
			Assert.True(ContentToggleGuard.KeepsCard(true, PackLess(), After(vanilla: true, packs: Chicago)));
			Assert.True(ContentToggleGuard.KeepsCard(true, InPack(Chicago), After(packs: new[] { Chicago, Hotels })));
			Assert.True(ContentToggleGuard.KeepsCard(true, ModAsset(), After(mods: true)));
			Assert.True(ContentToggleGuard.KeepsCard(true, PackLess(), After()));
		}

		[Fact]
		public void KeepsAPackLessCardTheRailShowsBesideAPack() =>
			// Shown through a DLC tick; the pin keeps the packs when it is armed (cm-cncl).
			Assert.True(ContentToggleGuard.KeepsCard(true, PackLess(), After(packs: Chicago)));

		[Fact]
		public void LetsGoOfACardTheNewSelectionHides()
		{
			Assert.False(ContentToggleGuard.KeepsCard(false, PackLess(), After(vanilla: true)));
			Assert.False(ContentToggleGuard.KeepsCard(false, PackLess(), After(packs: Chicago)));
		}

		[Fact]
		public void LetsGoOfACardWhoseArmingWouldRewriteThePacks()
		{
			// Shown through a DLC tick, but in a real pack that is not ticked: SelectAsset would cut the
			// packs to its own, undoing the tick the player just made.
			Assert.False(ContentToggleGuard.KeepsCard(true, InPack(Hotels), After(packs: Chicago)));
			Assert.False(ContentToggleGuard.KeepsCard(true, ModAsset(), After(packs: Chicago)));
			Assert.False(ContentToggleGuard.KeepsCard(true, InPack(Hotels), After(mods: true)));
		}

		[Fact]
		public void KeepsACardWhoseArmingWouldLeaveThePacksAsTheyAre()
		{
			// A pack-less card shown through a DLC tick, then Mods ticked: the game's rule fails it, but
			// SelectAsset only cuts the packs to the card's own, which are none, as they already are,
			// and leaves both toggles alone. Arming it changes nothing the player ticked.
			Assert.True(ContentToggleGuard.KeepsCard(true, PackLess(), After(mods: true)));
			Assert.True(ContentToggleGuard.KeepsCard(true, ModAsset(), After(vanilla: true)));
			// Only the packs the game can select count: an entry that is no pack is cut away too.
			Assert.True(ContentToggleGuard.KeepsCard(true, InPack(Hotels), After(mods: true), isPack: index => index != Hotels));
			Assert.False(ContentToggleGuard.KeepsCard(true, InPack(Hotels), After(mods: true), isPack: index => index == Hotels));
		}

		[Fact]
		public void KeepsACardWhoseBufferNamesNoPack()
		{
			// IsMatchingPack passes it under a ticked pack (return !flag2), so SelectAsset keeps the
			// packs, though the rail's copy of the visibility filter fails it.
			var noPack = new VanillaAssetFacts(null, System.Array.Empty<int>(), hasPackBuffer: true, isModAsset: false);
			Assert.True(ContentToggleGuard.KeepsCard(true, noPack, After(packs: Chicago)));
			Assert.True(ContentToggleGuard.KeepsCard(true, InPack(Hotels), After(packs: Chicago), isPack: index => index != Hotels));
			Assert.False(ContentToggleGuard.KeepsCard(true, InPack(Hotels), After(packs: Chicago), isPack: index => index == Hotels));
		}

		[Fact]
		public void LetsTheRailAloneDecideWhereNoSelectAssetFollows()
		{
			// A card the gamepad's write left armed, which the toolbar names: nothing re-selects it, so
			// nothing cuts the packs, and a card the rail still shows stays.
			Assert.True(ContentToggleGuard.KeepsCard(true, InPack(Hotels), After(vanilla: true), selectAssetFollows: false));
			Assert.False(ContentToggleGuard.KeepsCard(false, InPack(Hotels), After(vanilla: true), selectAssetFollows: false));
			Assert.False(ContentToggleGuard.KeepsCard(true, InPack(Hotels), After(vanilla: true)));
		}
	}
}
