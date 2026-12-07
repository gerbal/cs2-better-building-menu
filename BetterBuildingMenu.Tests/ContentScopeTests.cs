using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Domain.Catalog;
using BetterBuildingMenu.Services;

using Colossal.PSI.Common;

using BetterBuildingMenu.Domain.Enums;

using System.Collections.Generic;
using System.Linq;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// The Content group is counted without the Content axis, so ticking one of its options
	/// leaves the others to tick beside it.
	/// </summary>
	/// <remarks>
	/// Content is one OR axis over the game's packs and its Vanilla and Mods toggles, and our
	/// DlcIds, and all of them are applied in the projection, upstream of InScope, which cannot
	/// undo them. Counted over what one of them left, the group offered only that one: a DLC
	/// ticked, no second DLC could be added; Base game ticked, Mods and every pack went.
	/// Through the adapter, because the scope is the adapter's to build.
	/// </remarks>
	public sealed class ContentScopeTests
	{
		private const string Menu = "Health & Deathcare";

		private static PrefabIndex Clinic(int id, int dlc, VanillaAssetFacts? facts = null)
		{
			var entry = TestPrefabs.Named(id, "Clinic" + id, PrefabCategory.ServiceBuildings, PrefabSubCategory.ServiceBuildings_Health);
			entry.UiMenuName = Menu;
			entry.UiCategoryName = "Healthcare";
			entry.DlcId = new DlcId(dlc);
			// Built as the indexer builds them: default(VanillaAssetFacts) holds null lists.
			entry.VanillaFacts = facts ?? new VanillaAssetFacts(null, null, hasPackBuffer: false, isModAsset: false);
			return entry;
		}

		/// <summary>The base game, two pack-less DLC, a mod asset, and an asset in pack 4213.</summary>
		private static CatalogSource Source() =>
			new(
				TestPrefabs.PlacedIndex(
					Clinic(1, GameDlcIds.BaseGame),
					Clinic(2, 7),
					Clinic(3, 8),
					Clinic(4, GameDlcIds.Invalid, new VanillaAssetFacts(null, null, hasPackBuffer: false, isModAsset: true)),
					Clinic(5, GameDlcIds.Invalid, new VanillaAssetFacts(null, new[] { 4213 }, hasPackBuffer: true, isModAsset: false))),
				new PlacedUniques(),
				1)
			{ ContentGeneration = 1 };

		private static readonly AssetPackReach Packs = new(
			new Dictionary<int, AssetPackChoice> { [4213] = new(4213, 1, "Hotels") },
			System.Array.Empty<int>());

		private static string[] ContentOptions(BuildingCatalogQuery query, VanillaToolbarSelection selection) =>
			new BuildingCatalogAdapter()
				.Build(Source(), query, selection, packs: Packs)
				.FacetState.Groups.Single(group => group.Id == FacetIds.Content)
				.Options.Select(option => option.Id)
				.ToArray();

		[Fact]
		public void ADlcTickLeavesTheRestOfContentOffered()
		{
			var ids = ContentOptions(new BuildingCatalogQuery(UiMenu: Menu, DlcIds: new[] { "7" }), VanillaToolbarSelection.None);

			Assert.Contains(ContentOption.Vanilla, ids);
			Assert.Contains("dlc:8", ids);
			Assert.Contains(ContentOption.Mods, ids);
			Assert.Contains("pack:4213:1", ids);
		}

		[Fact]
		public void ABaseGameTickLeavesModsAndPacksOffered()
		{
			var ids = ContentOptions(
				new BuildingCatalogQuery(UiMenu: Menu),
				new VanillaToolbarSelection(null, null, vanillaSelected: true, modsSelected: false));

			Assert.Contains(ContentOption.Mods, ids);
			Assert.Contains("pack:4213:1", ids);
		}

		[Fact]
		public void APackTickStillCountsTheOtherPacksAndToggles()
		{
			// The case the pack scope covered before, now without the Vanilla and Mods toggles too.
			var ids = ContentOptions(
				new BuildingCatalogQuery(UiMenu: Menu),
				new VanillaToolbarSelection(null, new[] { 4213 }, vanillaSelected: false, modsSelected: true));

			Assert.Contains(ContentOption.Vanilla, ids);
			Assert.Contains("dlc:7", ids);
			Assert.Contains("pack:4213:1", ids);
		}

		[Fact]
		public void TheContentFreeScopeIsTheUntickedProjection()
		{
			// Counting without the Content axis is the projection the menu had before anything on it
			// was ticked, so ticking one costs no second projection.
			var source = Source();
			var adapter = new BuildingCatalogAdapter();
			_ = adapter.Build(source, new BuildingCatalogQuery(UiMenu: Menu), VanillaToolbarSelection.None, packs: Packs).FacetState;

			var ticked = adapter.Build(source, new BuildingCatalogQuery(UiMenu: Menu, DlcIds: new[] { "7" }), VanillaToolbarSelection.None, packs: Packs);
			_ = ticked.Page;
			adapter.BeginRefresh();
			_ = ticked.FacetState;

			Assert.True(adapter.LastProjectionWasHit);
		}
	}
}
