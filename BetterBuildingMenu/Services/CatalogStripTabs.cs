using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Domain.Enums;
using BetterBuildingMenu.Utilities;

using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterBuildingMenu.Services
{
	/// <summary>The tabs the strip draws where the game gives a menu none of its own: a zone
	/// family's density tiers, and the icon each tab shows.</summary>
	public static class CatalogStripTabs
	{
		/// <summary>
		/// Every category whose density tiers should be drawn in its place.
		/// </summary>
		/// <remarks>
		/// Sub-tabs stand in for a category only when they PARTITION it, so a category
		/// with fewer than two tiers, or holding any untiered entry, keeps a plain tab
		/// rather than a tab row that hides part of its own category.
		/// </remarks>
		/// <param name="translate">Dictionary lookup for the tab labels; the game's own when null.</param>
		/// <param name="countedOver">The narrower set the tabs are counted over; the entries themselves when null.</param>
		public static IReadOnlyList<MenuCategoryTabs> BuildDensityTabs(
			IEnumerable<BuildingCatalogEntry> entries,
			string uiMenu,
			Func<string, string?>? translate = null,
			IEnumerable<BuildingCatalogEntry>? countedOver = null)
		{
			translate ??= LocaleHelper.TryTranslate;

			// The tiers come from entries and their counts from countedOver where one is given:
			// the menu before the search and ranges, and after them, so typing cannot take a
			// tier's tab away (cm-1v2t).
			var counts = countedOver?
				.GroupBy(entry => (Category: NetworkMenuExtension.EffectiveCategory(entry, uiMenu) ?? string.Empty, entry.ZoneType))
				.ToDictionary(group => group.Key, group => group.Count());

			return (entries ?? Array.Empty<BuildingCatalogEntry>())
				.GroupBy(entry => NetworkMenuExtension.EffectiveCategory(entry, uiMenu) ?? string.Empty)
				.Where(category => category.Key.Length > 0
					&& category.All(entry => entry.ZoneType != ZoneTypeFilter.Any)
					&& category.Select(entry => entry.ZoneType).Distinct().Count() > 1)
				.OrderBy(category => category.Key, StringComparer.Ordinal)
				.Select(category => new MenuCategoryTabs(
					category.Key,
					category
						.GroupBy(entry => entry.ZoneType)
						.OrderBy(tier => Array.IndexOf(BuildingCatalogGrouping.DensityOrder, tier.Key))
						// The id is the language-independent key the query engine matches on;
						// only the label is translated.
						.Select(tier => new MenuBranchCount(
							StripAxes.DensityTab.Format(
								category.Key,
								BuildingCatalogLabels.DensityTierKey(tier.Key)),
							counts is null
								? tier.Count()
								: counts.TryGetValue((category.Key, tier.Key), out var counted) ? counted : 0,
						// Vanilla's own zoning icon for this family AND tier, falling
						// back to the category's icon in the strip when the game ships
						// none rather than deriving a mark it never authored.
							ZoneDensityIcons.For(category.Key, tier.Key),
							BuildingCatalogLabels.DensityTier(tier.Key, translate)))
						.ToArray()))
				.ToArray();
		}

		/// <summary>
		/// The glyph every school-level tab is built on.
		/// </summary>
		/// <remarks>
		/// A school's level is the attainment it grants, so one mortarboard carries every
		/// level with the rank drawn over it as a roman numeral: the row says what kind of
		/// thing a tab is before it says how much, and four glyphs read as four subjects.
		/// </remarks>
		internal const string SchoolTierIcon = "Media/Game/Icons/Education.svg";

		/// <summary>
		/// The glyph a tab draws.
		/// </summary>
		/// <remarks>
		/// An AUTHORED icon first where the axis has one, since that is the art the player
		/// already associates with the unlock; otherwise a representative asset's thumbnail,
		/// picked by menu priority then name so the glyph survives a re-sort.
		/// </remarks>
		/// <param name="allowCategoryGlyph">
		/// False when a sibling tab already draws this category's glyph, which drops this
		/// tab to the representative asset instead. Only the caller can tell: whether a
		/// glyph repeats is a fact about the row, not about one group.
		/// </param>
		internal static string TabIcon(IEnumerable<BuildingCatalogEntry> group, bool authored, bool allowCategoryGlyph = true)
		{
			var entries = group.ToArray();

			if (authored)
			{
				// The branch's authored icon, unless the indexer filled it with the
				// asset's own render for a node the tree gives none. That is a
				// photograph in a row of glyphs, so it counts as no icon.
				var icon = entries
					.Select(entry => entry.DevTreeBranchIcon)
					.FirstOrDefault(value => value is { Length: > 0 } && !IsPhotograph(value));

				if (icon is { Length: > 0 })
				{
					return icon;
				}
			}

			var ordered = entries
				.OrderBy(entry => entry.UiCategoryPriority)
				.ThenBy(entry => entry.UiCategoryTab)
				.ThenBy(entry => entry.Name, StringComparer.Ordinal)
				.ToArray();

			// The fallback thumbnail keeps a photograph out of a row of flat glyphs,
			// but the glyph belongs to the CATEGORY, so CatalogView.Disambiguate turns
			// it off for the tabs whose glyph repeats: legible beats tidy.
			if (authored && allowCategoryGlyph)
			{
				var glyph = ordered
					.Select(entry => entry.FallbackThumbnail)
					.FirstOrDefault(value => value is { Length: > 0 });

				if (glyph is { Length: > 0 })
				{
					return glyph;
				}
			}

			return ordered
				.Select(entry => !string.IsNullOrEmpty(entry.Thumbnail) ? entry.Thumbnail : entry.FallbackThumbnail)
				.FirstOrDefault(value => !string.IsNullOrEmpty(value)) ?? string.Empty;
		}

		/// <summary>A rendered asset picture, as opposed to an authored glyph.</summary>
		internal static bool IsPhotograph(string icon) =>
			icon.StartsWith("thumbnail://", StringComparison.OrdinalIgnoreCase);
	}
}
