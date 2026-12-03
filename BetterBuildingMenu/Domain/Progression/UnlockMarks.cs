using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// The assets a milestone or the development tree has just unlocked, marked "new" in the
	/// asset menu for one visit to their menu.
	/// </summary>
	/// <remarks>
	/// The game marks an unlock with UIHighlight on the asset, its category and its menu, and
	/// drops the asset's marks once the player's selection leaves that category. The asset menu
	/// shows a menu whole, so opening it clears the game's marks (ClearVanillaMenuHighlights)
	/// and hands them here instead, as it does for an unlock that lands while the menu is open
	/// (<see cref="UnlockHighlightWatch"/>): they stay drawn while the player is in that menu and go
	/// when the player leaves it, which is when vanilla would have dropped them. Held in memory
	/// only, as the asset menu reads them; a load starts with none.
	/// </remarks>
	public sealed class UnlockMarks
	{
		/// <summary>Per menu, each marked asset's prefab id and the category it sits in.</summary>
		private readonly Dictionary<string, Dictionary<int, string>> _byMenu = new(StringComparer.Ordinal);

		/// <summary>The menu the asset menu is standing in for, or null.</summary>
		public string? ShownMenu { get; private set; }

		/// <summary>Moves on every change, so a publisher can skip an unchanged set.</summary>
		public int Version { get; private set; }

		/// <summary>The asset menu now shows <paramref name="menu"/>, or nothing for null: every
		/// other menu's marks have been seen.</summary>
		public void Show(string? menu)
		{
			var shown = string.IsNullOrEmpty(menu) ? null : menu;
			var left = _byMenu.Keys.Where(key => !string.Equals(key, shown, StringComparison.Ordinal)).ToList();

			foreach (var key in left)
			{
				_byMenu.Remove(key);
			}

			if (left.Count > 0 || !string.Equals(ShownMenu, shown, StringComparison.Ordinal))
			{
				Version++;
			}

			ShownMenu = shown;
		}

		/// <summary>Marks assets whose highlight the game set under <paramref name="menu"/>.</summary>
		public void Add(string menu, IEnumerable<(int Id, string Category)> unlocked)
		{
			if (string.IsNullOrEmpty(menu))
			{
				return;
			}

			var changed = false;

			foreach (var (id, category) in unlocked)
			{
				if (!_byMenu.TryGetValue(menu, out var marks))
				{
					marks = new Dictionary<int, string>();
					_byMenu[menu] = marks;
				}

				if (!marks.TryGetValue(id, out var held) || !string.Equals(held, category, StringComparison.Ordinal))
				{
					marks[id] = category ?? string.Empty;
					changed = true;
				}
			}

			if (changed)
			{
				Version++;
			}
		}

		/// <summary>Every marked asset's prefab id, in order.</summary>
		public int[] Ids() => _byMenu.Values.SelectMany(marks => marks.Keys).Distinct().OrderBy(id => id).ToArray();

		/// <summary>The shown menu's categories that hold a marked asset, for the strip's tabs.</summary>
		public string[] ShownCategories() =>
			ShownMenu is { } menu && _byMenu.TryGetValue(menu, out var marks)
				? marks.Values.Where(category => category.Length > 0).Distinct(StringComparer.Ordinal).OrderBy(category => category, StringComparer.Ordinal).ToArray()
				: Array.Empty<string>();
	}
}
