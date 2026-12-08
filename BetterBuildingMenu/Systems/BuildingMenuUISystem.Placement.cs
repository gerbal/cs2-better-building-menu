using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Services;
using BetterBuildingMenu.Utilities;
using Game.Input;
using Game.Prefabs;
using Game.Tools;

using System;

using Unity.Entities;

namespace BetterBuildingMenu.Systems
{
    internal partial class BuildingMenuUISystem : ExtendedUISystemBase
	{
		internal void TryActivatePrefabTool(int id)
		{
			var prefabBase = _indexer.Index.GetPrefab(id);
			_interactionBoundary.TryActivatePrefab(
				id,
				prefabBase is not null,
				_toolSystem.activePrefab == prefabBase,
				// The boundary calls this only when the prefab exists, which the lambda cannot see.
				() => ActivatePrefabTool(
					id,
					prefabBase ?? throw new InvalidOperationException($"Prefab {id} was armed without existing.")));
		}

		private void ActivatePrefabTool(int id, PrefabBase prefabBase)
		{
			// Cleared in finally: left set by a throw, OnPrefabChanged would take every later
			// prefab change for our own and never close the asset menu again.
			settingPrefab = true;

			try
			{
				// Before arming, so the game's first look at the armed asset already finds it in
				// the open menu and leaves the toolbar there.
				PinOpenMenu(id, prefabBase);
				// Likewise before arming, so the game's first SelectAsset already finds the marker
				// and keeps the ticked packs (ArmedPackPin).
				PinContentPacks(id, prefabBase);

				// As the toolbar's own click arms it, where the card has a toolbar home: the toolbar's
				// selection then names this card, and its Theme, Pack, Base game and Mods buttons judge
				// it as after a vanilla pick, rather than re-arming whatever they last held (cm-bxvx).
				if (!(_prefabSystem.TryGetEntity(prefabBase, out var entity) && _gameToolbarSelection.TrySelect(entity)))
				{
					_toolSystem.ActivatePrefabTool(prefabBase);
				}

				_ActivePrefabId.Value = _toolSystem.activePrefab == prefabBase ? id : 0;
			}
			finally
			{
				settingPrefab = false;
			}
		}

		private void OnPrefabChanged(PrefabBase prefab)
		{
			ReleaseMenuPinUnlessArmed(prefab);

			// A prefab we did not arm ourselves normally means the player picked something in
			// vanilla's own UI, and the polite answer is to get out of its way. The binding is
			// mirrored first: it is a fact about what the GAME has armed, not a record of who set it.
			var armedId = 0;

			if (prefab is null)
			{
				_ActivePrefabId.Value = 0;
			}
			else if (_prefabSystem.TryGetEntity(prefab, out var entity))
			{
				armedId = entity.Index;
				_ActivePrefabId.Value = armedId;
			}

			// Nor is one the game's Content toggles armed: that is not the player picking anything.
			// Nor one the toolbar armed in the menu BBM stands for, from its own Content row or its
			// unlock path: the toolbar keeps that menu, as vanilla's grid does.
			if (!settingPrefab
				&& !_contentToggleGuard.KeepsMenuOpen
				&& MenuRouting.ForeignArmLeavesMenu(_OwnsCurrentMenu.Value, _assetMenu.Menu, menu => IsArmedIn(armedId, menu)))
			{
				SetAssetMenuOpen(false);
			}
		}

		/// <summary>
		/// Once a Content toggle has run: puts the default tool back where it armed an asset and none
		/// was, or where the card BBM had armed should go, and puts the card back where the rail still
		/// shows it (cm-tzku).
		/// </summary>
		/// <remarks>Under settingPrefab, so the tool change reads as ours and the menu stays open.
		/// Right after the write (SettleToolbarContentToggle), and at the frame stage for a guard that
		/// never got there.</remarks>
		private void SettleContentToggle()
		{
			var armed = _toolSystem.activePrefab is { } prefab && _prefabSystem.TryGetEntity(prefab, out var entity)
				? entity
				: Entity.Null;
			var armedNow = armed.Index;

			// The setters leave the tool alone with the gamepad, as they decide it themselves.
			var toolLeftAlone = InputManager.instance?.activeControlScheme == InputManager.ControlScheme.Gamepad;
			// A card left armed that the toolbar names gets no SelectAsset, so nothing cuts the packs.
			var selectAssetFollows = !(toolLeftAlone && armedNow == _contentToggleGuard.Card && _gameToolbarSelection.Names(armed));

			switch (_contentToggleGuard.Settle(armedNow, id => KeepsCardAfterContentWrite(id, selectAssetFollows), toolLeftAlone))
			{
				case ContentToggleOutcome.Disarm:
					settingPrefab = true;

					try
					{
						_toolSystem.activeTool = _defaultToolSystem;
						// Or the toolbar keeps naming the setter's pick, and arms it at the next unlock
						// or when one of its own Content buttons is next pressed (cm-x256).
						_gameToolbarSelection.Forget();
						_ActivePrefabId.Value = 0;
					}
					finally
					{
						settingPrefab = false;
					}

					return;
				case ContentToggleOutcome.Rearm:
					var card = _contentToggleGuard.Card;

					if (_indexer.Index.GetPrefab(card) is { } cardPrefab)
					{
						// BBM's own arm: the menu and pack pins go on before the tool, as for a click.
						ActivatePrefabTool(card, cardPrefab);
					}

					return;
				case ContentToggleOutcome.Nothing when armedNow == 0:
					// The setters disarm by switching the tool, which raises no prefab event, so the
					// armed id would otherwise keep lighting a card while nothing is armed.
					_ActivePrefabId.Value = 0;
					return;
			}
		}

		/// <summary>Whether an asset is in that menu: filed there, or listed there by the game too.</summary>
		private bool IsArmedIn(int id, string menu) =>
			string.Equals(_indexer.Index.Get(id)?.UiMenuName, menu, StringComparison.OrdinalIgnoreCase)
			|| _indexer.Index.Menus.IsPlacedIn(id, menu);

		/// <summary>Keeps ActivePrefabId on what the game has armed, whoever armed it.</summary>
		/// <remarks>A swap inside the Zone tool raises no event at all (ZoneToolSystem.TrySetPrefab only
		/// sets its field, and the tool is unchanged), so a card the game's own Pack row swapped kept
		/// its light while another zone was armed.</remarks>
		private void MirrorArmedCard()
		{
			var armed = _toolSystem.activePrefab is { } prefab && _prefabSystem.TryGetEntity(prefab, out var entity)
				? entity.Index
				: 0;

			if (_ActivePrefabId.Value != armed)
			{
				_ActivePrefabId.Value = armed;
			}
		}

		/// <summary>Whether the card BBM had armed stays under the selection a Content write left.</summary>
		/// <remarks>The Content part of the selection is the one the rail announced with the write, so
		/// it is current here. The themes are not judged: see ContentHalfVisible.</remarks>
		private bool KeepsCardAfterContentWrite(int id, bool selectAssetFollows) =>
			_indexer.Index.Get(id) is { } entry
			&& ContentToggleGuard.KeepsCard(
				BuildingCatalogAdapter.ContentHalfVisible(entry, _toolbarSelection, _assetMenu.Query.DlcIds),
				entry.VanillaFacts,
				_toolbarSelection,
				// The packs the game's selection can hold, as its m_AssetPackQuery reads them.
				_assetPackDirectory is { } packs ? packs.ContainsKey : null,
				selectAssetFollows);

		private void OnToolChanged(ToolBaseSystem tool)
		{
			// Escape, a right-click cancel, another tool: whatever disarms the pinned asset.
			ReleaseMenuPinUnlessArmed(_toolSystem.activePrefab);

			// A Content toggle's setters change the tool too: the default one where they find
			// nothing to arm, or whatever the category holds. None of that is the player's.
			if (_contentToggleGuard.KeepsMenuOpen)
			{
				return;
			}

			if (tool.toolID is "RoadBuilderTool" or "MoveItTool" or "Terrain Tool")
			{
				// Another tool brings its own UI and wants the screen. Ours goes.
				SetAssetMenuOpen(false);
				return;
			}

			// The Zone tool is deliberately not one of those. Picking a zone arms it, so vacating
			// here would close the Zones menu the instant it was used, and the still-selected
			// vanilla Zones menu would draw its own grid into the space.
			if (tool.toolID is "Zone Tool")
			{
				return;
			}

			if (settingPrefab || tool != _defaultToolSystem)
			{
				return;
			}

			// The tool went back to default: Escape, a right-click cancel, or a finished placement,
			// and this handler cannot tell them apart. Deliberately NOT CloseAssetMenu and deliberately
			// not touching the selection, or the game's Escape chain opens the pause menu instead.
			SetAssetMenuOpen(false);
		}
	}
}
