using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Services;
using Colossal.Entities;
using Game.Prefabs;

using System.Collections.Generic;

using Unity.Entities;

namespace BetterBuildingMenu.Systems
{
	/// <summary>Writes <see cref="ArmedMenuPin"/> into the game's prefab data.</summary>
	internal partial class BuildingMenuUISystem
	{
		// The asset the pin holds, and the additional groups it gave it; Null when none.
		private Entity _pinnedPrefab = Entity.Null;
		private readonly List<Entity> _pinnedGroups = new();

		/// <summary>
		/// Before arming an asset: if the open menu lists it from another menu, makes the open
		/// menu's categories its additional groups, so the game's toolbar stays on that menu.
		/// </summary>
		private void PinOpenMenu(int id, PrefabBase prefab)
		{
			ReleaseMenuPin();

			var index = _indexer.Index;
			var entry = index.Get(id);
			var menu = _assetMenu.Menu;

			if (entry is null
				|| !index.Menus.TryGetMenuEntity(menu, out var menuEntity)
				|| !_prefabSystem.TryGetEntity(prefab, out var prefabEntity)
				|| !EntityManager.TryGetComponent<UIObjectData>(prefabEntity, out var uiObject))
			{
				return;
			}

			// Home as the toolbar works it out (SelectAsset): the menu of the asset's own group.
			var openIsHome = EntityManager.TryGetComponent<UIAssetCategoryData>(uiObject.m_Group, out var home)
				&& home.m_Menu == menuEntity;

			if (!ArmedMenuPin.Applies(_assetMenuOpen, menu, openIsHome, BuildingCatalogAdapter.ListsInMenu(index, entry, menu))
				|| !EntityManager.TryGetBuffer<UIGroupElement>(menuEntity, true, out var members))
			{
				return;
			}

			// Copied out: AddBuffer below is a structural change, which invalidates any buffer held.
			var categories = new List<Entity>(members.Length);

			foreach (var member in members)
			{
				if (EntityManager.HasComponent<UIAssetCategoryData>(member.m_Prefab))
				{
					categories.Add(member.m_Prefab);
				}
			}

			var existing = new List<Entity>();

			if (EntityManager.TryGetBuffer<UIAdditionalGroupElement>(prefabEntity, true, out var current))
			{
				foreach (var group in current)
				{
					existing.Add(group.m_Group);
				}
			}

			var add = ArmedMenuPin.GroupsToAdd(categories, uiObject.m_Group, existing);

			if (add.Count == 0)
			{
				return;
			}

			// Most networks carry no UIAdditionalGroups, so no buffer. Added once and left in
			// place when the pin is released: an empty buffer matches nothing.
			if (!EntityManager.HasBuffer<UIAdditionalGroupElement>(prefabEntity))
			{
				EntityManager.AddBuffer<UIAdditionalGroupElement>(prefabEntity);
			}

			var groups = EntityManager.GetBuffer<UIAdditionalGroupElement>(prefabEntity);

			foreach (var category in add)
			{
				groups.Add(new UIAdditionalGroupElement(category, uiObject.m_Priority));
			}

			_pinnedPrefab = prefabEntity;
			_pinnedGroups.AddRange(add);
		}

		/// <summary>Takes the pin back once the asset it holds is no longer the armed one.</summary>
		private void ReleaseMenuPinUnlessArmed(PrefabBase? armed)
		{
			if (_pinnedPrefab == Entity.Null
				|| (armed is not null && _prefabSystem.TryGetEntity(armed, out var entity) && entity == _pinnedPrefab))
			{
				return;
			}

			ReleaseMenuPin();
		}

		/// <summary>Removes the additional groups the pin added, and only those.</summary>
		private void ReleaseMenuPin()
		{
			if (_pinnedPrefab == Entity.Null)
			{
				return;
			}

			if (EntityManager.Exists(_pinnedPrefab)
				&& EntityManager.TryGetBuffer<UIAdditionalGroupElement>(_pinnedPrefab, false, out var groups))
			{
				var current = new List<Entity>(groups.Length);

				foreach (var group in groups)
				{
					current.Add(group.m_Group);
				}

				foreach (var at in ArmedMenuPin.IndicesToRelease(current, _pinnedGroups))
				{
					groups.RemoveAt(at);
				}
			}

			_pinnedPrefab = Entity.Null;
			_pinnedGroups.Clear();
		}
	}
}
