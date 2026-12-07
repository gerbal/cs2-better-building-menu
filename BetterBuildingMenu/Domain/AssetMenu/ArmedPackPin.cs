using System.Collections.Generic;

namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// Keeps the player's packs ticked while a card the game's pack rule cannot match is armed
	/// (cm-cncl).
	/// </summary>
	/// <remarks>
	/// <para>Every frame an asset BBM armed is armed, ToolbarUISystem.OnUpdate (:188-199) calls
	/// SelectAsset, because BBM arms through the ToolSystem and the toolbar's selectedAsset binding
	/// never catches up (Apply writes it only with updateTool, :898-901). SelectAsset keeps the
	/// selected packs only if IsMatchingPack (:1111-1155) passes the asset; otherwise
	/// FilterPacksByAsset (:1454-1486) cuts them to the real packs the asset carries. A base-game
	/// asset carries no AssetPackElement buffer and passes only with Base game ticked, so arming one
	/// with a pack ticked emptied the packs. BBM shows such a card beside a ticked pack through its
	/// own DLC arm, which the game cannot see: the player ticked Hotels and a DLC, armed a DLC card,
	/// and lost Hotels.</para>
	/// <para>So before arming, such a card is given an AssetPackElement naming itself. It is not a
	/// pack (no AssetPackData), and IsMatchingPack passes an asset whose buffer names no real pack
	/// (<c>return !flag2</c>), so the game keeps the packs. Taken back when the card is no longer
	/// armed or the pin stops applying. Only ToolbarUISystem reads the buffer in Game.dll; the
	/// indexer ignores the entry by its identity. See the design notes for what else the game
	/// reads off it while it is there.</para>
	/// <para>Not for a mod asset: IsModAsset (:1092) treats any entry whose entity carries
	/// ModPrerequisiteData as a mod pack, and a self entry on a mod asset is exactly that, so it
	/// would stop being a mod asset in the game's eyes.</para>
	/// </remarks>
	public static class ArmedPackPin
	{
		/// <summary>Whether arming this asset would drop the selected packs and a self entry
		/// stops it.</summary>
		public static bool Applies(VanillaAssetFacts asset, VanillaToolbarSelection selection) =>
			selection.SelectedPacks.Count > 0
			&& !selection.VanillaSelected
			&& !asset.HasPackBuffer
			&& !asset.IsModAsset;

		/// <summary>Whether a pack buffer is the marker and nothing else: one entry, naming the
		/// asset that carries it.</summary>
		public static bool IsOwnMarker(IReadOnlyList<int> bufferPacks, int selfIndex) =>
			bufferPacks.Count == 1 && bufferPacks[0] == selfIndex;
	}
}
