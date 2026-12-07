namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// How one option in the Content facet says which mechanism owns it.
	/// </summary>
	/// <remarks>
	/// The facet is one axis over four pieces of state — the game's pack selection,
	/// its Vanilla and Mods toggles, and our own DlcIds — because no one of them reaches
	/// all the content. The prefix routes a click back to the owner that can act on it.
	/// </remarks>
	public static class ContentOption
	{
		/// <summary>Base game: writes the game's Vanilla toggle.</summary>
		public const string Vanilla = "vanilla";

		/// <summary>Mod assets: writes the game's Mods toggle.</summary>
		public const string Mods = "mods";

		/// <summary>Prefix for a creator pack, then "index:version".</summary>
		public const string Pack = "pack:";

		/// <summary>A pack's option id, in the form the UI's parseAssetPackId reads back into the
		/// entity the game's selection takes (assetPackSelection.ts).</summary>
		public static string PackId(int index, int version) =>
			Pack
			+ index.ToString(System.Globalization.CultureInfo.InvariantCulture)
			+ ":"
			+ version.ToString(System.Globalization.CultureInfo.InvariantCulture);

		/// <summary>Prefix for a DLC that ships no pack, then its numeric id.</summary>
		public const string Dlc = "dlc:";

		/// <summary>The DLC id behind a <see cref="Dlc"/> option, or empty.</summary>
		public static string DlcIdOf(string optionId) =>
			optionId is not null && optionId.StartsWith(Dlc, System.StringComparison.Ordinal)
				? optionId.Substring(Dlc.Length)
				: string.Empty;
	}
}
