using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Domain.Catalog;
using BetterBuildingMenu.Domain.Enums;

using Colossal.PSI.Common;

using Game.Prefabs;

using System.Collections.Generic;
using System.Runtime.CompilerServices;

using Unity.Entities;
using Unity.Mathematics;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>The rules that fill an admitted entry from what the pass read off the prefab.</summary>
	public sealed class EntryBuilderTests
	{
		private static readonly PrefabReading Clinic = new("Clinic01", "Medical Clinic");

		private static PrefabIndex Built(PrefabReading reading, PrefabCategory category = PrefabCategory.ServiceBuildings,
			PrefabSubCategory subCategory = PrefabSubCategory.ServiceBuildings_Health, VanillaMenuIndex? menus = null)
		{
			var entry = new PrefabIndex(TestPrefabs.Prefab()) { Category = category, SubCategory = subCategory };
			EntryBuilder.Apply(entry, 7, reading, menus ?? VanillaMenuIndex.Empty);
			return entry;
		}

		/// <summary>An entry as a processor leaves it: filed under a subcategory, with what it set itself.</summary>
		private static PrefabIndex Health(string? thumbnail = null, string? pdxModsId = null, int2? lot = null)
		{
			var entry = TestPrefabs.Entry(0, PrefabCategory.ServiceBuildings, PrefabSubCategory.ServiceBuildings_Health);
			entry.Thumbnail = thumbnail;
			entry.PdxModsId = pdxModsId;
			entry.LotSize = lot ?? default;
			return entry;
		}

		private static VanillaMenuIndex Placing(int id, string menu, string category, int priority) =>
			new(
				new Dictionary<int, VanillaMenuPlacement> { [id] = new(default(Entity), menu, category, priority) },
				new Dictionary<int, string>(),
				new Dictionary<string, Entity>(),
				System.Array.Empty<VanillaMenuCategory>(),
				new Dictionary<string, List<VanillaMenuCategory>>());

		[Fact]
		public void TheEntryIsNamedAfterThePrefabAndTheGamesTitle()
		{
			var entry = Built(Clinic);

			Assert.Equal((7, "Clinic01", "Medical Clinic", "Medical Clinic"), (entry.Id, entry.PrefabName, entry.AssetName, entry.Name));
		}

		[Fact]
		public void AThumbnailOrThemeTheProcessorSetIsKept()
		{
			var entry = Health(thumbnail: "processor.png");
			EntryBuilder.Apply(entry, 1, Clinic with { Thumbnail = "game.png" }, VanillaMenuIndex.Empty);
			Assert.Equal("processor.png", entry.Thumbnail);

			Assert.Equal("game.png", Built(Clinic with { Thumbnail = "game.png" }).Thumbnail);
		}

		[Fact]
		public void TheFallbackIconsAreTheSubcategorysOwn()
		{
			var entry = Built(Clinic);
			var icon = CategoryIconAttribute.GetAttribute(PrefabSubCategory.ServiceBuildings_Health).Icon;

			Assert.Equal((icon, icon), (entry.FallbackThumbnail, entry.CategoryThumbnail));
		}

		[Theory]
		[InlineData(true, false, false, false)]
		[InlineData(false, true, false, false)]
		[InlineData(false, false, true, false)]
		[InlineData(false, false, false, true)]
		public void AnyOneMarkMakesABuildingAnExtension(bool extensionPrefab, bool extensionData, bool upgradeData, bool upgrade)
		{
			var reading = Clinic with
			{
				IsExtensionPrefab = extensionPrefab,
				HasBuildingExtensionData = extensionData,
				HasServiceUpgradeData = upgradeData,
				HasServiceUpgrade = upgrade,
			};

			Assert.Equal(new[] { "Clinic01" }, Built(reading).ExtensionIds);
			// Only a building can be one: a network with the same marks is not.
			Assert.Empty(Built(reading, PrefabCategory.Networks, PrefabSubCategory.Networks_Roads).ExtensionIds!);
		}

		[Fact]
		public void OnlyServiceUpgradeDataHidesAnUpgradeFromTheList()
		{
			// Vanilla's own test in FilterOutUpgrades: the other extension marks list it.
			Assert.False(Built(Clinic with { IsExtensionPrefab = true, HasServiceUpgrade = true }).IsServiceUpgrade);
			Assert.True(Built(Clinic with { HasServiceUpgradeData = true }).IsServiceUpgrade);
		}

		[Fact]
		public void WithoutAUIObjectAnEntryOrdersLast()
		{
			Assert.Equal(int.MaxValue, Built(Clinic).UIOrder);
			Assert.Equal(40, Built(Clinic with { UiPriority = 40 }).UIOrder);
		}

		[Fact]
		public void TheManagedGroupPlacesAnEntryTheMenusDoNot()
		{
			var entry = Built(Clinic with { GroupCategory = "HealthcareHealth", GroupMenu = "Healthcare", GroupPriority = 10 });

			Assert.Equal(("HealthcareHealth", "Healthcare", 10), (entry.UiCategoryName, entry.UiMenuName, entry.UiCategoryPriority));
		}

		[Fact]
		public void TheEntityWorldsPlacementWinsOverTheManagedGroup()
		{
			// A mod that regroups the menu at runtime edits the entity world and leaves the
			// managed group on the stock tab.
			var entry = Built(
				Clinic with { GroupCategory = "HealthcareHealth", GroupMenu = "Healthcare", GroupPriority = 10 },
				menus: Placing(7, "Landscaping", "LandscapingMisc", 30));

			Assert.Equal(("LandscapingMisc", "Landscaping", 30), (entry.UiCategoryName, entry.UiMenuName, entry.UiCategoryPriority));
		}

		[Fact]
		public void APillarsVariantsAreNotARandomPick()
		{
			Assert.True(Built(Clinic with { HasPlaceholderObjectData = true }).IsRandom);
			Assert.False(Built(Clinic with { HasPlaceholderObjectData = true }, PrefabCategory.Networks, PrefabSubCategory.Networks_Pillars).IsRandom);
			Assert.False(Built(Clinic).IsRandom);
		}

		[Fact]
		public void AParadoxModsIdOverwritesAnyOtherOnlyWhenTheAssetCameFromThere()
		{
			var entry = Health(pdxModsId: "from-override");
			EntryBuilder.Apply(entry, 1, Clinic, VanillaMenuIndex.Empty);
			Assert.Equal("from-override", entry.PdxModsId);

			EntryBuilder.Apply(entry, 1, Clinic with { ParadoxModsId = "98765" }, VanillaMenuIndex.Empty);
			Assert.Equal("98765", entry.PdxModsId);
		}

		[Fact]
		public void AssetPacksDropTheMissingOnesAndAreNeverNull()
		{
			var pack = (AssetPackPrefab)RuntimeHelpers.GetUninitializedObject(typeof(AssetPackPrefab));

			Assert.Empty(Built(Clinic).AssetPacks!);
			Assert.Equal(new[] { pack }, Built(Clinic with { AssetPacks = new[] { null, pack } }).AssetPacks);
		}

		[Fact]
		public void TheDlcIsTheRequirementsElseTheBaseGameForABuiltinElseNone()
		{
			var dlc = new DlcId(5);

			Assert.Equal(dlc, Built(Clinic with { RequiredDlc = dlc, IsBuiltin = true }).DlcId);
			Assert.Equal(DlcId.BaseGame, Built(Clinic with { IsBuiltin = true }).DlcId);
			Assert.Equal(DlcId.Invalid, Built(Clinic).DlcId);
			Assert.True(Built(Clinic with { IsBuiltin = true }).IsVanilla);
		}

		[Fact]
		public void ALotIsSetOnlyWhereOneWasRead()
		{
			Assert.Equal(new int2(3, 4), Built(Clinic with { LotSize = new int2(3, 4) }).LotSize);

			var entry = Health(lot: new int2(2, 2));
			EntryBuilder.Apply(entry, 1, Clinic, VanillaMenuIndex.Empty);
			Assert.Equal(new int2(2, 2), entry.LotSize);
		}
	}
}
