using System;
using System.Collections.Generic;

namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// Holds the asset menu's unlock marks and publishes them: the marked prefab ids, the shown
	/// menu's categories that hold one, and its school-level and branch tabs that hold one.
	/// </summary>
	/// <remarks>
	/// The marks change on three occasions, and each has to reach every binding the strip and
	/// tiles read: a menu shown (with what its open collected), an unlock collected while the
	/// menu is shown (<see cref="UnlockHighlightWatch"/>), and a catalog refresh, which redraws
	/// the strip's tabs. Kept out of the UI system so the order of those steps is testable; the
	/// system supplies the game's highlights and the bindings.
	/// </remarks>
	public sealed class UnlockMarkPublisher
	{
		private readonly UnlockMarks _marks = new();
		private readonly UnlockHighlightWatch _watch = new();
		private readonly Action<int[]> _publishIds;
		private readonly Action<string[]> _publishCategories;
		private readonly Action<string[]> _publishTabs;
		private Func<IReadOnlyCollection<int>, string[]>? _tabsHolding;
		private int _published;

		public UnlockMarkPublisher(Action<int[]> publishIds, Action<string[]> publishCategories, Action<string[]> publishTabs)
		{
			_publishIds = publishIds;
			_publishCategories = publishCategories;
			_publishTabs = publishTabs;
		}

		/// <summary>The menu the asset menu is standing in for, or null.</summary>
		public string? ShownMenu => _marks.ShownMenu;

		/// <summary>
		/// The asset menu now shows <paramref name="menu"/>, or nothing for null; adds what was just
		/// unlocked under it, and republishes the marks when they changed.
		/// </summary>
		public void Show(string? menu, IEnumerable<(int Id, string Category)>? unlocked = null)
		{
			_marks.Show(menu);

			if (menu is not null && unlocked is not null)
			{
				_marks.Add(menu, unlocked);
			}

			if (_marks.Version == _published)
			{
				return;
			}

			_published = _marks.Version;
			_publishIds(_marks.Ids());
			_publishCategories(_marks.ShownCategories());
			PublishTabs();
		}

		/// <summary>A catalog refresh drew the strip; <paramref name="tabsHolding"/> is its view's
		/// answer to which tabs hold a set of ids.</summary>
		/// <remarks>
		/// Which tab holds an asset is the view's to say: the strip's tabs, and the branch an entry
		/// strips under, are decided per refresh, so the marks alone cannot name them. The last
		/// refresh's view answers when the marks change between refreshes, as they do for an
		/// unlock collected while the menu is shown; every refresh answers again with its own.
		/// </remarks>
		public void ViewRefreshed(Func<IReadOnlyCollection<int>, string[]> tabsHolding)
		{
			_tabsHolding = tabsHolding;
			PublishTabs();
		}

		/// <summary>
		/// Called once a frame: collects, through <paramref name="collect"/>, what was unlocked
		/// under the shown menu since it opened, once the game has highlighted it.
		/// </summary>
		public void OnFrame(int generation, Func<string, IEnumerable<(int Id, string Category)>> collect)
		{
			if (_watch.ShouldCollect(_marks.ShownMenu is not null, generation) && _marks.ShownMenu is { } menu)
			{
				Show(menu, collect(menu));
			}
		}

		private void PublishTabs() =>
			_publishTabs(_marks.ShownMenu is not null && _tabsHolding is { } tabsHolding
				? tabsHolding(_marks.Ids())
				: Array.Empty<string>());
	}
}
