namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// Undoes what the game's Base game, Mods and pack toggles arm when the Content facet drives them.
	/// </summary>
	/// <remarks>
	/// <c>ToolbarUISystem.SetVanillaSelected</c>, <c>SetModsSelected</c> and <c>SetSelectedAssetPacks</c>
	/// pick the open category's first unlocked asset when none is selected, and activate its tool:
	/// unticking Mods armed Tiny Park and opened the Leisure infoview. Our prefab-changed handler then
	/// read that as the player picking in vanilla's UI and closed the asset menu. The UI arms this
	/// just before it fires the game's trigger, so both handlers run while it is armed; the next frame
	/// settles it.
	/// </remarks>
	public sealed class ContentToggleGuard
	{
		private bool _armed;
		private bool _hadPrefab;

		/// <summary>A toggle is about to run; whether an asset was armed before it.</summary>
		public void Arm(bool hadPrefab)
		{
			_armed = true;
			_hadPrefab = hadPrefab;
		}

		/// <summary>Whether a prefab change now is the toggle's, not the player's.</summary>
		public bool KeepsMenuOpen => _armed;

		/// <summary>Ends the guard, once the toggle has run.</summary>
		/// <returns>Whether to put the default tool back: the toggle armed an asset where none was.</returns>
		public bool Settle(bool prefabArmedNow)
		{
			if (!_armed)
			{
				return false;
			}

			_armed = false;
			return !_hadPrefab && prefabArmedNow;
		}
	}
}
