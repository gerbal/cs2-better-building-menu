using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Services;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// The table's metric columns a set of entries fills (cm-fc7x): Roads drew Workers,
	/// Capacity, Lot, Level and Parking as five columns of marks, because the table's
	/// columns were fixed at the seven a building has.
	/// </summary>
	public sealed class TableColumnsTests
	{
		private static BuildingCatalogEntry Road(int id) =>
			TestEntries.Make(id, $"Road {id}", category: "Networks", subCategory: "Roads", lotWidth: 0, lotDepth: 0, buildingLevel: 0)
				with { UiMenu = "Roads", UiCategory = "RoadsSmallRoads", ConstructionCost = 3_500, Upkeep = 20, CostIsPerDistance = true };

		private static BuildingCatalogEntry Garage(int id) =>
			TestEntries.Make(id, $"Garage {id}", category: "ServiceBuildings", subCategory: "Parking", lotWidth: 4, lotDepth: 6, buildingLevel: 0, hasParking: true)
				with { UiMenu = "Roads", UiCategory = "RoadsParking", ConstructionCost = 40_000, Upkeep = 500, ParkingSlots = 80 };

		private static BuildingCatalogEntry Clinic(int id) =>
			TestEntries.Make(id, $"Clinic {id}", subCategory: "Healthcare", lotWidth: 3, lotDepth: 3, buildingLevel: 0)
				with { UiMenu = "Health & Deathcare", ConstructionCost = 90_000, Upkeep = 1_000, Workers = 20, Capacity = 50 };

		[Fact]
		public void RoadsFillOnlyCostAndUpkeep()
		{
			// A road has no workers, no capacity, a 0 x 0 lot, no level and no parking:
			// every one of those cells is a mark, so none of them is a column.
			Assert.Equal(new[] { "cost", "upkeep" }, BuildingCatalogTableColumns.FilledBy(new[] { Road(1), Road(2) }));
		}

		[Fact]
		public void AColumnStaysWhereAnyOneRowFillsIt()
		{
			// A listing that mixes networks and buildings (Roads' Parking tab, or a search
			// across every menu) keeps each column some row has a figure for, in the table's order.
			Assert.Equal(
				new[] { "cost", "upkeep", "workers", "capacity", "lot", "parking" },
				BuildingCatalogTableColumns.FilledBy(new[] { Road(1), Garage(2), Clinic(3) }));
		}

		[Fact]
		public void ALevelIsOneOrMore()
		{
			// A 0 is the game saying the thing has no levels, which the cell draws as a mark.
			Assert.DoesNotContain("level", BuildingCatalogTableColumns.FilledBy(new[] { Clinic(1) }));
			Assert.Contains("level", BuildingCatalogTableColumns.FilledBy(new[] { Clinic(1), Clinic(2) with { BuildingLevel = 1 } }));
		}

		[Fact]
		public void AFreeBuildingStillFillsTheCostColumn()
		{
			// Zero is "Free" in the cell, a figure; only no cost at all is a gap.
			var free = Clinic(1) with { ConstructionCost = 0 };
			var unknown = Clinic(2) with { ConstructionCost = null };

			Assert.Contains("cost", BuildingCatalogTableColumns.FilledBy(new[] { free }));
			Assert.DoesNotContain("cost", BuildingCatalogTableColumns.FilledBy(new[] { unknown }));
			Assert.DoesNotContain("cost", BuildingCatalogTableColumns.FilledBy(new[] { unknown with { ConstructionCost = double.NaN } }));
		}

		[Fact]
		public void ALotNeedsBothSides()
		{
			Assert.DoesNotContain("lot", BuildingCatalogTableColumns.FilledBy(new[] { Road(1) with { LotWidth = 4 } }));
		}

		[Fact]
		public void NoRowsFillNoColumns()
		{
			Assert.Empty(BuildingCatalogTableColumns.FilledBy(Array.Empty<BuildingCatalogEntry>()));
		}

		[Fact]
		public void TheViewCountsEveryRowInViewNotOnlyThoseOnThePage()
		{
			// Counted over the view, not the page: a column must not appear the moment
			// Load more reaches the first row that fills it. The garage sorts last, so the
			// one row on the page is a road and the page alone would fill no parking.
			var entries = new[] { Road(1), Road(2), Road(3), Garage(4) with { Name = "Zone Garage 4" } };
			var view = new CatalogView(entries, new BuildingCatalogQuery(UiMenu: "Roads", SortColumn: "Name", Limit: 1));

			Assert.Single(view.Page.Items);
			Assert.DoesNotContain("parking", BuildingCatalogTableColumns.FilledBy(view.Page.Items));
			Assert.Contains("parking", view.TableColumns);
		}

		[Fact]
		public void TheViewIgnoresTheFacetsAsTheBoundsDo()
		{
			// A facet that hides the garage leaves the columns where they were, so narrowing
			// the list does not also redraw the header the player is reading it by.
			var entries = new[] { Road(1), Garage(2) with { IsLocked = true } };
			var view = new CatalogView(entries, new BuildingCatalogQuery(UiMenu: "Roads", Availability: new[] { "Unlocked" }));

			Assert.Equal(1, view.Page.TotalCount);
			Assert.Contains("parking", view.TableColumns);
		}

		[Fact]
		public void TheIdsAreTheTablesOwn()
		{
			// The UI keeps a column by its id; one spelled differently here is a column
			// that never shows. A hand-kept witness on each side: AssetMenuMetric in the UI.
			var source = File.ReadAllText(Path.Combine(
				TestPaths.RepoRoot(), "BetterBuildingMenu", "UI", "src", "domain", "layout", "assetMenuLayout.ts"));
			var union = Regex.Match(source, @"export type AssetMenuMetric\s*=\s*(?<ids>[^;]+);");
			Assert.True(union.Success, "AssetMenuMetric not found in assetMenuLayout.ts");

			var ids = Regex.Matches(union.Groups["ids"].Value, "\"(?<id>\\w+)\"").Select(match => match.Groups["id"].Value).ToArray();

			Assert.Equal(ids, BuildingCatalogTableColumns.Ids);
		}
	}
}
