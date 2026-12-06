using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Domain.Enums;
using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// The game puts its Bridge component on quays and piers too (build style Quay, and the
	/// piers in Roads' Piers And Quays), and on the hydroelectric dam. Roads headed them all "Bridges".
	/// </summary>
	public sealed class BridgeNetsTests
	{
		[Fact]
		public void AQuayStyleNetIsAQuay()
		{
			Assert.Equal(PrefabSubCategory.Networks_Quays, BridgeNets.SubCategoryOf(isQuayStyle: true, uiCategory: "RoadsSmallRoads", prefabName: "QuayMedium01", isPathway: false));
			Assert.Equal(PrefabSubCategory.Networks_Quays, BridgeNets.SubCategoryOf(isQuayStyle: true, uiCategory: "TransportationShip", prefabName: "HarborQuay01", isPathway: false));
		}

		[Fact]
		public void AnyOtherNetTheGameFilesWithThePiersIsAPier()
		{
			// The game's id, as the indexing log reported it (2026-10-22): Elevated and Raised both.
			Assert.Equal(PrefabSubCategory.Networks_Piers, BridgeNets.SubCategoryOf(isQuayStyle: false, uiCategory: "PiersAndQuays", prefabName: "LeisurePier04Small01", isPathway: true));
		}

		[Fact]
		public void APierTheGameFilesElsewhereIsAPierByItsName()
		{
			Assert.Equal(PrefabSubCategory.Networks_Piers, BridgeNets.SubCategoryOf(isQuayStyle: false, uiCategory: "Pathways", prefabName: "Ferry Pier", isPathway: true));
			Assert.Equal(PrefabSubCategory.Networks_Piers, BridgeNets.SubCategoryOf(isQuayStyle: false, uiCategory: null, prefabName: "Fishing Pier", isPathway: false));
			Assert.Equal(PrefabSubCategory.Networks_Piers, BridgeNets.SubCategoryOf(isQuayStyle: false, uiCategory: null, prefabName: "Oil Pier", isPathway: false));
		}

		[Fact]
		public void EverythingElseIsABridge()
		{
			Assert.Equal(PrefabSubCategory.Networks_Bridges, BridgeNets.SubCategoryOf(isQuayStyle: false, uiCategory: "RoadsLargeRoads", prefabName: "Golden Gate Bridge", isPathway: false));
			Assert.Equal(PrefabSubCategory.Networks_Bridges, BridgeNets.SubCategoryOf(isQuayStyle: false, uiCategory: null, prefabName: "LiftBridge03 Train Track", isPathway: false));
		}

		[Fact]
		public void QuaysAndPiersTheGameFilesOutsideRoadsGetTheirOwnTabs()
		{
			// Since 1.7.0 the game files its piers and path quays in Roads; a mod's filed elsewhere
			// is gathered under its own kind's tab.
			Assert.True(NetworkMenuExtension.IsExtraNetwork("Networks", "Landscaping", "Roads", nameof(PrefabSubCategory.Networks_Quays)));
			Assert.True(NetworkMenuExtension.IsExtraNetwork("Networks", "Landscaping", "Roads", nameof(PrefabSubCategory.Networks_Piers)));
			Assert.False(NetworkMenuExtension.IsExtraNetwork("Networks", "Roads", "Roads", nameof(PrefabSubCategory.Networks_Piers)));
			Assert.Equal("Quays", NetworkMenuExtension.GroupId(nameof(PrefabSubCategory.Networks_Quays)));
			Assert.Equal("Piers", NetworkMenuExtension.GroupId(nameof(PrefabSubCategory.Networks_Piers)));
		}

		[Fact]
		public void ANetTheGameFilesInElectricityStaysThere()
		{
			// The hydroelectric dam is a bridge-type net placed from the Electricity menu.
			Assert.False(NetworkMenuExtension.IsExtraNetwork("Networks", "Electricity", "Roads", nameof(PrefabSubCategory.Networks_Bridges)));
			Assert.True(NetworkMenuExtension.IsExtraNetwork("Networks", "Transportation", "Roads", nameof(PrefabSubCategory.Networks_Bridges)));
		}
		[Fact]
		public void ABridgeTypeNetTheGameOffersNowhereIsNotGathered()
		{
			// Parts of buildings and bridges (Fishing Pier, "LiftBridge03 Train Track"): no menu
			// offers them on their own, so Roads does not either.
			foreach (var subCategory in new[] { nameof(PrefabSubCategory.Networks_Bridges), nameof(PrefabSubCategory.Networks_Piers), nameof(PrefabSubCategory.Networks_Quays) })
			{
				Assert.False(NetworkMenuExtension.IsExtraNetwork("Networks", null, "Roads", subCategory));
				Assert.False(NetworkMenuExtension.IsExtraNetwork("Networks", "  ", "Roads", subCategory));
			}

			// Any other network with no menu still comes in, as before.
			Assert.True(NetworkMenuExtension.IsExtraNetwork("Networks", null, "Roads", nameof(PrefabSubCategory.Networks_Tracks)));
		}

		[Fact]
		public void ABridgeThatIsAPathIsAPathBridge()
		{
			// Bike and pedestrian bridges are pathways the game raises with its Bridge component.
			Assert.Equal(PrefabSubCategory.Networks_PathBridges, BridgeNets.SubCategoryOf(isQuayStyle: false, uiCategory: "Pathways", prefabName: "Arc Pedestrian Bridge", isPathway: true));
			Assert.Equal(PrefabSubCategory.Networks_PathBridges, BridgeNets.SubCategoryOf(isQuayStyle: false, uiCategory: "BikePaths", prefabName: "Cable Stayed Bike Bridge", isPathway: true));
			// A quay that is a path (QuaySmall, the ones with bike lanes) files with the paths too.
			Assert.Equal(PrefabSubCategory.Networks_PathQuays, BridgeNets.SubCategoryOf(isQuayStyle: true, uiCategory: "BikePaths", prefabName: "QuaySmallWithBikeLanes01", isPathway: true));
			Assert.Equal(PrefabSubCategory.Networks_PathQuays, BridgeNets.SubCategoryOf(isQuayStyle: true, uiCategory: "PiersAndQuays", prefabName: "QuaySmall01", isPathway: true));
		}
	}
}
