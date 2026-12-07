using System;
using System.Collections.Generic;

namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// Keeps the game's toolbar on the open menu while an asset that menu lists from another
	/// menu is armed (cm-54m3).
	/// </summary>
	/// <remarks>
	/// <para>Every frame an asset is armed, the game's ToolbarUISystem.OnUpdate calls SelectAsset,
	/// which moves the toolbar to the asset's own menu and category unless the selected category
	/// is the asset's group (UIObjectData.m_Group) or one of its additional groups
	/// (UIAdditionalGroupElement): IsMatchingAssetCategory, decompiled from 1.7.0. Roads gathers
	/// networks the game files elsewhere, so arming a transit lane from Roads moved the toolbar,
	/// and the asset menu with it, to Transportation, and a Park Adventures park path to Parks &amp;
	/// Recreation.</para>
	/// <para>While such an asset is armed, the open menu's categories are made its additional
	/// groups, so whichever of them the toolbar has selected matches and nothing moves: the
	/// toolbar, its highlight and its Theme and Pack rows stay on the menu the player is in.
	/// Taken back when the asset is no longer armed. Only the asset side of the link is written:
	/// a category lists its assets from its own UIGroupElement buffer, which is left alone, so no
	/// vanilla menu shows anything new.</para>
	/// </remarks>
	public static class ArmedMenuPin
	{
		/// <summary>Whether arming this asset needs the pin.</summary>
		/// <param name="panelOpen">Whether the asset menu is on screen, where the click came from.</param>
		/// <param name="openMenu">The menu the asset menu shows; blank for Search everything, which
		/// shows every menu with none open.</param>
		/// <param name="openIsHome">Whether the open menu is the one the toolbar moves to for this
		/// asset: its UIObjectData.m_Group's UIAssetCategoryData.m_Menu, compared as entities. Not the
		/// catalog's menu name, which for an asset listed in two menus is whichever the walk read last.</param>
		/// <param name="listedInOpenMenu">Whether the open menu lists it: placed there, or
		/// gathered into Roads.</param>
		public static bool Applies(bool panelOpen, string? openMenu, bool openIsHome, bool listedInOpenMenu) =>
			panelOpen
			&& listedInOpenMenu
			&& !openIsHome
			&& !string.IsNullOrWhiteSpace(openMenu);

		/// <summary>
		/// The open menu's categories to make the asset's additional groups: each once, leaving
		/// out any it already answers to.
		/// </summary>
		/// <remarks>Its own group and the game's additional groups already match, and adding one
		/// again would leave a copy releasing could not tell from the game's.</remarks>
		public static IReadOnlyList<T> GroupsToAdd<T>(IEnumerable<T> menuCategories, T ownGroup, IEnumerable<T> existing)
			where T : IEquatable<T>
		{
			var skip = new HashSet<T>(existing) { ownGroup };
			var add = new List<T>();

			foreach (var category in menuCategories)
			{
				if (skip.Add(category))
				{
					add.Add(category);
				}
			}

			return add;
		}

		/// <summary>
		/// Where in the asset's additional groups the pin's own entries sit, highest index first,
		/// so they can be removed in that order without moving the rest.
		/// </summary>
		/// <remarks>The pin appends, so of two copies of a group the later is its own.</remarks>
		public static IReadOnlyList<int> IndicesToRelease<T>(IReadOnlyList<T> current, IEnumerable<T> added)
			where T : IEquatable<T>
		{
			var pending = new List<T>(added);
			var indices = new List<int>();

			for (var i = current.Count - 1; i >= 0 && pending.Count > 0; i--)
			{
				var at = pending.FindIndex(group => group.Equals(current[i]));

				if (at >= 0)
				{
					pending.RemoveAt(at);
					indices.Add(i);
				}
			}

			return indices;
		}
	}
}
