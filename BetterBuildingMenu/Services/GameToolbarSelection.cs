using BetterBuildingMenu.Domain;

using Colossal.Entities;
using Colossal.UI.Binding;

using Game.Prefabs;
using Game.UI.InGame;

using System.Reflection;

using Unity.Entities;

namespace BetterBuildingMenu.Services
{
	/// <summary>
	/// The vanilla toolbar's own asset selection, kept naming what BBM has armed (cm-bxvx, cm-x256).
	/// </summary>
	/// <remarks>
	/// The toolbar's Content setters (its Theme and Pack rows, Base game, Mods) judge and re-arm
	/// from its private <c>selectedAsset</c> binding, and so does its unlock path in OnUpdate. A bare
	/// ToolSystem arm never writes that binding, so those buttons swapped BBM's card for whatever the
	/// binding last held. Arming through the toolbar's SelectAsset is what its own asset click does,
	/// so the toolbar's whole selection matches a vanilla pick of the same card.
	/// </remarks>
	internal sealed class GameToolbarSelection
	{
		internal static readonly MethodInfo? SelectAssetMethod = typeof(ToolbarUISystem).GetMethod(
			"SelectAsset",
			BindingFlags.NonPublic | BindingFlags.Instance,
			null,
			new[] { typeof(Entity), typeof(bool) },
			null);

		internal static readonly FieldInfo? SelectedAssetField = typeof(ToolbarUISystem).GetField(
			"m_SelectedAssetBinding",
			BindingFlags.NonPublic | BindingFlags.Instance);

		private readonly ToolbarUISystem _toolbar;
		private readonly EntityManager _entityManager;
		private readonly LogOnce _warnings = new();

		public GameToolbarSelection(ToolbarUISystem toolbar, EntityManager entityManager)
		{
			_toolbar = toolbar;
			_entityManager = entityManager;
		}

		/// <summary>Arms <paramref name="asset"/> as the toolbar's own click would, where it has a toolbar
		/// home; false where it has none or the method is gone, and the caller arms it itself.</summary>
		/// <remarks>Only an asset in a toolbar category: SelectAsset moves the toolbar to the asset's
		/// own menu, and one with no category would leave the toolbar on no menu at all.</remarks>
		public bool TrySelect(Entity asset)
		{
			if (!HasToolbarHome(asset))
			{
				return false;
			}

			if (SelectAssetMethod is null)
			{
				Warn("SelectAsset(Entity, bool)");
				return false;
			}

			SelectAssetMethod.Invoke(_toolbar, new object[] { asset, true });
			return true;
		}

		/// <summary>Leaves the toolbar with nothing selected, where BBM has disarmed.</summary>
		/// <remarks>Its menu and category stay, as after a vanilla Escape, but nothing it later re-arms
		/// from: neither its setters, which then pick as for an empty selection, nor its unlock path.</remarks>
		public void Forget()
		{
			if (SelectedAssetField?.GetValue(_toolbar) is ValueBinding<Entity> binding)
			{
				binding.Update(Entity.Null);
			}
			else
			{
				Warn("m_SelectedAssetBinding");
			}
		}

		private bool HasToolbarHome(Entity asset) =>
			asset != Entity.Null
			&& _entityManager.TryGetComponent<UIObjectData>(asset, out var ui)
			&& ui.m_Group != Entity.Null
			&& _entityManager.HasComponent<UIAssetCategoryData>(ui.m_Group);

		private void Warn(string member)
		{
			if (_warnings.IsFirst(member))
			{
				Mod.Log.Warn($"[ARM] ToolbarUISystem.{member} is missing; the game's own Theme, Pack, Base game and Mods buttons can swap a card BBM armed");
			}
		}
	}
}
