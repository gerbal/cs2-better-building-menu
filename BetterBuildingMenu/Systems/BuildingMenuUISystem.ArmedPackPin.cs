using BetterBuildingMenu.Domain;

using Colossal.Entities;
using Colossal.Serialization.Entities;

using Game;
using Game.Prefabs;

using System.Collections.Generic;

using Unity.Entities;

namespace BetterBuildingMenu.Systems
{
	/// <summary>Writes <see cref="ArmedPackPin"/> into the game's prefab data.</summary>
	/// <remarks>
	/// One invariant: the card BBM armed carries the marker exactly while it is still armed and
	/// <see cref="ArmedPackPin.Applies"/> holds for the current selection. Set before arming, so the
	/// game's first SelectAsset already finds it; reconciled every frame, because the selection can
	/// move while the card stays armed (a Content write can re-arm the same card), and a marker left
	/// where it no longer applies makes the game's rule refuse a card it would keep.
	/// </remarks>
	internal partial class BuildingMenuUISystem
	{
		// The card BBM armed and may mark, while it is armed; Null when none.
		private Entity _packPinCard = Entity.Null;
		private int _packPinCardId;

		// The card carrying the marker; Null when none.
		private Entity _packPinned = Entity.Null;

		/// <summary>Before arming an asset: takes the card on, and marks it if the pin applies.</summary>
		private void PinContentPacks(int id, PrefabBase prefab)
		{
			ReleasePackPin();
			_packPinCard = _prefabSystem.TryGetEntity(prefab, out var entity) ? entity : Entity.Null;
			_packPinCardId = id;
			ApplyPackPin();
		}

		/// <summary>
		/// Just before a Content write from the rail: the game's setters judge the armed card by its
		/// pack buffer too, and the marker was made for the selection being replaced. The frame
		/// stage puts it back if the card is still armed and the pin still applies.
		/// </summary>
		private void DropPackPinForContentWrite() => ReleasePackPin();

		/// <summary>
		/// A frame stage: lets the card go once it is no longer armed, and otherwise keeps the
		/// marker in step with the selection.
		/// </summary>
		private void ReconcilePackPin()
		{
			if (_packPinCard == Entity.Null)
			{
				return;
			}

			if (_toolSystem.activePrefab is { } armed
				&& _prefabSystem.TryGetEntity(armed, out var entity)
				&& entity == _packPinCard)
			{
				ApplyPackPin();
				return;
			}

			ReleasePackPin();
			_packPinCard = Entity.Null;
			_packPinCardId = 0;
		}

		/// <summary>Marks the card if the pin applies to the current selection, and unmarks it if not.</summary>
		private void ApplyPackPin()
		{
			var applies = _packPinCard != Entity.Null
				&& _indexer.Index.Get(_packPinCardId) is { } entry
				&& ArmedPackPin.Applies(entry.VanillaFacts, _toolbarSelection);

			if (!applies)
			{
				ReleasePackPin();
				return;
			}

			if (_packPinned == Entity.Null
				// The index is a snapshot; the entity is what the game reads.
				&& !EntityManager.HasBuffer<AssetPackElement>(_packPinCard)
				&& !EntityManager.HasComponent<ModPrerequisiteData>(_packPinCard))
			{
				EntityManager.AddBuffer<AssetPackElement>(_packPinCard).Add(new AssetPackElement { m_Pack = _packPinCard });
				_packPinned = _packPinCard;
			}
		}

		/// <summary>Prefab entities outlive a load, so a marker must not cross one.</summary>
		protected override void OnGamePreload(Purpose purpose, GameMode mode)
		{
			base.OnGamePreload(purpose, mode);
			ReleasePackPin();
			_packPinCard = Entity.Null;
			_packPinCardId = 0;
		}

		/// <summary>Removes the marker, and only if the buffer is still just the marker.</summary>
		/// <remarks>Never an empty buffer left behind: the game reads one as packed in nothing,
		/// which passes every pack selection.</remarks>
		private void ReleasePackPin()
		{
			if (_packPinned == Entity.Null)
			{
				return;
			}

			var entity = _packPinned;
			_packPinned = Entity.Null;

			if (!EntityManager.Exists(entity)
				|| !EntityManager.TryGetBuffer<AssetPackElement>(entity, true, out var buffer))
			{
				return;
			}

			// Copied out: RemoveComponent is a structural change, which invalidates the buffer.
			var packs = new List<int>(buffer.Length);

			foreach (var element in buffer)
			{
				packs.Add(element.m_Pack.Index);
			}

			if (ArmedPackPin.IsOwnMarker(packs, entity.Index))
			{
				EntityManager.RemoveComponent<AssetPackElement>(entity);
			}
		}
	}
}
