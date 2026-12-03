using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Domain.Enums;
using BetterBuildingMenu.Services;

using System;
using System.Linq;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// The strip's school-tier and branch tabs that hold a newly unlocked asset, so they pip as the
	/// category tabs do (cm-9qnt).
	/// </summary>
	/// <remarks>
	/// A category pip is keyed on the category the game files the asset under, which no tier or
	/// branch id ever equals; these tabs are matched the way the query matches them when chosen.
	/// </remarks>
	public sealed class UnlockTabsTests
	{
		private static BuildingCatalogEntry E(int id, string menu, string uiCategory, string branch = "", int depth = 0) =>
			TestEntries.Make(id, $"Asset {id}", prefabName: $"Asset{id}")
				with { UiMenu = menu, UiCategory = uiCategory, DevTreeBranch = branch.Length > 0 ? branch : null, DevTreeBranchDepth = depth };

		private static BuildingCatalogEntry School(int id, string uiCategory, int level) =>
			E(id, "Education", uiCategory) with { EducationLevel = level };

		[Fact]
		public void ASchoolTierHoldingANewSchoolIsNamed()
		{
			var view = new CatalogView(
				new[]
				{
					School(1, "EducationEducation", 1),
					School(2, "EducationEducation", 2),
					School(3, "EducationEducation", 3),
					School(4, "EducationResearch", 0),
				},
				new BuildingCatalogQuery(UiMenu: "Education"));

			Assert.Equal(new[] { "3" }, view.TabsHolding(new[] { 3 }));
			// An entry no tier holds names none.
			Assert.Empty(view.TabsHolding(new[] { 4 }));
		}

		[Fact]
		public void AnExpandedCategorysBranchHoldingANewAssetIsNamed()
		{
			// Healthcare's shape: one category split into its branches, beside another drawn whole.
			var view = new CatalogView(
				new[]
				{
					E(1, "Healthcare", "HealthcareHealth", "Clinics", 0),
					E(2, "Healthcare", "HealthcareHealth", "Hospitals", 1),
					E(3, "Healthcare", "HealthcareDeath", "Deathcare", 2),
				},
				new BuildingCatalogQuery(UiMenu: "Healthcare"));

			Assert.Contains(view.ExpandedCategories, c => c.CategoryId == "HealthcareHealth");
			Assert.Equal(new[] { "Hospitals" }, view.TabsHolding(new[] { 2 }));
		}

		[Fact]
		public void TheFallbackStripsBranchHoldingANewAssetIsNamed()
		{
			// One vanilla category, so the strip draws the development tree instead.
			var view = new CatalogView(
				new[]
				{
					E(1, "Garbage", "GarbageGarbage", "Landfills", 0),
					E(2, "Garbage", "GarbageGarbage", "Recycling", 1),
					E(3, "Garbage", "GarbageGarbage", "Recycling", 1),
				},
				new BuildingCatalogQuery(UiMenu: "Garbage"));

			Assert.Equal(new[] { "Landfills", "Recycling" }, view.StripTabs.Select(tab => tab.Id).ToArray());
			Assert.Equal(new[] { "Recycling" }, view.TabsHolding(new[] { 3 }));
		}

		[Fact]
		public void ABranchTheMenuRelabelsIsNamedAsTheStripNamesIt()
		{
			// Another service's node strips with the root's buildings under the service's word,
			// which is the tab id; the entry's own branch is not.
			var view = new CatalogView(
				new[]
				{
					E(1, "Garbage", "GarbageGarbage", "Garbage", 0),
					E(2, "Garbage", "GarbageGarbage", "Recycling", 1),
					E(3, "Garbage", "GarbageGarbage", "Industrial Waste", 1) with { StripBranch = "Garbage" },
				},
				new BuildingCatalogQuery(UiMenu: "Garbage"));

			Assert.Equal(new[] { "Garbage" }, view.TabsHolding(new[] { 3 }));
		}

		[Fact]
		public void ADensityTabHoldingANewZoneIsNamed()
		{
			var zone = (int id, string category, ZoneTypeFilter density) =>
				E(id, "Zones", category) with { ZoneType = density };
			var view = new CatalogView(
				new[]
				{
					zone(1, "ZonesResidential", ZoneTypeFilter.Low),
					zone(2, "ZonesResidential", ZoneTypeFilter.High),
					zone(3, "ZonesCommercial", ZoneTypeFilter.Low),
					zone(4, "ZonesCommercial", ZoneTypeFilter.High),
				},
				new BuildingCatalogQuery(UiMenu: "Zones"));

			Assert.Equal(
				new[] { StripAxes.DensityTab.Format("ZonesResidential", BuildingCatalogLabels.DensityTier(ZoneTypeFilter.High)) },
				view.TabsHolding(new[] { 2 }));
		}

		[Fact]
		public void NothingNewNamesNoTab()
		{
			var view = new CatalogView(
				new[]
				{
					School(1, "EducationEducation", 1),
					School(2, "EducationEducation", 2),
					E(9, "Parks", "ParksParks") with { EducationLevel = 2 },
				},
				new BuildingCatalogQuery(UiMenu: "Education"));

			Assert.Empty(view.TabsHolding(Array.Empty<int>()));
			// Marked in another menu, though it would match this strip's level 2: not this
			// strip's to pip.
			Assert.Empty(view.TabsHolding(new[] { 9 }));
		}
	}
}
