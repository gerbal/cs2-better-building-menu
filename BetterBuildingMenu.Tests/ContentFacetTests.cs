using Colossal.PSI.Common;

using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Services;

using System.Linq;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// The Content facet, which covers only what the game's own row cannot.
	/// </summary>
	/// <remarks>
	/// Vanilla's tool-options panel is on screen while the asset menu is open, but its Pack row
	/// is the toolbar CATEGORY's (ToolbarUISystem.BindPacks, decompile :675), not the menu's:
	/// a pack only another category uses is unreachable there (cm-q7a2). So the rail offers
	/// exactly the packs that row does not list, plus a DLC shipping no pack, reachable only by
	/// DlcId, and never restates the row.
	/// </remarks>
	public class ContentFacetTests
	{
		private static readonly BuildingCatalogEntry Base = TestEntries.Make(0, "Base");

		private static BuildingCatalogEntry Entry(int id, params int[] packs) =>
			Base with { Id = id, PrefabName = $"Entry{id}", AssetPackIndices = packs };

		private static BuildingCatalogFacetGroup? ContentGroup(params BuildingCatalogEntry[] entries) =>
			ContentGroup(vanillaSelected: false, entries);

		private static BuildingCatalogFacetGroup? ContentGroup(bool vanillaSelected, params BuildingCatalogEntry[] entries) =>
			CatalogFacets
				.BuildFacetState(entries, new BuildingCatalogQuery(), vanillaSelected: vanillaSelected)
				.Groups
				.FirstOrDefault(group => group.Id == "content");

		private static readonly string BaseGameId = GameDlcIds.BaseGame.ToString(System.Globalization.CultureInfo.InvariantCulture);

		// Two pack-less DLC, so a group has a choice to offer besides whatever a test is about:
		// one option is not a choice and drops the group, which would pass an "absent" assertion
		// for the wrong reason.
		private static readonly BuildingCatalogEntry SanFrancisco = Base with { Id = 101, PrefabName = "SF", DlcId = "1" };
		private static readonly BuildingCatalogEntry Landmarks = Base with { Id = 102, PrefabName = "LM", DlcId = "2" };

		/// <summary>Packs 4211 (version 1, "Pack A") and 4212 (version 3, "Pack B"), with the game's row
		/// listing <paramref name="row"/>.</summary>
		private static AssetPackReach Reach(params int[] row) =>
			ReachOf(row, (4211, 1, "Pack A"), (4212, 3, "Pack B"));

		private static AssetPackReach ReachOf(int[] row, params (int Index, int Version, string Label)[] packs) =>
			new(packs.ToDictionary(pack => pack.Index, pack => new AssetPackChoice(pack.Index, pack.Version, pack.Label)), row);

		/// <summary>The packs of <see cref="Reach"/>, with the game's row listing 4211 and the toolbar
		/// category holding base-game and mod assets as given: the row then draws those toggles.</summary>
		private static AssetPackReach RowWith(bool vanilla, bool mods) =>
			new(Reach().Directory, new[] { 4211 }, categoryHasVanillaAssets: vanilla, categoryHasModAssets: mods);

		private static BuildingCatalogFacetGroup? Group(
			BuildingCatalogEntry[] entries,
			AssetPackReach? packs = null,
			int[]? selectedPacks = null,
			BuildingCatalogQuery? query = null,
			bool vanillaSelected = false,
			bool modsSelected = false) =>
			CatalogFacets
				.BuildFacetState(
					entries,
					query ?? new BuildingCatalogQuery(),
					vanillaSelected: vanillaSelected,
					modsSelected: modsSelected,
					packs: packs,
					selectedPacks: selectedPacks)
				.Groups
				.FirstOrDefault(group => group.Id == "content");

		private static string[] Ids(BuildingCatalogFacetGroup? group) =>
			Assert.IsType<BuildingCatalogFacetGroup>(group).Options.Select(option => option.Id).ToArray();

		[Fact]
		public void APackOnlyAnotherCategoryUsesIsOffered()
		{
			// cm-q7a2: the game's row lists the toolbar category's packs only, so Pack B, which
			// only another category of the menu uses, is reachable from nowhere but here.
			var group = Group(new[] { Entry(1, 4211), Entry(2, 4212), SanFrancisco }, Reach(4211));

			var ids = Ids(group);
			Assert.Contains("pack:4212:3", ids);
			Assert.Equal("Pack B", group!.Options.Single(option => option.Id == "pack:4212:3").Label);
			Assert.DoesNotContain(ids, id => id.StartsWith("pack:4211:"));
		}

		[Fact]
		public void ATickedPackTheRowCannotShowNarrows()
		{
			// The game's row cannot draw it ticked, so the rail's badge, the chip and the empty
			// state are the only places the player can see what is narrowing the view.
			var group = Group(new[] { Entry(1, 4211), Entry(2, 4212), SanFrancisco }, Reach(4211), selectedPacks: new[] { 4212 });

			Assert.True(Assert.IsType<BuildingCatalogFacetGroup>(group).Narrowing);
		}

		[Fact]
		public void ATickedDlcNarrows()
		{
			var group = Group(new[] { SanFrancisco, Landmarks }, query: new BuildingCatalogQuery(DlcIds: new[] { "1" }));

			Assert.True(Assert.IsType<BuildingCatalogFacetGroup>(group).Narrowing);
		}

		[Fact]
		public void OnlyWhatTheRowShowsTickedDoesNotNarrow()
		{
			// Nothing ticked, or only Base game or Mods where the game's row draws them, lit.
			var vanilla = Base with { Id = 1, PrefabName = "V", DlcId = BaseGameId };
			var mod = Base with { Id = 2, PrefabName = "M", IsModAsset = true };

			Assert.False(Assert.IsType<BuildingCatalogFacetGroup>(Group(new[] { SanFrancisco, Landmarks })).Narrowing);
			Assert.False(Assert.IsType<BuildingCatalogFacetGroup>(
				Group(new[] { vanilla, mod, SanFrancisco }, RowWith(vanilla: true, mods: true), vanillaSelected: true)).Narrowing);
			Assert.False(Assert.IsType<BuildingCatalogFacetGroup>(
				Group(new[] { vanilla, mod, SanFrancisco }, RowWith(vanilla: true, mods: true), vanillaSelected: true, modsSelected: true)).Narrowing);
		}

		[Fact]
		public void TheRowDrawsAToggleOnlyBesideAPackAndOnlyWhereTheCategoryHasSuchAssets()
		{
			// mouse-tool-options renders the whole row only while assetPacks is non-empty, and the
			// Base game and Mods buttons only under hasVanillaAssets and hasModAssets.
			var directory = Reach().Directory;

			Assert.False(new AssetPackReach(directory, null, true, true).DrawsVanilla);
			Assert.False(new AssetPackReach(directory, null, true, true).DrawsMods);
			Assert.True(new AssetPackReach(directory, new[] { 4211 }, true, false).DrawsVanilla);
			Assert.False(new AssetPackReach(directory, new[] { 4211 }, true, false).DrawsMods);
			Assert.False(new AssetPackReach(directory, new[] { 4211 }, false, true).DrawsVanilla);
			Assert.True(new AssetPackReach(directory, new[] { 4211 }, false, true).DrawsMods);
			Assert.False(AssetPackReach.None.DrawsVanilla);
		}

		[Fact]
		public void ABaseGameOrModsTickTheRowDoesNotDrawNarrows()
		{
			// The rail offers Base game and Mods wherever the menu has such assets; the game's row
			// draws each only beside a pack, and only where the toolbar CATEGORY has such assets
			// (BindPacks, GetAssetSourcesInCategory). Ticked where the row does not draw it, the
			// rail's badge and the chip are the only place the player can see it narrowing.
			var vanilla = Base with { Id = 1, PrefabName = "V", DlcId = BaseGameId };
			var mod = Base with { Id = 2, PrefabName = "M", IsModAsset = true };
			var entries = new[] { vanilla, mod, SanFrancisco };

			// A category with no pack: the row draws nothing at all.
			Assert.True(Assert.IsType<BuildingCatalogFacetGroup>(
				Group(entries, new AssetPackReach(Reach().Directory, null, categoryHasVanillaAssets: true, categoryHasModAssets: true), modsSelected: true)).Narrowing);
			Assert.True(Assert.IsType<BuildingCatalogFacetGroup>(
				Group(entries, Reach(), vanillaSelected: true)).Narrowing);

			// A row with packs, in a category with no mod assets: no Mods toggle in it.
			Assert.True(Assert.IsType<BuildingCatalogFacetGroup>(
				Group(entries, RowWith(vanilla: true, mods: false), modsSelected: true)).Narrowing);
			// Base game drawn, Mods not: the pair still narrows, through the toggle not drawn.
			Assert.True(Assert.IsType<BuildingCatalogFacetGroup>(
				Group(entries, RowWith(vanilla: true, mods: false), vanillaSelected: true, modsSelected: true)).Narrowing);
			Assert.True(Assert.IsType<BuildingCatalogFacetGroup>(
				Group(entries, RowWith(vanilla: false, mods: true), vanillaSelected: true)).Narrowing);
		}

		[Fact]
		public void APackTheGamesRowListsIsLeftToTheRow()
		{
			var group = Group(new[] { Entry(1, 4211), Entry(2, 4212), SanFrancisco, Landmarks }, Reach(4211, 4212));

			Assert.DoesNotContain(Ids(group), id => id.StartsWith("pack:"));
		}

		[Fact]
		public void EveryKnownPackIsOfferedWhenTheRowIsEmpty()
		{
			// An empty row is a Null toolbar category, a menu with none, or BindPacks' rule that
			// fewer than two choices draw nothing (:714): every pack in view is then the rail's.
			var ids = Ids(Group(new[] { Entry(1, 4211), Entry(2, 4212) }, Reach()));

			Assert.Equal(new[] { "pack:4211:1", "pack:4212:3" }, ids);
		}

		[Fact]
		public void ASelectedPackOutOfViewStaysOfferedTicked()
		{
			// Same rule as every other dimension: a selection holds its option open, or the
			// filter would run with nothing on screen to undo it.
			var group = Group(new[] { Entry(1, 4211), SanFrancisco }, Reach(), selectedPacks: new[] { 4212 });

			var pack = Assert.IsType<BuildingCatalogFacetGroup>(group).Options.Single(option => option.Id == "pack:4212:3");
			Assert.True(pack.Selected);
		}

		[Fact]
		public void ASelectedPackTheRowListsIsNotDuplicated()
		{
			// The row shows it ticked; a second, rail copy would be the same control drawn twice.
			var group = Group(new[] { Entry(1, 4211), SanFrancisco, Landmarks }, Reach(4211), selectedPacks: new[] { 4211 });

			Assert.DoesNotContain(Ids(group), id => id.StartsWith("pack:4211:"));
		}

		[Fact]
		public void APackTheDirectoryDoesNotKnowIsNotOffered()
		{
			// An AssetPackElement without AssetPackData is skipped by BindPacks, so it is no
			// control anywhere and cannot speak for its asset's DLC: that DLC stays offered.
			var group = Group(new[] { Entry(1, 999) with { DlcId = "77" }, SanFrancisco }, Reach());

			var ids = Ids(group);
			Assert.DoesNotContain(ids, id => id.StartsWith("pack:999"));
			Assert.Contains("dlc:77", ids);
		}

		[Fact]
		public void ThePackIdCarriesTheEntityVersion()
		{
			// The game reads its selection as entities, so the UI mints {index, version} from the id.
			var ids = Ids(Group(new[] { Entry(1, 4212), SanFrancisco }, Reach()));

			Assert.Contains("pack:4212:3", ids);
			Assert.DoesNotContain("pack:4212:1", ids);
		}

		[Fact]
		public void ADlcWhosePackOnlyAnotherCategoryUsesIsReachableAsThatPack()
		{
			// Before cm-q7a2 this DLC was unreachable both ways: its pack spoke for it, so no
			// dlc: option, and the row did not list the pack.
			var group = Group(new[] { Entry(1, 4212) with { DlcId = "77" }, SanFrancisco }, Reach(4211));

			var ids = Ids(group);
			Assert.Contains("pack:4212:3", ids);
			Assert.DoesNotContain("dlc:77", ids);
		}

		[Fact]
		public void ASelectedDlcNothingInViewCarriesIsHeldOpen()
		{
			var group = Group(
				new[] { SanFrancisco, Landmarks },
				Reach(),
				query: new BuildingCatalogQuery(DlcIds: new[] { "5" }));

			var dlc = Assert.IsType<BuildingCatalogFacetGroup>(group).Options.Single(option => option.Id == "dlc:5");
			Assert.True(dlc.Selected);
		}

		[Fact]
		public void TheBaseGameOptionIsHeldOpenWhileTicked()
		{
			// As Mods is: ticked with nothing base-game in view, it stays so it can be unticked here.
			var group = Group(new[] { SanFrancisco, Landmarks }, Reach(), vanillaSelected: true);

			var vanilla = Assert.IsType<BuildingCatalogFacetGroup>(group).Options.Single(option => option.Id == "vanilla");
			Assert.True(vanilla.Selected);
		}

		[Fact]
		public void OrderIsBaseGameModsPacksThenDlc()
		{
			// Packs by name, as the DLC tail is, so the lower index sorts last here.
			var reach = ReachOf(System.Array.Empty<int>(), (4211, 1, "Zeta Pack"), (4212, 3, "Alpha Pack"));
			var entries = new[]
			{
				SanFrancisco,
				Entry(1, 4211),
				Entry(2, 4212),
				Base with { Id = 3, PrefabName = "Mod", IsModAsset = true },
				Base with { Id = 4, PrefabName = "V", DlcId = BaseGameId },
			};

			Assert.Equal(
				new[] { "vanilla", "mods", "pack:4212:3", "pack:4211:1", "dlc:1" },
				Ids(Group(entries, reach)));
		}

		[Fact]
		public void ALonePackSplitsNothing()
		{
			// One option is not a choice: the group drops itself, as every other dimension does.
			Assert.Null(Group(new[] { Entry(1, 4212) }, Reach()));
		}

		[Fact]
		public void WithoutADirectoryNoPackIsOffered()
		{
			// No World, no pack directory: nothing can be minted, so nothing is offered,
			// and the rule is the one from before the rail knew the packs.
			var group = ContentGroup(Entry(1, 4211), Entry(2, 4212));

			// Nothing left to say, so the group does not draw at all.
			Assert.Null(group);
		}

		[Fact]
		public void ADlcWithNoPackIsStillOffered()
		{
			// Vanilla's Pack row is built from packs, so a DLC that ships none is
			// unreachable there. This is the whole remaining job of the group.
			var sanFrancisco = Base with { Id = 1, PrefabName = "SF", DlcId = "1" };
			var landmarks = Base with { Id = 2, PrefabName = "LM", DlcId = "2" };

			var group = ContentGroup(sanFrancisco, landmarks);

			Assert.NotNull(group);
			var ids = group!.Options.Select(option => option.Id).ToArray();
			Assert.Contains("dlc:1", ids);
			Assert.Contains("dlc:2", ids);
			Assert.DoesNotContain(ids, id => id.StartsWith("pack:"));
		}

		[Fact]
		public void ADlcWhosePackTheRowListsIsLeftToTheRow()
		{
			// Bridges & Ports has both a pack and a DLC id. Offering it here would
			// duplicate the game's Pack row entry for the same content.
			var bridges = Entry(1, 4211) with { DlcId = "77" };
			var sanFrancisco = Base with { Id = 2, PrefabName = "SF", DlcId = "1" };
			// A second pack-less DLC, because one option is not a choice and the
			// group drops itself — which would pass this test for the wrong
			// reason, by there being no group to find dlc:77 in.
			var landmarks = Base with { Id = 3, PrefabName = "LM", DlcId = "2" };

			var group = Group(new[] { bridges, sanFrancisco, landmarks }, Reach(4211));

			Assert.NotNull(group);
			var ids = group!.Options.Select(option => option.Id).ToArray();
			Assert.Contains("dlc:1", ids);
			Assert.Contains("dlc:2", ids);
			Assert.DoesNotContain("dlc:77", ids);
			Assert.DoesNotContain(ids, id => id.StartsWith("pack:"));
		}

		[Fact]
		public void BaseGameLeadsWhenSomethingNeedsNoDlc()
		{
			// "Show me only what needs no DLC" is the same question the DLC options
			// answer, and it reads first the way it does in the game's own row.
			var vanilla = Base with { Id = 1, PrefabName = "V", DlcId = GameDlcIds.BaseGame.ToString(System.Globalization.CultureInfo.InvariantCulture) };
			var sanFrancisco = Base with { Id = 2, PrefabName = "SF", DlcId = "1" };

			var group = ContentGroup(vanilla, sanFrancisco);

			Assert.NotNull(group);
			Assert.Equal("vanilla", group!.Options[0].Id);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void TheBaseGameOptionShowsTheGamesOwnVanillaToggle(bool vanillaSelected)
		{
			// The option and the game's toggle are one control drawn twice, so the
			// option is ticked exactly when the toggle is.
			var vanilla = Base with { Id = 1, PrefabName = "V", DlcId = GameDlcIds.BaseGame.ToString(System.Globalization.CultureInfo.InvariantCulture) };
			var sanFrancisco = Base with { Id = 2, PrefabName = "SF", DlcId = "1" };

			var group = ContentGroup(vanillaSelected, vanilla, sanFrancisco);

			Assert.NotNull(group);
			Assert.Equal(vanillaSelected, group!.Options.Single(option => option.Id == "vanilla").Selected);
		}
	}
}
