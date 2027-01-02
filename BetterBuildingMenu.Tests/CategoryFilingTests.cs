using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Domain.Catalog;
using BetterBuildingMenu.Domain.Enums;

using System.Collections.Generic;
using System.Linq;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	public sealed class CategoryFilingTests
	{
		[Fact]
		public void ANewIndexIsEmptyAndNotReady()
		{
			var index = new CatalogIndex();

			Assert.False(index.IsReady);
			Assert.Empty(index.All);
		}

		[Fact]
		public void AnEntryIsListedUnderEverythingAndItsSubcategoryOnly()
		{
			var index = new CatalogIndex();
			var road = TestPrefabs.Entry(7, PrefabCategory.Networks, PrefabSubCategory.Networks_Roads);

			index.File(road);

			Assert.Same(road, index.Get(7));
			Assert.Same(road, At(ListOf(index, PrefabCategory.Networks, PrefabSubCategory.Networks_Roads), 7));
			// Not a second copy under its category's catch-all: nothing reads one.
			Assert.Empty(ListOf(index, PrefabCategory.Networks, PrefabSubCategory.Any));
		}

		[Fact]
		public void AnEntryFiledUnderItsCategoryAloneIsListedInTheCatchAll()
		{
			// A Find It override can name a category and no subcategory.
			var index = new CatalogIndex();
			var tree = TestPrefabs.Entry(7, PrefabCategory.Trees, PrefabSubCategory.Any);

			index.File(tree);
			Assert.Same(tree, At(ListOf(index, PrefabCategory.Trees, PrefabSubCategory.Any), 7));

			index.Remove(7);
			Assert.Empty(ListOf(index, PrefabCategory.Trees, PrefabSubCategory.Any));
		}

		[Fact]
		public void ALaterClaimOnTheSamePrefabLeavesItListedUnderOneCategoryOnly()
		{
			// Two processors can claim one prefab. The later entry wins, and the earlier
			// one must not stay behind in the lists only it was filed in.
			var index = new CatalogIndex();
			var earlier = TestPrefabs.Entry(7, PrefabCategory.ServiceBuildings, PrefabSubCategory.ServiceBuildings_Electricity);
			var later = TestPrefabs.Entry(7, PrefabCategory.Props, PrefabSubCategory.Props_Misc);

			index.File(earlier);
			index.File(later);

			Assert.Same(later, index.Get(7));
			Assert.Same(later, At(ListOf(index, PrefabCategory.Props, PrefabSubCategory.Props_Misc), 7));
			Assert.DoesNotContain(ListOf(index, PrefabCategory.ServiceBuildings, PrefabSubCategory.ServiceBuildings_Electricity), entry => entry.Id == 7);
		}

		[Fact]
		public void RefilingInTheSameCategoryKeepsOneEntry()
		{
			var index = new CatalogIndex();

			index.File(TestPrefabs.Entry(7, PrefabCategory.Networks, PrefabSubCategory.Networks_Roads));
			index.File(TestPrefabs.Entry(7, PrefabCategory.Networks, PrefabSubCategory.Networks_Roads));

			Assert.Single(index.All);
			Assert.Single(ListOf(index, PrefabCategory.Networks, PrefabSubCategory.Networks_Roads));
		}

		[Fact]
		public void RemovingAnEntryTakesItOutOfEveryList()
		{
			var index = new CatalogIndex();
			index.File(TestPrefabs.Entry(7, PrefabCategory.Networks, PrefabSubCategory.Networks_Roads));

			index.Remove(7);
			// Removing what is not there is a no-op, as a partial pass relies on.
			index.Remove(8);

			Assert.Null(index.Get(7));
			Assert.Empty(index.All);
			Assert.Empty(ListOf(index, PrefabCategory.Networks, PrefabSubCategory.Networks_Roads));
		}

		[Fact]
		public void AnEntryIsFoundByItsPrefabName()
		{
			var index = TestPrefabs.ReadyIndex(TestPrefabs.Named(7, "Small Road", PrefabCategory.Networks, PrefabSubCategory.Networks_Roads));

			Assert.Equal(7, index.GetByPrefabName("Small Road")?.Id);
			Assert.Null(index.GetByPrefabName("Highway"));
			// Names are exact, as the game's are.
			Assert.Null(index.GetByPrefabName("small road"));
		}

		[Fact]
		public void TheFirstInNameOrderAnswersWhenTwoShareAPrefabName()
		{
			var index = TestPrefabs.ReadyIndex(
				TestPrefabs.Named(7, "Small Road", PrefabCategory.Networks, PrefabSubCategory.Networks_Roads, "Small Road B"),
				TestPrefabs.Named(8, "Small Road", PrefabCategory.Networks, PrefabSubCategory.Networks_Roads, "Small Road A"));

			Assert.Equal(8, index.GetByPrefabName("Small Road")?.Id);
		}

		[Fact]
		public void TheFirstInNameOrderAnswersAcrossCategories()
		{
			// Not the first category's, the first filed or the lowest id: the one first by name,
			// which here is in the later category, filed last, with the higher id.
			var index = TestPrefabs.ReadyIndex(
				TestPrefabs.Named(7, "Shared", PrefabCategory.Networks, PrefabSubCategory.Networks_Roads, "Zeta"),
				TestPrefabs.Named(8, "Shared", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Alpha"));

			Assert.Equal(8, index.GetByPrefabName("Shared")?.Id);
		}

		[Fact]
		public void ANamesakeFiledAfterALookupThatSortsFirstAnswersNext()
		{
			var index = TestPrefabs.ReadyIndex(TestPrefabs.Named(7, "Shared", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Zeta"));
			Assert.Equal(7, index.GetByPrefabName("Shared")?.Id);

			index.File(TestPrefabs.Named(9, "Shared", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Alpha"));

			Assert.Equal(9, index.GetByPrefabName("Shared")?.Id);
		}

		[Fact]
		public void TheNameLookupFollowsFilingAndRemoving()
		{
			// Kept in step with every edit, so a lookup made before one must not answer after it.
			var index = TestPrefabs.ReadyIndex(TestPrefabs.Named(7, "Small Road", PrefabCategory.Networks, PrefabSubCategory.Networks_Roads));
			Assert.Equal(7, index.GetByPrefabName("Small Road")?.Id);

			index.Remove(7);
			Assert.Null(index.GetByPrefabName("Small Road"));

			index.File(TestPrefabs.Named(9, "Small Road", PrefabCategory.Networks, PrefabSubCategory.Networks_Roads));
			Assert.Equal(9, index.GetByPrefabName("Small Road")?.Id);
		}

		[Fact]
		public void RepeatedNamesAreNumberedInPrefabNameOrderAndUpgradesAreNot()
		{
			var wingA = TestPrefabs.Named(1, "SchoolWing01", PrefabCategory.ServiceBuildings, PrefabSubCategory.ServiceBuildings_EducationResearch, "Extension Wing");
			var wingB = TestPrefabs.Named(2, "SchoolWing02", PrefabCategory.ServiceBuildings, PrefabSubCategory.ServiceBuildings_EducationResearch, "Extension Wing");
			wingA.IsServiceUpgrade = wingB.IsServiceUpgrade = true;
			var index = TestPrefabs.PlacedIndex(
				TestPrefabs.Named(4, "Park02", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Park"),
				TestPrefabs.Named(3, "Park01", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Park"),
				TestPrefabs.Named(5, "Fountain", PrefabCategory.Props, PrefabSubCategory.Props_Misc),
				wingA,
				wingB);

			index.NumberDuplicateNames();

			Assert.Equal("Park 1", index.Get(3)?.Name);
			Assert.Equal("Park 2", index.Get(4)?.Name);
			Assert.Equal("Fountain", index.Get(5)?.Name);
			Assert.Equal("Extension Wing", index.Get(1)?.Name);
			Assert.Equal("Extension Wing", index.Get(2)?.Name);
		}

		[Fact]
		public void ANamesakeNoMenuListsIsNotCounted()
		{
			// Two versions of one building, of which the city's menu lists the one that fits it:
			// Vehicle Ferries has a terminal for driving on the right and one for the left.
			var right = TestPrefabs.Named(1, "Terminal", PrefabCategory.ServiceBuildings, PrefabSubCategory.ServiceBuildings_Transportation, "Terminal");
			var left = TestPrefabs.Named(2, "Terminal Left", PrefabCategory.ServiceBuildings, PrefabSubCategory.ServiceBuildings_Transportation, "Terminal");
			var index = TestPrefabs.PlacedIndex(right, left);

			index.NumberDuplicateNames();
			Assert.Equal(new[] { "Terminal 1", "Terminal 2" }, new[] { right.Name, left.Name });

			index.RefreshPlacements(new Dictionary<int, VanillaMenuPlacement> { [2] = new(default, "Transportation", "TransportationWater", 0) });
			index.NumberDuplicateNames();
			Assert.Equal(new[] { "Terminal", "Terminal" }, new[] { right.Name, left.Name });
		}

		[Fact]
		public void NamesakesThatShareAPrefabNameTooAreNumberedInIdOrder()
		{
			// Nothing else tells them apart, and a pass files them in whatever order the game's
			// queries give.
			var index = TestPrefabs.PlacedIndex(
				TestPrefabs.Named(4, "Park01", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Park"),
				TestPrefabs.Named(3, "Park01", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Park"));

			index.NumberDuplicateNames();

			Assert.Equal("Park 1", index.Get(3)?.Name);
			Assert.Equal("Park 2", index.Get(4)?.Name);
		}

		[Fact]
		public void NumberingReordersEveryListAndTheNameLookup()
		{
			// Lists are in name order, cached; numbering renames, so every order and the
			// name lookup's choice between namesakes must be worked out again.
			var zeta = TestPrefabs.Named(1, "Shared", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Zeta");
			var alpha = TestPrefabs.Named(2, "Shared", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Alpha");
			var index = TestPrefabs.ReadyIndex(zeta, alpha);
			Assert.Equal(2, index.GetByPrefabName("Shared")?.Id);
			Assert.Equal(new[] { 2, 1 }, ListOf(index, PrefabCategory.Props, PrefabSubCategory.Props_Misc).Select(entry => entry.Id));

			zeta.AssetName = "Aardvark";
			index.NumberDuplicateNames();

			Assert.Equal(1, index.GetByPrefabName("Shared")?.Id);
			Assert.Equal(new[] { 1, 2 }, ListOf(index, PrefabCategory.Props, PrefabSubCategory.Props_Misc).Select(entry => entry.Id));
			Assert.Equal(new[] { 1, 2 }, index.All.Select(entry => entry.Id));
		}

		[Fact]
		public void EqualDisplayNamesResolveToTheLowerId()
		{
			// Upgrades keep their plain names, so two namesakes can share a display name too.
			var laterFiledFirst = TestPrefabs.ReadyIndex(
				TestPrefabs.Named(9, "Wing", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Extension Wing"),
				TestPrefabs.Named(4, "Wing", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Extension Wing"));
			var lowerFiledFirst = TestPrefabs.ReadyIndex(
				TestPrefabs.Named(4, "Wing", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Extension Wing"),
				TestPrefabs.Named(9, "Wing", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Extension Wing"));

			Assert.Equal(4, laterFiledFirst.GetByPrefabName("Wing")?.Id);
			Assert.Equal(4, lowerFiledFirst.GetByPrefabName("Wing")?.Id);
			// And the lists agree, whatever order the entries were filed in.
			Assert.Equal(new[] { 4, 9 }, laterFiledFirst.All.Select(entry => entry.Id));
			Assert.Equal(new[] { 4, 9 }, ListOf(laterFiledFirst, PrefabCategory.Props, PrefabSubCategory.Props_Misc).Select(entry => entry.Id));
		}

		[Fact]
		public void NamesakesAreOrderedByDisplayNameIgnoringCase()
		{
			var index = TestPrefabs.ReadyIndex(
				TestPrefabs.Named(2, "Shared", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Beta"),
				TestPrefabs.Named(1, "Shared", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "alpha"));

			Assert.Equal(1, index.GetByPrefabName("Shared")?.Id);
		}

		[Fact]
		public void AnEntryWithNoPrefabNameIsNotFoundByName()
		{
			var index = TestPrefabs.ReadyIndex(TestPrefabs.Named(1, "", PrefabCategory.Props, PrefabSubCategory.Props_Misc, "Unnamed"));

			Assert.Null(index.GetByPrefabName(""));

			index.Remove(1);
			Assert.Empty(index.All);
		}

		[Fact]
		public void RefilingAnIdUnderAnotherNameMovesItsLookup()
		{
			var index = TestPrefabs.ReadyIndex(TestPrefabs.Named(7, "RoadA", PrefabCategory.Networks, PrefabSubCategory.Networks_Roads));

			index.File(TestPrefabs.Named(7, "RoadB", PrefabCategory.Networks, PrefabSubCategory.Networks_Roads));

			Assert.Null(index.GetByPrefabName("RoadA"));
			Assert.Equal(7, index.GetByPrefabName("RoadB")?.Id);
		}

		[Fact]
		public void RemovingNamesakesTakesOutEveryOneItPicksAndNoOther()
		{
			// As a partial pass does for a recreated prefab: the kept namesake sorts first,
			// and the ones after it still go.
			var index = TestPrefabs.ReadyIndex(
				TestPrefabs.Named(1, "Road01", PrefabCategory.Networks, PrefabSubCategory.Networks_Roads, "Road C"),
				TestPrefabs.Named(2, "Road01", PrefabCategory.Networks, PrefabSubCategory.Networks_Roads, "Road A"),
				TestPrefabs.Named(3, "Road01", PrefabCategory.Networks, PrefabSubCategory.Networks_Roads, "Road B"),
				TestPrefabs.Named(4, "Road02", PrefabCategory.Networks, PrefabSubCategory.Networks_Roads));

			Assert.Equal(2, index.RemoveNamesakes("Road01", entry => entry.Id != 2));

			Assert.Equal(new[] { 2, 4 }, index.All.Select(entry => entry.Id).OrderBy(id => id));
			Assert.Equal(new[] { 2, 4 }, ListOf(index, PrefabCategory.Networks, PrefabSubCategory.Networks_Roads).Select(entry => entry.Id).OrderBy(id => id));
			Assert.Equal(2, index.GetByPrefabName("Road01")?.Id);
			Assert.Equal(0, index.RemoveNamesakes("Highway", _ => true));
		}

		[Fact]
		public void RefilingAnEntryLeavesItOneNamesake()
		{
			var index = TestPrefabs.ReadyIndex(TestPrefabs.Named(7, "Road01", PrefabCategory.Networks, PrefabSubCategory.Networks_Roads));

			index.File(TestPrefabs.Named(7, "Road01", PrefabCategory.Props, PrefabSubCategory.Props_Misc));

			Assert.Equal(1, index.RemoveNamesakes("Road01", _ => true));
			Assert.Null(index.GetByPrefabName("Road01"));
			Assert.Empty(index.All);
		}

		[Fact]
		public void AnUnindexedIdHasNoEntryAndNoPrefab()
		{
			var index = new CatalogIndex();

			Assert.Null(index.Get(0));
			Assert.Null(index.GetPrefab(0));
		}

		[Fact]
		public void ASubcategoryBelongsToOneCategory()
		{
			var categories = System.Enum.GetValues(typeof(PrefabCategory)).Cast<PrefabCategory>().ToList();

			foreach (PrefabSubCategory subCategory in System.Enum.GetValues(typeof(PrefabSubCategory)))
			{
				// The obsolete members that repeat a category's value open its block and are no subcategory.
				if (subCategory is PrefabSubCategory.Any || System.Enum.IsDefined(typeof(PrefabCategory), (int)subCategory))
				{
					continue;
				}

				Assert.Equal(new[] { subCategory.CategoryOf() }, categories.Where(category => category.Contains(subCategory)));
			}
		}

		[Fact]
		public void AnyBelongsToNoOneCategory()
		{
			Assert.Throws<System.ArgumentOutOfRangeException>(() => PrefabSubCategory.Any.CategoryOf());
			Assert.DoesNotContain(System.Enum.GetValues(typeof(PrefabCategory)).Cast<PrefabCategory>(), category => category.Contains(PrefabSubCategory.Any));
		}

		/// <summary>The entries filed under one subcategory, in the index's name order.</summary>
		private static System.Collections.Generic.List<PrefabIndex> ListOf(CatalogIndex index, PrefabCategory category, PrefabSubCategory subCategory) =>
			index.All.Where(entry => entry.Category == category && entry.SubCategory == subCategory).ToList();

		private static PrefabIndex At(System.Collections.Generic.List<PrefabIndex> list, int id) => list.Single(entry => entry.Id == id);
	}
}
