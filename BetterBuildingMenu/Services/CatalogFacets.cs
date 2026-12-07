using Colossal.PSI.Common;

using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Utilities;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BetterBuildingMenu.Services
{
	/// <summary>The filter rail's groups and the metric fields' bounds, counted over a set of
	/// projected entries: pure, so a view can ask for them without a World.</summary>
	public static class CatalogFacets
	{
		/// <summary>
		/// The same arithmetic over a set of entries, without a World.
		/// </summary>
		/// <remarks>
		/// Deciding WHICH entries are in view belongs to the running game; only the min
		/// and max of them belong here, which is what makes the rule directly testable.
		/// A metric no entry carries stays null, not zero, so it states no range that does not exist.
		/// </remarks>
		public static BuildingCatalogMetricRangeState MetricBoundsOf(IEnumerable<BuildingCatalogEntry> entries)
		{
			if (entries is null)
			{
				throw new ArgumentNullException(nameof(entries));
			}

			IReadOnlyList<BuildingCatalogMetric> metrics = BuildingCatalogMetrics.All;
			double?[] bounds = new double?[metrics.Count * 2];

			foreach (BuildingCatalogEntry entry in entries)
			{
				for (int i = 0; i < metrics.Count; i++)
				{
					double? value = metrics[i].EntryValue(entry);
					if (!value.HasValue)
					{
						continue;
					}

					double? lowest = bounds[2 * i];
					if (!lowest.HasValue || value.Value < lowest.Value)
					{
						bounds[2 * i] = value;
					}

					double? highest = bounds[2 * i + 1];
					if (!highest.HasValue || value.Value > highest.Value)
					{
						bounds[2 * i + 1] = value;
					}
				}
			}

			return BuildingCatalogMetricRangeState.FromBounds(bounds);
		}

		/// <param name="contentScope">
		/// The entries the Content group is counted over, when that differs from the rest.
		/// Defaults to <paramref name="entries"/>; the adapter passes a set with nothing on the
		/// Content axis applied, so a tick there leaves the group's other options to tick too.
		/// </param>
		/// <param name="vanillaSelected">
		/// Whether the game's own row has its base-game option ticked, which the Content
		/// group's matching option mirrors.
		/// </param>
		/// <param name="modsSelected">The same for the row's Mods option.</param>
		/// <param name="packs">
		/// The pack directory and what the game's Pack row lists now; the Content group offers the
		/// packs that row cannot reach. Defaults to <see cref="AssetPackReach.None"/>: no pack offered.
		/// </param>
		/// <param name="selectedPacks">The game's pack selection, by entity index, which the pack options mirror.</param>
		public static BuildingCatalogFacetState BuildFacetState(
			IEnumerable<BuildingCatalogEntry> entries,
			BuildingCatalogQuery query,
			IEnumerable<BuildingCatalogEntry>? contentScope = null,
			bool vanillaSelected = false,
			bool modsSelected = false,
			AssetPackReach? packs = null,
			IReadOnlyList<int>? selectedPacks = null)
		{
			if (entries is null)
			{
				throw new ArgumentNullException(nameof(entries));
			}

			if (query is null)
			{
				throw new ArgumentNullException(nameof(query));
			}

			BuildingCatalogEntry[] source = entries.ToArray();
			var groups = new List<BuildingCatalogFacetGroup>();

			// In BuildingCatalogFacetFields.Published's order, which is the UI's.
			AddValueGroup(groups, BuildingCatalogFacetFields.BuildingType, source, query, BuildingCatalogLabels.ForRole);
			AddAvailabilityGroup(groups, source, query);
			// Where it came from, one axis in one place: the base game, mods, and the packs and DLC
			// the game's own row cannot reach. No Source facet (it restated the game's Vanilla and
			// Mods toggles) and no Theme facet (the game's own row has one). See AddContentGroup.
			AddContentGroup(
				groups,
				contentScope is null ? source : contentScope.ToArray(),
				query,
				vanillaSelected,
				modsSelected,
				packs ?? AssetPackReach.None,
				selectedPacks ?? Array.Empty<int>());
			// Neither unlock modality is a facet. Development restates the strip's own
			// axis and collides with Role, and "can I build this now" is the question
			// Availability answers; both stay reachable as a Group by dimension.
			// Only parking answers, so the group shows only where cars and bicycles both park.
			AddValueGroup(groups, BuildingCatalogFacetFields.Vehicle, source, query);
			// Upgrades are not a facet: most belong to a single building, so a filter by
			// upgrade narrows to that building, which its hover card and the extension
			// picker already show. Density is not a facet either: every type+density tier is a category with
			// its own tab and icon in the top bar, so the rail would be a dropdown of the
			// tabs above it. It stays reachable as a Group by dimension and as a sort.

			return new BuildingCatalogFacetState(groups.ToArray(), HasSelection(query));
		}


		/// <summary>
		/// Unlocked, Locked and AlreadyBuilt, always all three, and none ticked when nothing
		/// is stored.
		/// </summary>
		/// <remarks>
		/// The dimension is exhaustive, so it is offered even where only one value is present
		/// — a founding city where everything is locked is exactly when the filter should say
		/// so — and an empty stored selection admits all three, which is what it means.
		/// </remarks>
		private static void AddAvailabilityGroup(
			ICollection<BuildingCatalogFacetGroup> groups,
			IReadOnlyCollection<BuildingCatalogEntry> source,
			BuildingCatalogQuery query)
		{
			var facet = BuildingCatalogFacetFields.Availability;
			var selected = facet.Selected(query);

			// Resting state shows NOTHING selected, matching the vanilla pack row
			// directly above: an exhaustive set where nothing picked means everything
			// shows. Pairs with ToggleExhaustive, where a click narrows to what was clicked.
			BuildingCatalogFacetOption[] options = BuildingCatalogFacetSelection.Availability.All
				.Select(value => new BuildingCatalogFacetOption(
					value,
					WordFormat.SplitIdentifier(value),
					selected.ContainsIgnoreCase(value)))
				.ToArray();

			groups.Add(new BuildingCatalogFacetGroup(
				facet.Id,
				facet.Label!,
				options,
				// Exhaustive, so a selection narrows only while it is partial.
				// Nothing selected and everything selected both admit everything,
				// and the toggle collapses both to the same stored null.
				Narrowing: options.Any(option => option.Selected)));
		}

		private static void AddValueGroup(
			ICollection<BuildingCatalogFacetGroup> groups,
			BuildingCatalogFacetField facet,
			IEnumerable<BuildingCatalogEntry> source,
			BuildingCatalogQuery query,
			Func<string, string>? formatLabel = null)
		{
			var selected = facet.Selected(query);
			string[] distinctValues = WithSelected(DistinctValues(facet.ValuesIn(source)), selected);
			if (!IsWorthOffering(distinctValues, selected))
			{
				return;
			}

			BuildingCatalogFacetOption[] options = CreateOptions(distinctValues, selected, formatLabel);

			groups.Add(new BuildingCatalogFacetGroup(
				facet.Id,
				facet.Label!,
				options,
				// Excludes something iff at least one option is selected and at
				// least one is not. All-selected and none-selected both admit
				// everything; only a partial selection narrows.
				Narrowing: options.Any(option => option.Selected) && options.Any(option => !option.Selected)));
		}

		/// <summary>
		/// Whether a dimension can actually narrow anything in the current view.
		/// </summary>
		/// <remarks>
		/// One distinct value is not a filter: every entry in view already has it, so the
		/// control is a no-op that still costs a slot. A selection keeps the group alive
		/// whatever its size, or the filter would be applied with nothing on screen to undo it.
		/// </remarks>
		private static bool IsWorthOffering(string[] distinctValues, IReadOnlyList<string>? selected)
		{
			return distinctValues.Length > 1 || (selected is not null && selected.Count > 0);
		}

		/// <summary>
		/// The content a menu's assets require that the game's own row cannot reach.
		/// </summary>
		/// <remarks>
		/// Vanilla's tool-options panel is on screen while the asset menu is open, but its Pack row
		/// is the toolbar CATEGORY's, not the menu's: ToolbarUISystem.BindPacks reads only the
		/// selected category (decompile :675) and draws nothing when packs plus the two toggles
		/// come to fewer than two (:714). The asset menu shows the whole menu, so a pack only
		/// another category uses was reachable from nowhere (cm-q7a2). This group offers exactly the
		/// packs that row does not list, and never restates it; a click writes the game's own
		/// selection, so the two controls stay one piece of state. Then the part no pack expresses:
		/// a DLC shipping none, which the packedDlcs test below tells apart.
		/// </remarks>
		private static void AddContentGroup(
			ICollection<BuildingCatalogFacetGroup> groups,
			IReadOnlyList<BuildingCatalogEntry> source,
			BuildingCatalogQuery query,
			bool vanillaSelected,
			bool modsSelected,
			AssetPackReach packs,
			IReadOnlyList<int> selectedPacks)
		{
			var facet = BuildingCatalogFacetFields.Content;
			var selected = facet.Selected(query);
			var options = new List<BuildingCatalogFacetOption>();

			// Base game leads, the way it leads the game's own row. Held open while ticked, as
			// Mods is, so a selection that empties the view can still be cleared from here.
			if (vanillaSelected || source.Any(IsBaseGameContent))
			{
				options.Add(new BuildingCatalogFacetOption(
					ContentOption.Vanilla,
					ProvenanceLabels.FormatDlcLabel(GameDlcIds.BaseGame.ToString(CultureInfo.InvariantCulture)),
					vanillaSelected));
			}

			// Then mods, as the game's row has them. Held open while ticked, so a
			// selection that empties the view can still be cleared from here.
			if (modsSelected || source.Any(entry => entry.IsModAsset))
			{
				options.Add(new BuildingCatalogFacetOption(ContentOption.Mods, "Mods", modsSelected));
			}

			// Then the packs the row cannot reach: carried by something in view, or selected (held
			// open, so it can be unticked), and known to the directory, since only a known pack has
			// the entity version the game's selection needs.
			if (packs.HasDirectory)
			{
				var candidates = new HashSet<int>(source.SelectMany(entry => entry.AssetPackIndices ?? Array.Empty<int>()));
				candidates.UnionWith(selectedPacks);

				options.AddRange(candidates
					.Where(index => packs.Knows(index) && !packs.InRow(index))
					.Select(index => packs.Directory[index])
					// Invariant, as the DLC tail below; the index only breaks a tie between names.
					.OrderBy(pack => pack.Label, StringComparer.InvariantCultureIgnoreCase)
					.ThenBy(pack => pack.Index)
					.Select(pack => new BuildingCatalogFacetOption(
						ContentOption.PackId(pack.Index, pack.Version),
						pack.Label,
						selectedPacks.Contains(pack.Index))));
			}

			// The tail: DLC no pack speaks for. Only a pack the directory knows speaks for one;
			// with the options above, every such pack in view is reachable in the row or here.
			var packedDlcs = new HashSet<string>(
				source
					.Where(IsReachedByAPack)
					.Select(entry => entry.DlcId ?? string.Empty),
				StringComparer.Ordinal);

			options.AddRange(source
				.Where(entry => !IsBaseGameContent(entry) && !IsReachedByAPack(entry))
				.Select(entry => entry.DlcId ?? string.Empty)
				.Where(dlc => dlc.Length > 0 && !packedDlcs.Contains(dlc))
				// A selected DLC is held open even where nothing in view carries it, or its filter
				// would run with nothing on screen to undo it.
				.Concat(selected ?? Array.Empty<string>())
				.Distinct(StringComparer.Ordinal)
				// Invariant rather than current: Mono's current culture is the OS's, not the
				// game's language, so the same DLC list would sort differently per machine.
				.OrderBy(ProvenanceLabels.FormatDlcLabel, StringComparer.InvariantCultureIgnoreCase)
				.Select(dlc => new BuildingCatalogFacetOption(
					ContentOption.Dlc + dlc,
					ProvenanceLabels.FormatDlcLabel(dlc),
					selected.ContainsIgnoreCase(dlc))));

			// Same rule as every other dimension: one value splits nothing, and
			// a selection holds the group open so it can still be cleared.
			if (options.Count > 1 || options.Any(option => option.Selected))
			{
				// Narrowing is what gives the rail its badge, the panel its chips and the empty
				// state its wording. A DLC or a pack offered here is ticked nowhere the player can
				// see once the popover closes: the game's row does not draw it. Base game and Mods
				// stay unmarked only where that row draws them, lit.
				var narrowing = options.Any(option => option.Selected && !RowDraws(option.Id));

				groups.Add(new BuildingCatalogFacetGroup(facet.Id, facet.Label!, options.ToArray(), narrowing));
			}

			bool IsReachedByAPack(BuildingCatalogEntry entry) =>
				entry.AssetPackIndices is { Length: > 0 } indices && indices.Any(packs.Reaches);

			bool RowDraws(string optionId) =>
				optionId == ContentOption.Vanilla ? packs.DrawsVanilla
				: optionId == ContentOption.Mods && packs.DrawsMods;
		}

		/// <summary>Shipped by the studio, gated behind no DLC.</summary>
		private static bool IsBaseGameContent(BuildingCatalogEntry entry) =>
			string.Equals(
				entry.DlcId,
				GameDlcIds.BaseGame.ToString(CultureInfo.InvariantCulture),
				StringComparison.Ordinal);

		private static BuildingCatalogFacetOption[] CreateOptions(
			IEnumerable<string> values,
			IReadOnlyList<string>? selected,
			Func<string, string>? formatLabel)
		{
			return values
				.Select(value => new BuildingCatalogFacetOption(
					value,
					formatLabel?.Invoke(value) ?? value,
					selected.ContainsIgnoreCase(value)))
				.ToArray();
		}

		/// <summary>
		/// The values present, plus any the player has already chosen.
		/// </summary>
		/// <remarks>
		/// A selection has to stay visible even when nothing in view carries it, or it becomes
		/// a filter with no control attached: the group would publish zero options — dropped by
		/// the rail and the chip row alike — while the query went on filtering on it.
		/// </remarks>
		private static string[] WithSelected(string[] present, IReadOnlyList<string>? selected)
		{
			if (selected is null || selected.Count == 0)
			{
				return present;
			}

			var missing = selected
				.Where(value => !string.IsNullOrWhiteSpace(value))
				.Where(value => !present.ContainsIgnoreCase(value))
				.ToArray();

			if (missing.Length == 0)
			{
				return present;
			}

			return present
				.Concat(missing)
				.OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
				.ToArray();
		}

		private static string[] DistinctValues(IEnumerable<string?> values)
		{
			return values
				.Select(value => value?.Trim() ?? string.Empty)
				.Where(value => value.Length > 0)
				.GroupBy(value => value, StringComparer.OrdinalIgnoreCase)
				.Select(group => group.First())
				.OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
				.ToArray();
		}

		private static bool HasValues(IReadOnlyList<string>? values)
		{
			return values is not null && values.Count > 0;
		}

		/// <summary>Whether any facet the rail draws has something selected.</summary>
		private static bool HasSelection(BuildingCatalogQuery query)
		{
			for (var i = 0; i < BuildingCatalogFacetFields.Published.Count; i++)
			{
				if (HasValues(BuildingCatalogFacetFields.Published[i].Selected(query)))
				{
					return true;
				}
			}

			return false;
		}
	}
}
