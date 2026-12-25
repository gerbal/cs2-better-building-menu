using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Domain.Catalog;
using BetterBuildingMenu.Services;

using Colossal.PSI.Common;

using BetterBuildingMenu.Domain.Enums;

using System.Linq;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// A themed asset answers to the Content axis like any other, while the city's theme is selected.
	/// </summary>
	/// <remarks>
	/// The Content half was checked with the themes stripped, and a themed asset with no
	/// theme selected fails the theme rule, so ticking any pack, Base game or Mods hid every
	/// themed asset. Read live: with Chicago Region Pack ticked, BBM's Zones showed Chicago Office
	/// alone, and its themed Chicago zones appeared under no Content option at all. A city always
	/// has a theme selected, so the bug's selections carry one; the two without one pin the
	/// game's own rule for that state, which the fix must not loosen.
	/// Through the adapter, because the split into a theme half and a Content half is its own.
	/// </remarks>
	public sealed class ThemedContentTests
	{
		private const string Menu = "Health & Deathcare";
		private const int NorthAmerican = 59442;
		private const int European = 59441;
		private const int Chicago = 51013;

		private static PrefabIndex Clinic(int id, VanillaAssetFacts facts)
		{
			var entry = TestPrefabs.Named(id, "Clinic" + id, PrefabCategory.ServiceBuildings, PrefabSubCategory.ServiceBuildings_Health);
			entry.UiMenuName = Menu;
			entry.UiCategoryName = "Healthcare";
			entry.DlcId = new DlcId(GameDlcIds.Invalid);
			entry.VanillaFacts = facts;
			return entry;
		}

		private static CatalogSource Source() =>
			new(
				TestPrefabs.PlacedIndex(
					// Chicago Low Density Housing: in the pack, North American.
					Clinic(1, new VanillaAssetFacts(new[] { NorthAmerican }, new[] { Chicago }, hasPackBuffer: true, isModAsset: false)),
					// CHI Residential Row as the base game would ship it: no pack, North American.
					Clinic(2, new VanillaAssetFacts(new[] { NorthAmerican }, null, hasPackBuffer: false, isModAsset: false)),
					// The same, shipped by a mod with no pack of its own.
					Clinic(3, new VanillaAssetFacts(new[] { NorthAmerican }, null, hasPackBuffer: false, isModAsset: true)),
					// In the pack, but European: the theme still hides it.
					Clinic(4, new VanillaAssetFacts(new[] { European }, new[] { Chicago }, hasPackBuffer: true, isModAsset: false)),
					// Chicago Office: in the pack, no theme.
					Clinic(5, new VanillaAssetFacts(null, new[] { Chicago }, hasPackBuffer: true, isModAsset: false))),
				new PlacedUniques(),
				1)
			{ ContentGeneration = 1 };

		private static int[] Shown(VanillaToolbarSelection selection) =>
			new BuildingCatalogAdapter()
				.Build(Source(), new BuildingCatalogQuery(UiMenu: Menu), selection)
				.Page.Items.Select(item => item.Id)
				.OrderBy(id => id)
				.ToArray();

		[Fact]
		public void AThemedPackAssetShowsUnderItsPackWhileTheCityThemeIsSelected() =>
			Assert.Equal(new[] { 1, 5 }, Shown(new VanillaToolbarSelection(new[] { NorthAmerican }, new[] { Chicago }, false, false)));

		[Fact]
		public void AThemedPacklessAssetShowsUnderBaseGame() =>
			Assert.Equal(new[] { 2 }, Shown(new VanillaToolbarSelection(new[] { NorthAmerican }, null, true, false)));

		[Fact]
		public void AThemedModAssetShowsUnderMods() =>
			Assert.Equal(new[] { 3 }, Shown(new VanillaToolbarSelection(new[] { NorthAmerican }, null, false, true)));

		[Fact]
		public void AThemedAssetShowsUnderADlcTickBesideAPack()
		{
			// The DLC arm is ours and ORs with the game's; the theme still ANDs over both.
			var shown = new BuildingCatalogAdapter()
				.Build(Source(), new BuildingCatalogQuery(UiMenu: Menu, DlcIds: new[] { "77" }), new VanillaToolbarSelection(new[] { NorthAmerican }, new[] { Chicago }, false, false))
				.Page.Items.Select(item => item.Id)
				.OrderBy(id => id)
				.ToArray();

			Assert.Equal(new[] { 1, 5 }, shown);
		}

		[Fact]
		public void WithNoThemeSelectedAContentTickHidesThemedAssetsAsTheGameDoes() =>
			// FilterByThemes has no early out (decompile :1516): a themed asset with no theme
			// selected is removed. Vanilla's own toggles never empty the list, but another mod can.
			Assert.Equal(new[] { 5 }, Shown(new VanillaToolbarSelection(null, new[] { Chicago }, false, false)));

		[Fact]
		public void ANothingSelectedToolbarStillFiltersNothing() =>
			// None is also BBM's state before the watcher's first send: unknown, so no narrowing.
			Assert.Equal(new[] { 1, 2, 3, 4, 5 }, Shown(VanillaToolbarSelection.None));

		[Fact]
		public void AMenuOfThemedAssetsIsNotEmptyUnderBaseGame()
		{
			// MenuHasAssets reads the same Content half: judged with the themes stripped, a
			// city theme plus the Base game tick reads a menu of themed base-game assets as empty, and
			// hands it back to vanilla.
			var themedOnly = TestPrefabs.PlacedIndex(
				Clinic(2, new VanillaAssetFacts(new[] { NorthAmerican }, null, hasPackBuffer: false, isModAsset: false)));

			Assert.True(BuildingCatalogAdapter.MenuHasAssets(themedOnly, Menu, new VanillaToolbarSelection(new[] { NorthAmerican }, null, true, false)));
		}

		[Fact]
		public void TheContentHalfLeavesThemesOut()
		{
			// What a Content write judges BBM's armed card by. The write never touches the
			// themes, and re-arming a card makes the game select its theme, so the theme rule has no
			// say; BBM's copy of the themes is stale besides, because the game edits that list in
			// place and the binding never pushes it. Live: EU Residential Low armed under a stale
			// North American theme was dropped by ticking Mods beside Base game.
			var european = Clinic(4, new VanillaAssetFacts(new[] { European }, null, hasPackBuffer: false, isModAsset: false));
			var baseGameAndMods = new VanillaToolbarSelection(new[] { NorthAmerican }, null, true, true);

			Assert.False(BuildingCatalogAdapter.ContentVisible(european, baseGameAndMods, null));
			Assert.True(BuildingCatalogAdapter.ContentHalfVisible(european, baseGameAndMods, null));
			Assert.True(BuildingCatalogAdapter.ContentHalfVisible(european, new VanillaToolbarSelection(null, null, true, false), null));
			Assert.False(BuildingCatalogAdapter.ContentHalfVisible(european, new VanillaToolbarSelection(new[] { European }, null, false, true), null));
		}

		[Fact]
		public void WithNoContentTickedTheThemeAloneNarrows() =>
			Assert.Equal(new[] { 1, 2, 3, 5 }, Shown(new VanillaToolbarSelection(new[] { NorthAmerican }, null, false, false)));
	}
}
