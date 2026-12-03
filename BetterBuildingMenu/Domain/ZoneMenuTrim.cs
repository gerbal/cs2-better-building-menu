using System.Collections.Generic;

namespace BetterBuildingMenu.Domain
{
	/// <summary>Keeps the zone catalog to what the game's Zones menu offers.</summary>
	/// <remarks>
	/// The ZoneData query returns every zone prefab that exists, including ones the player can
	/// never pick, so the menu decides. A walk that sees nothing under Zones decides nothing:
	/// the catalog stays whole, since an over-broad catalog beats an empty one.
	/// </remarks>
	public static class ZoneMenuTrim
	{
		/// <summary>Drops every entry the Zones menu does not place, once the menu is found.</summary>
		/// <param name="placedInZones">The entity index of everything the walk found under Zones.</param>
		/// <returns>Whether there is a menu to trim to, and so whether the catalog is trimmed.</returns>
		public static bool Apply(List<ZoneCatalogEntry> catalog, HashSet<int> placedInZones)
		{
			if (placedInZones.Count == 0)
			{
				return false;
			}

			catalog.RemoveAll(entry => !placedInZones.Contains(entry.Id));

			return true;
		}

		/// <summary>Whether the menu walk keeps an asset the game places in this menu.</summary>
		/// <remarks>
		/// The Zones menu is for painting zones, and for the extractor placeholders vanilla offers
		/// beside them. A growable grows in its zone; an asset pack that files one under a zones
		/// tab (pack 160092 does it for 86) only puts single, plop-only buildings into the zoning
		/// menu, and the game's own toolbar shows them as such. A signature building is kept: the
		/// pack placed it there instead of under Signatures, and that is its only menu entry.
		/// Extractor placeholders carry PlaceholderBuildingData, not SpawnableBuildingData, so
		/// they are never growables here.
		/// </remarks>
		/// <param name="isGrowable">The asset carries SpawnableBuildingData.</param>
		/// <param name="isSignature">The asset carries SignatureBuildingData.</param>
		public static bool KeepsPlacement(string? menu, bool isGrowable, bool isSignature) =>
			!VanillaMenus.IsZones(menu) || !isGrowable || isSignature;
	}
}
