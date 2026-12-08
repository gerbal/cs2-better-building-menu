using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterBuildingMenu.Systems
{
    internal partial class BuildingMenuUISystem : ExtendedUISystemBase
	{
		/// <summary>
		/// Picks one of the scoped menu's category tabs, or all of them.
		/// </summary>
		/// <remarks>
		/// The empty string is "every category in this menu", the state a menu opens in.
		/// Vanilla has no such tab, but the asset menu can show a whole menu at once.
		/// </remarks>
		private void SetAssetMenuCategory(string category) => Apply(_assetMenu.SelectCategory(category));

		/// <summary>
		/// Narrows the menu to one branch of its service's development tree.
		/// </summary>
		/// <remarks>
		/// The strip's fallback axis. Single-select, like the category and
		/// progression tabs beside it — the strip asks one question per segment.
		/// </remarks>
		private void SetAssetMenuStripTab(string tab) => Apply(_assetMenu.SelectStripTab(tab));

		/// <summary>Narrows the education menu to one school tier.</summary>
		private void SetAssetMenuSchoolTier(int tier) => Apply(_assetMenu.SelectSchoolTier(tier));

		/// <summary>
		/// Drops the vanilla-menu scope and shows the whole catalog.
		/// </summary>
		/// <remarks>
		/// The bottom-bar icons are shortcuts to a preconfigured view, not a box the player is
		/// locked inside. The facets deliberately survive: this clears the scope, not the
		/// narrowing chosen within it, so one × does one job.
		/// </remarks>
		private void ClearAssetMenuScope() => Apply(_assetMenu.ClearMenuScope(), navigation: true);

		/// <summary>The scope bindings, from the one state that owns them.</summary>
		private void PublishScope()
		{
			_AssetMenuCategoriesBinding.Value = _indexer.Index.GetMenuCategories(
				string.IsNullOrEmpty(_assetMenu.Menu) ? null : _assetMenu.Menu).ToArray();
			_AssetMenuBinding.Value = _assetMenu.Menu;
			_AssetMenuCategoryBinding.Value = _assetMenu.Category;
			_AssetMenuSchoolTierBinding.Value = _assetMenu.SchoolTier;
			_AssetMenuStripTabBinding.Value = _assetMenu.Query.StripTabs?.ToArray() ?? Array.Empty<string>();
			_CurrentSearch.Value = _assetMenu.SearchText;
		}

		/// <summary>
		/// One trigger's effect: the transition, the bindings that mirror it, the
		/// refresh. A transition that changed nothing (reference-equal) costs
		/// nothing.
		/// </summary>
		private void Apply(AssetMenuState next, bool navigation = false)
		{
			if (ReferenceEquals(next, _assetMenu))
			{
				return;
			}

			_assetMenu = next;
			PublishScope();

			if (navigation)
			{
				RefreshAssetMenuNavigation();
			}

			RefreshBuildingCatalog();
		}

		/// <summary>
		/// Widens a search that found nothing here to the whole catalog.
		/// </summary>
		private void SearchEverything() => ClearAssetMenuScope();

		private void SetBuildingCatalogSortColumn(string column) => Apply(_assetMenu.SetSortColumn(column));

		/// <summary>
		/// Chooses the heading dimension, which is also the query's primary key.
		/// </summary>
		/// <remarks>
		/// The window shrinks back to the base chunk because grouping reorders the whole result.
		/// Returns early when nothing changed: the UI derives this value from the menu, so it
		/// re-sends it on every menu open.
		/// </remarks>
		private void SetBuildingCatalogGroupBy(string groupBy) => Apply(_assetMenu.SetGroupBy(groupBy));

		private void SetBuildingCatalogThenBy(string thenBy) => Apply(_assetMenu.SetThenBy(thenBy));

		/// <remarks>Same idempotence guard as the group-by above.</remarks>
		private void SetBuildingCatalogSortDescending(bool descending) => Apply(_assetMenu.SetDescending(descending));

		/// <summary>
		/// Grows the window to the limit the UI asked for, by one step at most, keeping the
		/// offset at zero. A repeated request changes nothing; see LoadMoreTo.
		/// </summary>
		/// <remarks>
		/// The window is owned here rather than accumulated on the client, because placing a
		/// building unmounts the asset menu. A bigger Limit over the same predicates returns a longer
		/// prefix of the same order, so the rows on screen keep their identity.
		/// </remarks>
		private void LoadMoreBuildingCatalog(int requestedLimit) => Apply(_assetMenu.LoadMoreTo(requestedLimit));

		private void ToggleAssetMenuFacet(string facetId, string optionId) => Apply(_assetMenu.ToggleFacet(facetId, optionId));

		/// <summary>
		/// Puts a menu back the way it opens.
		/// </summary>
		/// <remarks>
		/// Clear drops only the facets; a menu also accumulates a strip tab, a school level, a
		/// search and a sort, and this is the one gesture back to a known state. Grouping and
		/// view mode are UI-side choices, so the pane clears its own alongside this.
		/// </remarks>
		private void ResetAssetMenu() => Apply(_assetMenu.ResetMenu());

		private void ClearAssetMenuFilters() => Apply(_assetMenu.ClearFilters());

		private void SetBuildingCatalogMetricRange(string metricId, string minText, string maxText) =>
			Apply(_assetMenu.SetMetricRange(metricId, minText, maxText));

		private void ClearBuildingCatalogMetricRanges() => Apply(_assetMenu.ClearMetricRanges());

		private void SearchChanged(string text)
		{
			var next = _assetMenu.Search(text);

			if (ReferenceEquals(next, _assetMenu))
			{
				return;
			}

			_assetMenu = next;
			_CurrentSearch.Value = _assetMenu.SearchText;
			_CurrentSearch.ForceUpdate();
			TriggerSearch();
		}

		/// <summary>Asks for a refresh once typing settles, on the main thread.</summary>
		/// <remarks>
		/// Debounced rather than immediate: the search predicate runs inside the
		/// catalog refresh, so one refresh per keystroke would re-run the whole
		/// query on every character.
		/// </remarks>
		internal void TriggerSearch()
		{
			_IsSearchLoading.Value = true;
			_searchDebounce.Schedule(SearchClock.Elapsed);
		}

		/// <summary>
		/// Takes the game's own toolbar filter row and applies it to the catalog.
		/// </summary>
		/// <remarks>
		/// The rule is <see cref="VanillaToolbarFilter"/>, transcribed from ToolbarUISystem and
		/// tested against it. All this does is deliver the selection and ask for a redraw.
		/// </remarks>
		private void SetVanillaToolbarSelection(string themes, string packs, bool vanillaSelected, bool modsSelected) =>
			SetVanillaToolbarSelection(new VanillaToolbarSelection(
				ParseEntityIndices(themes),
				ParseEntityIndices(packs),
				vanillaSelected,
				modsSelected));

		/// <remarks>
		/// The same selection twice is dropped: the rail announces each Content write's selection
		/// before the game applies it (GuardToolbarContentToggle), and the watcher forwards the same
		/// one once the game's bindings reach the UI.
		/// </remarks>
		private void SetVanillaToolbarSelection(VanillaToolbarSelection selection)
		{
			if (selection.SameAs(_toolbarSelection))
			{
				return;
			}

			_toolbarSelection = selection;
			_toolbarSelectionVersion++;

			RefreshBuildingCatalog();
		}

		/// <summary>
		/// Just before a Content write from the rail: takes the selection it will leave, remembers
		/// the card BBM had armed, and lifts the pack pin off it.
		/// </summary>
		/// <remarks>
		/// The watcher forwards the game's selection only once its bindings reach the UI, a frame or
		/// more after the write, so the selection is taken from the rail instead, and is current when
		/// SettleToolbarContentToggle judges the card right after the write. The pin comes off for the
		/// write itself: the setters judge the binding's asset by its buffer, and Apply recounts the
		/// category's base-game assets (GetAssetSourcesInCategory) with whatever is marked. Themes are
		/// not Content, so they carry over.
		/// </remarks>
		private void GuardToolbarContentToggle(string packs, bool vanillaSelected, bool modsSelected)
		{
			_contentToggleGuard.Arm(_toolSystem.activePrefab is not null, ArmedPackPinCardId());
			// Before the selection, whose catalog refresh can throw: the marker must be off for the write.
			ReleasePackPin();
			SetVanillaToolbarSelection(new VanillaToolbarSelection(
				_toolbarSelection.SelectedThemes,
				ParseEntityIndices(packs),
				vanillaSelected,
				modsSelected));
		}

		/// <summary>
		/// Right after the rail's Content write, in the same handler: disarms what it armed where
		/// nothing was, puts back the card BBM had armed where it still shows, and pins the card.
		/// </summary>
		/// <remarks>
		/// Here rather than at our next frame stage, because the game's next SelectAsset can run
		/// before that: with the gamepad the write leaves the card armed (updateTool is false), and
		/// where the toolbar names another asset its SelectAsset would drop the packs from an
		/// unmarked card. The frame stage still settles a guard this never reached.
		/// </remarks>
		private void SettleToolbarContentToggle()
		{
			SettleContentToggle();
			ReconcilePackPin();
		}

		/// <summary>
		/// Takes the packs the game's own Pack row lists now and which toggles it draws, and redraws
		/// the rail if either moved.
		/// </summary>
		/// <remarks>
		/// Only the rail's Content options read it (see AssetPackReach), so it neither bumps
		/// _toolbarSelectionVersion nor joins the SnapshotKey: no projection depends on it. Scheduled
		/// on the debounce directly rather than through TriggerSearch, which would show the loading
		/// flag for what is not a search. The watcher sends the row before the selection, so when a
		/// vanilla category click changes both, the selection's immediate refresh already reads the
		/// new row; the debounced one that follows repeats it, which is one page and facet pass.
		/// </remarks>
		private void SetToolbarPackRow(string joined, bool categoryHasVanilla, bool categoryHasMods)
		{
			var row = ParseEntityIndices(joined);

			if (new HashSet<int>(row).SetEquals(_toolbarPackRow)
				&& categoryHasVanilla == _toolbarCategoryHasVanilla
				&& categoryHasMods == _toolbarCategoryHasMods)
			{
				return;
			}

			_toolbarPackRow = row;
			_toolbarCategoryHasVanilla = categoryHasVanilla;
			_toolbarCategoryHasMods = categoryHasMods;

			// Only an open menu is redrawn. The watcher forwards the row from every vanilla
			// category click, BBM closed or not, and a closed menu reads the stored row when it
			// next opens (SetAssetMenuOpen refreshes it), so refreshing now would only rebuild a
			// page nobody sees.
			if (_assetMenuOpen)
			{
				_searchDebounce.Schedule(SearchClock.Elapsed);
			}
		}

		/// <summary>
		/// "11,22" to [11, 22]. Empty and malformed both mean "nothing selected".
		/// </summary>
		/// <remarks>
		/// Silently skipping a value that will not parse is deliberate: the
		/// alternative is throwing inside a UI trigger, and a filter that cannot
		/// read one entity index should narrow the menu rather than break it.
		/// </remarks>
		private static int[] ParseEntityIndices(string? joined)
		{
			if (joined?.Trim() is not { Length: > 0 })
			{
				return Array.Empty<int>();
			}

			var parts = joined.Split(',');
			var indices = new List<int>(parts.Length);

			foreach (var part in parts)
			{
				if (int.TryParse(part, out var index))
				{
					indices.Add(index);
				}
			}

			return indices.ToArray();
		}
	}
}
