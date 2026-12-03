using BetterBuildingMenu.Domain.Catalog;
using BetterBuildingMenu.Domain.Enums;

using Colossal.PSI.Common;

using Game.Prefabs;

using System;
using System.Linq;

using Unity.Mathematics;

namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// What the index pass reads off one prefab, its entity and its authoring components for
	/// <see cref="EntryBuilder"/>: plain values, so the rules that turn them into an entry run
	/// without a live world.
	/// </summary>
	/// <param name="PrefabName">The prefab's name, the id the game and the UI share.</param>
	/// <param name="AssetName">The game's title for it, or its name made readable.</param>
	/// <param name="Thumbnail">The game's own thumbnail, if it draws one.</param>
	/// <param name="Theme">Its ThemeObject's theme.</param>
	/// <param name="IsBuiltin">The base game's, not a mod's.</param>
	/// <param name="IsExtensionPrefab">A BuildingExtensionPrefab.</param>
	/// <param name="HasBuildingExtensionData">The entity carries BuildingExtensionData.</param>
	/// <param name="HasServiceUpgradeData">The entity carries ServiceUpgradeData.</param>
	/// <param name="HasServiceUpgrade">The prefab carries the ServiceUpgrade component.</param>
	/// <param name="UiPriority">Its UIObject's priority, if it has a UIObject.</param>
	/// <param name="GroupCategory">The name of its UIObject's group: its category.</param>
	/// <param name="GroupMenu">The menu its group names, when the group is a UIAssetCategoryPrefab.</param>
	/// <param name="GroupPriority">That category's own priority; 0 when the group is no category.</param>
	/// <param name="HasPlaceholderObjectData">The entity carries PlaceholderObjectData: one of several
	/// variants is placed at random.</param>
	/// <param name="ParadoxModsId">Its Paradox Mods id, for an asset from that database.</param>
	/// <param name="AssetPacks">Its AssetPackItem's packs, nulls included, or null without one.</param>
	/// <param name="RequiredDlc">The DLC its ContentPrerequisite requires, if it has one.</param>
	/// <param name="LotSize">The entity's BuildingData lot, else its BuildingExtensionData lot.</param>
	public sealed record PrefabReading(
		string PrefabName,
		string AssetName,
		string? Thumbnail = null,
		ThemePrefab? Theme = null,
		bool IsBuiltin = false,
		bool IsExtensionPrefab = false,
		bool HasBuildingExtensionData = false,
		bool HasServiceUpgradeData = false,
		bool HasServiceUpgrade = false,
		int? UiPriority = null,
		string? GroupCategory = null,
		string? GroupMenu = null,
		int GroupPriority = 0,
		bool HasPlaceholderObjectData = false,
		string? ParadoxModsId = null,
		AssetPackPrefab?[]? AssetPacks = null,
		DlcId? RequiredDlc = null,
		int2? LotSize = null);

	/// <summary>
	/// The rules that fill an admitted entry from what the pass read: its names, where the game
	/// files it, what kind of thing it is, where it came from.
	/// </summary>
	/// <remarks>
	/// The figures (PrefabFacts), the lock and the development tree are read separately, from the
	/// entity; none of them reads a field set here except UiMenuName, which the tree's root bucket
	/// is named by, so this runs first. A field the processor already filled is kept where the rule
	/// says ??=.
	/// </remarks>
	public static class EntryBuilder
	{
		public static void Apply(PrefabIndex entry, int id, PrefabReading reading, VanillaMenuIndex menus)
		{
			entry.Id = id;
			entry.PrefabName = reading.PrefabName;
			entry.AssetName = reading.AssetName;
			entry.Name = entry.AssetName;
			entry.Thumbnail ??= reading.Thumbnail;
			entry.FallbackThumbnail ??= CategoryIconAttribute.GetAttribute(entry.SubCategory).Icon;
			entry.CategoryThumbnail ??= CategoryIconAttribute.GetAttribute(entry.SubCategory).Icon;
			entry.Theme ??= reading.Theme;
			entry.ExtensionIds ??= IsBuildingExtension(entry.Category, reading) ? new[] { reading.PrefabName } : Array.Empty<string>();
			// Narrower than IsBuildingExtension, deliberately: this is vanilla's exact test in
			// FilterOutUpgrades, so what we hide from the list is precisely what the game hides
			// from its grid.
			entry.IsServiceUpgrade = reading.HasServiceUpgradeData;
			entry.UIOrder = reading.UiPriority ?? int.MaxValue;
			// The entity world's placement wins: mods that regroup the menu at runtime edit it
			// there and leave the managed group on the stock tab. One assignment of all three, so
			// the priority cannot drift from its category.
			(entry.UiCategoryName, entry.UiMenuName, entry.UiCategoryPriority) =
				menus.Placements.TryGetValue(id, out var placed)
					? MenuPlacementOverride.Resolve(
						reading.GroupCategory, reading.GroupMenu, reading.GroupPriority, placed.Category, placed.Menu, placed.CategoryPriority)
					: (reading.GroupCategory, reading.GroupMenu, reading.GroupPriority);
			entry.IsVanilla = reading.IsBuiltin;
			// A pillar's variants are its heights, not a random pick.
			entry.IsRandom = entry.SubCategory is not PrefabSubCategory.Networks_Pillars && reading.HasPlaceholderObjectData;

			if (reading.ParadoxModsId is not null)
			{
				entry.PdxModsId = reading.ParadoxModsId;
			}

			// Asset packs come off the prefab's own AssetPackItem and are independent of DLC
			// ownership, so they are read for every prefab.
			entry.AssetPacks = reading.AssetPacks?.OfType<AssetPackPrefab>().ToArray() ?? Array.Empty<AssetPackPrefab>();
			entry.DlcId = DlcOf(reading);

			if (reading.LotSize is { } lot)
			{
				entry.LotSize = lot;
			}
		}

		/// <summary>Whether the prefab is a building's upgrade or extension.</summary>
		/// <remarks>Service upgrades are marked by ServiceUpgrade on the prefab and/or ServiceUpgradeData
		/// on the entity, and some game versions expose only one; vanilla's "Additional ..." entries are
		/// not BuildingExtensionPrefab. Only a building can be one.</remarks>
		public static bool IsBuildingExtension(PrefabCategory category, PrefabReading reading) =>
			category is PrefabCategory.Buildings or PrefabCategory.ServiceBuildings
			&& (reading.IsExtensionPrefab
				|| reading.HasBuildingExtensionData
				|| reading.HasServiceUpgradeData
				|| reading.HasServiceUpgrade);

		/// <summary>The DLC an asset needs: its prerequisite's, else the base game for a builtin, else none.</summary>
		public static DlcId DlcOf(PrefabReading reading) =>
			reading.RequiredDlc ?? (reading.IsBuiltin ? DlcId.BaseGame : DlcId.Invalid);
	}
}
