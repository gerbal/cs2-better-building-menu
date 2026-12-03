using Colossal.Entities;
using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Utilities;
using System;
using System.Collections.Generic;

using Unity.Entities;

namespace BetterBuildingMenu.Systems
{
    internal partial class BuildingMenuUISystem : ExtendedUISystemBase
	{
		/// <summary>
		/// Drops the "newly unlocked" marks under a menu the asset menu has taken over, and
		/// returns the assets that had one, for <see cref="UnlockMarks"/>.
		/// </summary>
		/// <remarks>
		/// ToolbarUISystem drops <see cref="Game.Prefabs.UIHighlight"/> as the player's asset-category
		/// selection moves off a category; the asset menu replaces the grid instead of selecting
		/// categories in it, and showing a menu whole means all of them have been seen.
		/// </remarks>
		private List<(int Id, string Category)> ClearVanillaMenuHighlights(string menuName)
		{
			var unlocked = new List<(int Id, string Category)>();

			try
			{
				if (!_indexer.Index.Menus.TryGetMenuEntity(menuName, out var menuEntity)
					|| !EntityManager.TryGetBuffer<Game.Prefabs.UIGroupElement>(menuEntity, true, out var categories))
				{
					return unlocked;
				}

				var cleared = 0;

				for (var c = 0; c < categories.Length; c++)
				{
					cleared += UnmarkGroup(categories[c].m_Prefab, 0, unlocked);
				}

				cleared += Unmark(menuEntity);

				if (cleared > 0)
				{
					RefreshVanillaToolbarBindings();
					Mod.Log.Debug($"[UNLOCK-PIP] cleared {cleared} highlight(s) under '{menuName}', {unlocked.Count} asset(s) marked new");
				}
			}
			catch (Exception ex)
			{
				// A pip that outstays its welcome is not worth failing a menu
				// open over.
				Mod.Log.Warn(ex, $"[UNLOCK-PIP] could not clear highlights under '{menuName}'");
			}

			return unlocked;
		}

		/// <summary>Unmarks a category and everything in it, down through any categories Extra Lib
		/// nests inside it, collecting each indexed asset that had a mark.</summary>
		private int UnmarkGroup(Entity group, int depth, List<(int Id, string Category)> unlocked)
		{
			var cleared = 0;

			if (depth <= Domain.NestedCategories.MaxDepth
				&& EntityManager.TryGetBuffer<Game.Prefabs.UIGroupElement>(group, true, out var members))
			{
				for (var m = 0; m < members.Length; m++)
				{
					var member = members[m].m_Prefab;

					if (EntityManager.HasBuffer<Game.Prefabs.UIGroupElement>(member))
					{
						cleared += UnmarkGroup(member, depth + 1, unlocked);
					}
					else if (Unmark(member) > 0)
					{
						cleared++;

						// Only what the asset menu lists can carry its mark; the category is the
						// tab the strip pips, which is the one the index files the asset under.
						if (_indexer.Index.Get(member.Index) is { } entry)
						{
							unlocked.Add((member.Index, entry.UiCategoryName ?? string.Empty));
						}
					}
				}
			}

			return cleared + Unmark(group);
		}

		/// <summary>
		/// Tells the marks which menu the asset menu now shows, adds what was just unlocked under
		/// it, and republishes them when they changed.
		/// </summary>
		private void ShowUnlockMarks(string? menu, IEnumerable<(int Id, string Category)>? unlocked = null)
		{
			_unlockMarks.Show(menu);

			if (menu is not null && unlocked is not null)
			{
				_unlockMarks.Add(menu, unlocked);
			}

			if (_unlockMarks.Version == _publishedUnlockMarks)
			{
				return;
			}

			_publishedUnlockMarks = _unlockMarks.Version;
			_AssetMenuNewUnlocks.Value = _unlockMarks.Ids();
			_AssetMenuNewUnlockCategories.Value = _unlockMarks.ShownCategories();
			PublishUnlockTabs();
		}

		/// <summary>
		/// Publishes the shown menu's school-level and branch tabs that hold a marked asset.
		/// </summary>
		/// <remarks>
		/// Which tab holds an asset is the view's to say: the strip's tabs, and the branch an
		/// entry strips under, are decided per refresh, so the marks alone cannot name them. The
		/// last refresh's view answers when the marks change between refreshes, as they do for an
		/// unlock collected while the menu is open; every refresh answers again with its own.
		/// </remarks>
		private void PublishUnlockTabs()
		{
			_AssetMenuNewUnlockTabs.Value = _unlockMarks.ShownMenu is not null && _unlockTabsView is { } view
				? view.TabsHolding(_unlockMarks.Ids())
				: Array.Empty<string>();
		}

		/// <summary>
		/// Collects what was unlocked under the shown menu since it opened, once the game has
		/// highlighted it. See <see cref="UnlockHighlightWatch"/>.
		/// </summary>
		private void CollectUnlocksWhileShown()
		{
			if (_unlockHighlightWatch.ShouldCollect(_unlockMarks.ShownMenu is not null, _indexer.Generation)
				&& _unlockMarks.ShownMenu is { } menu)
			{
				ShowUnlockMarks(menu, ClearVanillaMenuHighlights(menu));
			}
		}

		/// <summary>Removes one highlight, reporting whether there was one.</summary>
		private int Unmark(Entity entity)
		{
			if (entity == Entity.Null || !EntityManager.HasComponent<Game.Prefabs.UIHighlight>(entity))
			{
				return 0;
			}

			EntityManager.RemoveComponent<Game.Prefabs.UIHighlight>(entity);

			return 1;
		}

		/// <summary>
		/// Makes the toolbar redraw after we have removed a highlight.
		/// </summary>
		/// <remarks>
		/// ToolbarUISystem re-binds only on a fresh unlock, so a highlight we drop would sit
		/// on screen; vanilla's UpdateHighlights calls these two private bindings directly.
		/// Cached, and failure is swallowed by the caller: this is cosmetic.
		/// </remarks>
		private void RefreshVanillaToolbarBindings()
		{
			_toolbarGroupsBinding ??= ToolbarField<Colossal.UI.Binding.RawValueBinding>("m_ToolbarGroupsBinding");
			_assetCategoriesBinding ??= ToolbarField<Colossal.UI.Binding.RawMapBinding<Entity>>("m_AssetMenuCategoriesBinding");

			_toolbarGroupsBinding?.Update();
			_assetCategoriesBinding?.UpdateAll();
		}

		/// <summary>A private ToolbarUISystem field, or null once a game update has renamed or retyped it.</summary>
		/// <remarks>Warned about once per field, so the log says why a cleared pip still shows.</remarks>
		private T? ToolbarField<T>(string name) where T : class
		{
			var value = typeof(Game.UI.InGame.ToolbarUISystem)
				.GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
				?.GetValue(_toolbarUISystem) as T;

			if (value is null && _toolbarFieldWarnings.IsFirst(name))
			{
				Mod.Log.Warn($"[UNLOCK-PIP] ToolbarUISystem.{name} is missing or not a {typeof(T).Name}; a cleared highlight stays drawn until the toolbar next redraws");
			}

			return value;
		}

		private Colossal.UI.Binding.RawValueBinding? _toolbarGroupsBinding;
		private Colossal.UI.Binding.RawMapBinding<Entity>? _assetCategoriesBinding;
		private readonly LogOnce _toolbarFieldWarnings = new();
		private readonly UnlockMarks _unlockMarks = new();
		private readonly UnlockHighlightWatch _unlockHighlightWatch = new();
		private Services.CatalogView? _unlockTabsView;
		private int _publishedUnlockMarks;
	}
}
