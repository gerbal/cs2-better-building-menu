using BetterBuildingMenu.Domain.Enums;
using BetterBuildingMenu.Utilities;

using Game.Prefabs;

using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterBuildingMenu.Domain.Catalog
{
	/// <summary>
	/// Every indexed prefab, filed twice: under everything, and under its subcategory.
	/// </summary>
	/// <remarks>
	/// A load publishes an empty one at preload, and a full pass builds a new one aside and
	/// publishes it when the pass succeeds. PrefabIndexingSystem is the only writer, on the
	/// main thread, and a partial pass or an unlock edits the published one in place, then
	/// bumps the generation. See docs/indexing.md, "A pass that fails".
	/// </remarks>
	public sealed class CatalogIndex
	{
		// Prefab name -> every entry filed under it, kept in step by File and Remove. A
		// prefab's name is set before it is filed and never after.
		private readonly Dictionary<string, List<PrefabIndex>> _namesakes = new(StringComparer.Ordinal);

		/// <summary>An empty index over the tables a full pass has read.</summary>
		/// <remarks>A table left out is empty, as before the first pass; tests build only what they read.</remarks>
		public CatalogIndex(
			VanillaMenuIndex? menus = null,
			ZoneIndex? zones = null,
			ProgressionIndex? progression = null,
			ModCompatibility? mods = null)
		{
			Menus = menus ?? VanillaMenuIndex.Empty;
			Zones = zones ?? ZoneIndex.Empty;
			Progression = progression ?? ProgressionIndex.Empty;
			Mods = mods ?? ModCompatibility.None;
		}

		/// <summary>The game's own build menus, as the pass that built this index read them. A
		/// partial pass reads the placements again; see <see cref="RefreshPlacements"/>.</summary>
		public VanillaMenuIndex Menus { get; private set; }

		/// <summary>The zones, as the pass that built this index read them.</summary>
		public ZoneIndex Zones { get; }

		/// <summary>The milestones and the development tree, as the pass that built this index read them.</summary>
		public ProgressionIndex Progression { get; }

		/// <summary>The mods this index adapted to, as of the pass that built it.</summary>
		public ModCompatibility Mods { get; }

		/// <summary>Whether a pass has filled it; until then the asset menu shows the indexing notice.</summary>
		public bool IsReady { get; internal set; }

		/// <summary>Every entry, in name order.</summary>
		public IndexedPrefabList All { get; } = new();

		/// <summary>The entry for a prefab entity's index, or null when nothing indexed it.</summary>
		public PrefabIndex? Get(int id) => All.TryGetValue(id, out var entry) ? entry : null;

		/// <summary>The entry a prefab name resolves to, or null when nothing indexed carries it.</summary>
		/// <remarks>Two prefab types can carry one name; then the first by display name answers,
		/// as the lists order them, and the lower id between equal names.</remarks>
		public PrefabIndex? GetByPrefabName(string prefabName)
		{
			if (!_namesakes.TryGetValue(prefabName, out var namesakes))
			{
				return null;
			}

			var first = namesakes[0];

			for (var i = 1; i < namesakes.Count; i++)
			{
				var order = StringComparer.OrdinalIgnoreCase.Compare(namesakes[i].Name, first.Name);

				if (order < 0 || (order == 0 && namesakes[i].Id < first.Id))
				{
					first = namesakes[i];
				}
			}

			return first;
		}

		public PrefabBase? GetPrefab(int id) => Get(id)?.Prefab;

		/// <summary>The tab strip for a menu, empty when the menu has none.</summary>
		/// <remarks>Roads gets more tabs than the game gives it: the asset menu gathers every network there
		/// (see <see cref="NetworkMenuExtension"/>), so the strip has to offer the extras too.</remarks>
		public IReadOnlyList<VanillaMenuCategory> GetMenuCategories(string? menu)
		{
			var tabs = Menus.CategoriesOf(menu);

			if (!NetworkMenuExtension.IsExtended(menu) || tabs.Count == 0)
			{
				return tabs;
			}

			return tabs.Concat(ExtraNetworkCategories()).ToArray();
		}

		/// <summary>The school each level is named after, by level: the plain school the base game
		/// builds that level around.</summary>
		/// <remarks>
		/// Named, because nothing in the data singles it out. A Small Elementary School teaches
		/// level 1 beside the Elementary School, and the Medical and Technical Universities level 4
		/// beside the University they specialise, so neither vanilla's menu order nor a test on
		/// uniqueness or size is sure to pick the plain one.
		/// ElementarySchool01 and University01 are the game's names for two of them, and HighSchool01
		/// and College01 follow their pattern. A level whose school is missing keeps its English word.
		/// </remarks>
		internal static readonly (int Level, string Prefab)[] SchoolTierPrefabs =
		{
			(1, "ElementarySchool01"),
			(2, "HighSchool01"),
			(3, "College01"),
			(4, "University01"),
		};

		/// <summary>What each school level is called, by level: the name the game gives the school
		/// it is named after (see <see cref="SchoolTierPrefabs"/>).</summary>
		/// <remarks>
		/// The game names that school in every language it ships, so its name serves as the level's:
		/// "Grundschule" in German, where the mod's own English said "Elementary School" in every
		/// language (#67). Only the game's own prefab of that level answers, not a mod's that reuses
		/// the name. A level left out falls back to English in
		/// <see cref="BuildingCatalogGrouping.SchoolTierLabel"/>, and so does one whose name an
		/// earlier level already has: the page merges consecutive headings by their text, so two
		/// levels under one name would draw as one heading.
		/// </remarks>
		public IReadOnlyDictionary<int, string> SchoolTierNames()
		{
			var names = new Dictionary<int, string>();

			foreach (var (level, prefab) in SchoolTierPrefabs)
			{
				if (!_namesakes.TryGetValue(prefab, out var namesakes))
				{
					continue;
				}

				var school = namesakes.FirstOrDefault(entry => entry.IsVanilla && entry.EducationLevel == level);

				if (school is null || string.IsNullOrWhiteSpace(school.AssetName) || names.ContainsValue(school.AssetName))
				{
					continue;
				}

				names[level] = school.AssetName;
			}

			return names;
		}

		/// <summary>A tab for each kind of network the Roads menu does not already hold.</summary>
		/// <remarks>Built from what is indexed rather than from the enum, so a subcategory with nothing
		/// in it draws no tab. Ids match what NetworkMenuExtension.Reframe writes onto the entries.</remarks>
		private IEnumerable<VanillaMenuCategory> ExtraNetworkCategories()
		{
			// One tab per id, from the members the extension actually gathers, so nets that share a
			// tab (a game category's, Ports, Transit lanes) each draw once, and a net it does not
			// gather (the dam) draws none.
			var tabs = new Dictionary<string, VanillaMenuCategory>(StringComparer.Ordinal);

			// By subcategory in declaration order, each in name order, as All keeps them.
			foreach (var pair in All
				.Where(prefab => prefab.Category == PrefabCategory.Networks && prefab.SubCategory != PrefabSubCategory.Any)
				.GroupBy(prefab => prefab.SubCategory)
				.OrderBy(group => (int)group.Key))
			{
				var name = pair.Key.ToString();

				foreach (var prefab in pair)
				{
					// Placed, as BuildingCatalogAdapter.IsGatheredNetwork asks: a net no menu offers is
					// not in the catalog, so a tab for it would hold nothing (and a road with no
					// category would draw one named "Roads").
					if (!NetworkMenuExtension.IsExtraNetwork(nameof(PrefabCategory.Networks), prefab.UiMenuName, NetworkMenuExtension.RoadsMenu, name)
						|| !Menus.IsPlaced(prefab.Id))
					{
						continue;
					}

					var id = NetworkMenuExtension.TabIdOf(name, prefab.UiCategoryName);

					if (!tabs.ContainsKey(id))
					{
						tabs[id] = new VanillaMenuCategory(
							Id: id,
							Name: id,
							Icon: NetworkMenuExtension.IsGameCategoryTab(name, prefab.UiCategoryName)
								? Menus.CategoriesOf(prefab.UiMenuName).FirstOrDefault(tab => tab.Id == id)?.Icon ?? string.Empty
								: NetworkMenuExtension.TabIconOf(name, prefab.UiCategoryName),
							Priority: NetworkMenuExtension.TabPriorityOf(name, prefab.UiCategoryName));
					}
				}
			}

			return tabs.Values.OrderBy(tab => tab.Priority).ThenBy(tab => tab.Id, StringComparer.Ordinal);
		}

		/// <summary>Files an entry, and its prefab name for the name lookup.</summary>
		/// <remarks>
		/// An entry already filed under the same id is taken out first, so when two processors
		/// claim one prefab the later one's entry is the one indexed.
		/// </remarks>
		internal void File(PrefabIndex entry)
		{
			Remove(entry.Id);

			All[entry.Id] = entry;

			if (entry.PrefabName.Length > 0)
			{
				_namesakes.GetOrAdd(entry.PrefabName, static () => new List<PrefabIndex>(1)).Add(entry);
			}
		}

		internal void Remove(int id)
		{
			if (All.TryGetValue(id, out var entry))
			{
				All.Remove(entry);

				if (_namesakes.TryGetValue(entry.PrefabName, out var namesakes)
					&& namesakes.RemoveAll(namesake => namesake.Id == id) > 0
					&& namesakes.Count == 0)
				{
					_namesakes.Remove(entry.PrefabName);
				}
			}
		}

		/// <summary>Swaps in placements a partial pass read again, keeping the menus and their tabs, and
		/// files every entry the game places under where it places it now.</summary>
		/// <remarks>The game moves a recreated prefab, such as a Road Builder road, to a new entity,
		/// and the placements are keyed by entity: without this the new entity is placed nowhere until
		/// the next full pass. A new table rather than an edit, so a caller still holding the previous
		/// <see cref="Menus"/> keeps reading what it read. See docs/indexing.md, "Partial passes".
		/// <para>Every entry, not only the ones the pass re-indexes: a mod can move an asset, or a
		/// whole category, without marking anything changed. The entries the pass re-indexed and the
		/// rest would then name different menus and priorities for one category, and its heading
		/// would appear twice.</para></remarks>
		internal void RefreshPlacements(IReadOnlyDictionary<int, VanillaMenuPlacement> placements)
		{
			Menus = Menus.WithPlacements(placements);

			foreach (var pair in placements)
			{
				if (All.TryGetValue(pair.Key, out var entry))
				{
					var placed = pair.Value;
					(entry.UiCategoryName, entry.UiMenuName, entry.UiCategoryPriority) = MenuPlacementOverride.Resolve(
						entry.UiCategoryName, entry.UiMenuName, entry.UiCategoryPriority,
						placed.Category, placed.Menu, placed.CategoryPriority);
				}
			}
		}

		/// <summary>Removes every entry filed under a prefab name that <paramref name="which"/> picks.</summary>
		/// <returns>How many it removed.</returns>
		internal int RemoveNamesakes(string prefabName, Func<PrefabIndex, bool> which)
		{
			if (!_namesakes.TryGetValue(prefabName, out var namesakes))
			{
				return 0;
			}

			var ids = namesakes.Where(which).Select(entry => entry.Id).ToList();

			foreach (var id in ids)
			{
				Remove(id);
			}

			return ids.Count;
		}

		/// <summary>Numbers the display names that repeat, so each row can be told apart.</summary>
		/// <remarks>
		/// Every pass, partial ones too: one re-read prefab takes back its plain name, and its
		/// namesakes' numbers are only right if all of them are counted again. Upgrades are left
		/// out: every school type has an "Extension Wing", and they are never listed beside each
		/// other, only on their own parent's picker, where "Extension Wing 2" has no referent. So is
		/// what no menu lists: a mod that swaps two versions of a building in the menu leaves one
		/// of them out, and the other would be a "Terminal 2" with no "Terminal 1" to be found.
		/// </remarks>
		internal void NumberDuplicateNames()
		{
			// In id order, so namesakes that share a prefab name too are numbered the same way
			// on every pass, whatever order they were filed in.
			var numbered = All.Where(entry => !entry.IsServiceUpgrade && Menus.IsPlaced(entry.Id)).OrderBy(entry => entry.Id).ToList();
			var names = DuplicateNameNumbering.Names(numbered.Select(entry => (entry.AssetName, entry.PrefabName)).ToList());

			for (var i = 0; i < numbered.Count; i++)
			{
				numbered[i].Name = names[i];
			}

			// One that has just left the menu gives its number back.
			foreach (var entry in All.Where(entry => !entry.IsServiceUpgrade && !Menus.IsPlaced(entry.Id)))
			{
				entry.Name = entry.AssetName;
			}

			All.ResetOrder();
		}

	}
}
