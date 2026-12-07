using BetterBuildingMenu.Domain;
using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// cm-54m3. Arming a transit lane from Roads moved the game's toolbar, and the asset menu
	/// with it, to Transportation (read in game, 2026-12-06): the toolbar follows an armed asset
	/// to its own menu unless the selected category is its group or one of its additional groups.
	/// The pin makes the open menu's categories additional groups while the asset is armed.
	/// </summary>
	public sealed class ArmedMenuPinTests
	{
		[Fact]
		public void AnAssetTheOpenMenuListsFromAnotherMenuIsPinned()
		{
			Assert.True(ArmedMenuPin.Applies(panelOpen: true, openMenu: "Roads", openIsHome: false, listedInOpenMenu: true));
		}

		[Fact]
		public void AnAssetOfTheOpenMenuIsNotPinned()
		{
			// The toolbar already stays: the asset's own menu is the open one.
			Assert.False(ArmedMenuPin.Applies(panelOpen: true, openMenu: "Roads", openIsHome: true, listedInOpenMenu: true));
		}

		[Fact]
		public void NothingIsPinnedWhereTheOpenMenuDoesNotListTheAsset()
		{
			// Search everything shows every menu with none open, and a match from another menu
			// is not one the open menu offered: the toolbar goes where the game puts it.
			Assert.False(ArmedMenuPin.Applies(panelOpen: true, openMenu: "", openIsHome: false, listedInOpenMenu: true));
			Assert.False(ArmedMenuPin.Applies(panelOpen: true, openMenu: " ", openIsHome: false, listedInOpenMenu: true));
			Assert.False(ArmedMenuPin.Applies(panelOpen: true, openMenu: null, openIsHome: false, listedInOpenMenu: true));
			Assert.False(ArmedMenuPin.Applies(panelOpen: true, openMenu: "Roads", openIsHome: false, listedInOpenMenu: false));
			Assert.False(ArmedMenuPin.Applies(panelOpen: false, openMenu: "Roads", openIsHome: false, listedInOpenMenu: true));
		}

		[Fact]
		public void AnAssetListedInTwoMenusIsPinnedInTheOneTheToolbarWouldLeave()
		{
			// A Park Adventures fence sits in Landscaping and in Parks. Armed from its second menu,
			// the toolbar would move to the first, whatever the catalog's menu name says.
			Assert.True(ArmedMenuPin.Applies(panelOpen: true, openMenu: "ParksMenu", openIsHome: false, listedInOpenMenu: true));
		}

		[Fact]
		public void EveryCategoryOfTheOpenMenuIsAddedOnce()
		{
			// Whichever of the menu's categories the toolbar has selected then matches.
			Assert.Equal(new[] { 10, 11, 12 }, ArmedMenuPin.GroupsToAdd(new[] { 10, 11, 12, 11 }, ownGroup: 90, existing: new int[0]));
		}

		[Fact]
		public void AGroupTheAssetAlreadyAnswersToIsNotAdded()
		{
			// Its own group, and an additional group the game gave it, already match; adding
			// them again would leave a duplicate that releasing could not tell from the game's.
			Assert.Equal(new[] { 11 }, ArmedMenuPin.GroupsToAdd(new[] { 10, 11, 12 }, ownGroup: 12, existing: new[] { 10, 70 }));
		}

		[Fact]
		public void ReleasingTakesBackOnlyWhatWasAdded()
		{
			// The game's own additional groups (70) stay, in their order.
			Assert.Equal(new[] { 3, 1 }, ArmedMenuPin.IndicesToRelease(current: new[] { 70, 10, 80, 11 }, added: new[] { 10, 11 }));
			Assert.Empty(ArmedMenuPin.IndicesToRelease(current: new[] { 70 }, added: new[] { 10, 11 }));
		}

		[Fact]
		public void ReleasingAGroupPresentTwiceTakesTheLaterOne()
		{
			// Added at the end, so the later copy is ours.
			Assert.Equal(new[] { 2 }, ArmedMenuPin.IndicesToRelease(current: new[] { 10, 70, 10 }, added: new[] { 10 }));
		}
	}
}
