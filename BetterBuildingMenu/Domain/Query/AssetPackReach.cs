using System.Collections.Generic;

namespace BetterBuildingMenu.Domain
{
	/// <summary>One creator pack as the rail offers it: the entity the game's selection takes, and its name.</summary>
	/// <param name="Version">The live entity's version, which the game's selection needs: ToolbarUISystem
	/// reads <c>selectedAssetPacks</c> as a list of entities, so an index alone is not a pack.</param>
	/// <param name="Label">The game's own tooltip for the pack's row button, <c>Assets.NAME[name]</c>.</param>
	public sealed record AssetPackChoice(int Index, int Version, string Label);

	/// <summary>
	/// Which creator packs the game's own Pack row can reach right now, and which it cannot.
	/// </summary>
	/// <remarks>
	/// The row is NOT the menu's: ToolbarUISystem.BindPacks (decompile :675) lists only the packs
	/// of the toolbar's selected CATEGORY, and none at all when packs plus the two toggles come to
	/// fewer than two (:714). So a pack only another category of the menu uses is unreachable there
	/// (cm-q7a2). The rail offers exactly those, and never restates the row. The row arrives from
	/// the UI as the <c>toolbar.assetPacks</c> binding's entity indices; the directory is every
	/// <c>AssetPackData</c> prefab, the same set the game's <c>m_AssetPackQuery</c> (:146) reads.
	/// </remarks>
	public sealed class AssetPackReach
	{
		private readonly HashSet<int> _row;

		/// <param name="directory">Every pack the game can list, by entity index; null for none known.</param>
		/// <param name="row">The entity indices the game's Pack row lists now.</param>
		/// <param name="categoryHasVanillaAssets">The toolbar's <c>hasVanillaAssets</c>: the category holds base-game assets.</param>
		/// <param name="categoryHasModAssets">The toolbar's <c>hasModAssets</c>: the category holds mod assets.</param>
		public AssetPackReach(
			IReadOnlyDictionary<int, AssetPackChoice>? directory,
			IEnumerable<int>? row,
			bool categoryHasVanillaAssets = false,
			bool categoryHasModAssets = false)
		{
			HasDirectory = directory is not null;
			Directory = directory ?? new Dictionary<int, AssetPackChoice>();
			_row = row is null ? new HashSet<int>() : new HashSet<int>(row);
			DrawsVanilla = _row.Count > 0 && categoryHasVanillaAssets;
			DrawsMods = _row.Count > 0 && categoryHasModAssets;
		}

		/// <summary>No directory: no pack is offered, and any pack an asset carries speaks for its DLC.</summary>
		/// <remarks>What a caller with no World gets, and the rule before cm-q7a2.</remarks>
		public static AssetPackReach None { get; } = new(null, null);

		/// <summary>Whether the packs are known at all. Without them nothing can be offered or minted.</summary>
		public bool HasDirectory { get; }

		public IReadOnlyDictionary<int, AssetPackChoice> Directory { get; }

		public IReadOnlyCollection<int> Row => _row;

		/// <summary>Whether this index is a pack the game's row could ever list (carries AssetPackData).</summary>
		public bool Knows(int index) => Directory.ContainsKey(index);

		/// <summary>Whether the game's Pack row lists this pack now.</summary>
		public bool InRow(int index) => _row.Contains(index);

		/// <summary>Whether the game's row draws its Base game toggle, so a tick on it shows there.</summary>
		/// <remarks>
		/// The row draws nothing without a pack, and the toggle only where the category holds
		/// such assets; the rail offers Base game wherever the whole menu does.
		/// </remarks>
		public bool DrawsVanilla { get; }

		/// <summary>Whether the game's row draws its Mods toggle; the same rule as <see cref="DrawsVanilla"/>.</summary>
		public bool DrawsMods { get; }

		/// <summary>
		/// Whether an asset carrying this pack is reachable through a pack: by the row, or by the rail.
		/// </summary>
		/// <remarks>
		/// Only a pack the directory knows; BindPacks skips an AssetPackElement without AssetPackData,
		/// so such a pack is no control anywhere and cannot stand in for the asset's DLC. Without a
		/// directory every pack counts, which is the rule the rail had before it knew them.
		/// </remarks>
		public bool Reaches(int index) => !HasDirectory || Knows(index);
	}
}
