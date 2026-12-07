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
	internal partial class BuildingMenuUISystem
	{
		// The asset carrying the marker; Null when none.
		private Entity _packPinned = Entity.Null;

		/// <summary>
		/// Before arming an asset: if arming it would make the game drop the ticked packs, gives it
		/// a pack entry naming itself, so the game's pack rule passes it and the packs stay.
		/// </summary>
		private void PinContentPacks(int id, PrefabBase prefab)
		{
			ReleasePackPin();

			var entry = _indexer.Index.Get(id);

			if (entry is null
				|| !ArmedPackPin.Applies(entry.VanillaFacts, _toolbarSelection)
				|| !_prefabSystem.TryGetEntity(prefab, out var entity)
				// The index is a snapshot; the entity is what the game reads.
				|| EntityManager.HasBuffer<AssetPackElement>(entity)
				|| EntityManager.HasComponent<ModPrerequisiteData>(entity))
			{
				return;
			}

			EntityManager.AddBuffer<AssetPackElement>(entity).Add(new AssetPackElement { m_Pack = entity });
			_packPinned = entity;
		}

		/// <summary>Prefab entities outlive a load, so a marker must not cross one.</summary>
		protected override void OnGamePreload(Purpose purpose, GameMode mode)
		{
			base.OnGamePreload(purpose, mode);
			ReleasePackPin();
		}

		/// <summary>
		/// A frame stage: takes the marker back once its asset is no longer the armed one.
		/// </summary>
		/// <remarks>Here and not in OnPrefabChanged, which a tool setter can raise from inside another
		/// system's update, where removing a component (a structural change) is not safe. A marker
		/// left on a disarmed asset for a frame does nothing: the game looks only at the armed one.</remarks>
		private void ReleasePackPinUnlessArmed()
		{
			if (_packPinned == Entity.Null)
			{
				return;
			}

			if (_toolSystem.activePrefab is { } armed
				&& _prefabSystem.TryGetEntity(armed, out var entity)
				&& entity == _packPinned)
			{
				return;
			}

			ReleasePackPin();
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
