using Colossal.PSI.Common;

using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Utilities;

using System;
using System.Collections.Generic;
using System.Globalization;

namespace BetterBuildingMenu.Services
{
	/// <summary>Where an asset came from, in words: its DLC's name, or Base game, Mods, a mod's.
	/// One home for the projection's source label and the Content group's options.</summary>
	internal static class ProvenanceLabels
	{
		internal static string FormatDlcLabel(string id)
		{
			if (!int.TryParse(id, out int numericId))
			{
				return id;
			}

			if (numericId == GameDlcIds.BaseGame)
			{
				return "Base game";
			}

			// The toolbar's own DLC option already resolves a numeric DlcId to the
			// game's internal name and localized title, so reuse that metadata; the
			// explicit ID fallback beats exposing a bare numeric token.
			try
			{
				string internalName = PlatformManager.instance.GetDlcName(new DlcId(numericId));
				if (!string.IsNullOrWhiteSpace(internalName))
				{
					return LocaleHelper.FirstTranslated(
						$"Common.DLC_TITLE[{internalName}]",
						$"Assets.NAME[{internalName}]",
						WordFormat.SplitIdentifier(internalName));
				}
			}
			catch
			{
				// The pure catalog/test host has no initialized platform or
				// localization service. Keep the deterministic fallback below.
			}

			return $"{UnresolvedDlcPrefix}{numericId})";
		}

		/// <summary>The Source grouping's heading: the DLC's name, as the Content filter names it, or
		/// Base game / Custom content where it needs none.</summary>
		/// <remarks>Cached by id: the name is a platform and locale lookup, and every entry of a DLC asks.</remarks>
		internal static string SourceLabelOf(PrefabIndex prefab)
		{
			var id = prefab.DlcId.id;

			if (id == GameDlcIds.Invalid || id == GameDlcIds.BaseGame)
			{
				return FormatProvenanceLabel(prefab.IsVanilla ? "Vanilla" : "Custom");
			}

			lock (DlcLabels)
			{
				if (DlcLabels.TryGetValue(id, out var cached))
				{
					return cached;
				}

				var label = FormatDlcLabel(id.ToString(CultureInfo.InvariantCulture));

				// Not the fallback: a name the platform could not give yet is asked again next time.
				if (!label.StartsWith(UnresolvedDlcPrefix, StringComparison.Ordinal))
				{
					DlcLabels[id] = label;
				}

				return label;
			}
		}

		private static readonly Dictionary<int, string> DlcLabels = new();

		private const string UnresolvedDlcPrefix = "Unresolved DLC content (ID ";

		private static string FormatProvenanceLabel(string value)
		{
			if (string.Equals(value, "Vanilla", StringComparison.OrdinalIgnoreCase))
			{
				return "Base game";
			}

			if (string.Equals(value, "Custom", StringComparison.OrdinalIgnoreCase))
			{
				return "Custom content";
			}

			return WordFormat.SplitIdentifier(value);
		}
	}
}
