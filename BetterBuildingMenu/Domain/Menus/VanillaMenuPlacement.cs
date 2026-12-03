using System;
using System.Collections.Generic;
using System.Linq;

using Unity.Entities;

namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// Where the vanilla build menu puts one asset.
	/// </summary>
	/// <remarks>
	/// The game's own answer to "can the player reach this, and where", read off the
	/// UIGroupElement tree. <see cref="Menu"/> and <see cref="Category"/> are prefab
	/// names, the strings <c>PrefabIndex.UiMenuName</c> and <c>UiCategoryName</c> carry.
	/// <see cref="CategoryPriority"/> is the category's <c>UIObjectData.m_Priority</c>, the number
	/// the strip ranks its tab by, so an asset a mod moved here can rank with the tab's own assets
	/// rather than with the group it came from.
	/// <para>The game lists some assets in more than one menu: Park Adventures' fences are under
	/// Landscaping and Parks alike, the Park District under Areas and Parks. The placement the walk
	/// read last is this one, the one the index files the asset under; the others are
	/// <see cref="Elsewhere"/>, so each of those menus still lists it.</para>
	/// </remarks>
	public readonly record struct VanillaMenuPlacement(
		Entity Entity,
		string Menu,
		string Category,
		int CategoryPriority,
		IReadOnlyList<VanillaMenuPlacement>? Elsewhere = null)
	{
		/// <summary>This placement, then every other menu tab that lists the asset.</summary>
		/// <remarks>Each one without its own <see cref="Elsewhere"/>.</remarks>
		public IEnumerable<VanillaMenuPlacement> Everywhere()
		{
			yield return this with { Elsewhere = null };

			if (Elsewhere is null)
			{
				yield break;
			}

			foreach (var other in Elsewhere)
			{
				yield return other;
			}
		}

		/// <summary>One asset the walk met twice: the later placement, with the earlier ones beside it.</summary>
		/// <remarks>Each menu tab once, so a tab that lists an asset twice is not two placements.</remarks>
		public static VanillaMenuPlacement Merge(VanillaMenuPlacement earlier, VanillaMenuPlacement later)
		{
			var primary = later with { Elsewhere = null };
			var seen = new HashSet<(string, string)>(new[] { Key(primary) });
			var elsewhere = earlier.Everywhere()
				.Concat(later.Elsewhere ?? Array.Empty<VanillaMenuPlacement>())
				.Where(placement => seen.Add(Key(placement)))
				.ToArray();

			return elsewhere.Length == 0 ? primary : primary with { Elsewhere = elsewhere };
		}

		private static (string, string) Key(VanillaMenuPlacement placement) =>
			(placement.Menu?.Trim() ?? string.Empty, placement.Category?.Trim() ?? string.Empty);
	}
}
