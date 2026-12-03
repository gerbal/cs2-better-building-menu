namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// When to look again for the game's unlock highlights under the menu the asset menu shows.
	/// </summary>
	/// <remarks>
	/// Opening a menu collects its highlights once (<see cref="UnlockMarks"/>), so an unlock that
	/// lands during the visit would otherwise go unmarked, and the game could drop its highlight
	/// on the category the toolbar still has selected before the player ever saw it. An unlock
	/// moves the indexer's generation, but in the frame the game only queues its highlights:
	/// UIHighlightSystem adds them through the EndFrameBarrier, which plays back at the start of
	/// the next frame. So a move owes one look on the frame after it, not in it. Looking again
	/// cannot re-mark what the player has seen, because a look removes every highlight it takes.
	/// </remarks>
	public sealed class UnlockHighlightWatch
	{
		private int? _seen;
		private bool _owed;

		/// <summary>Called once a frame: whether to collect the shown menu's highlights now.</summary>
		/// <remarks>
		/// A move with no menu shown is still owed, so a menu opened in the unlock's own frame,
		/// whose open collected before the highlights landed, looks again on the next.
		/// </remarks>
		public bool ShouldCollect(bool menuShown, int generation)
		{
			var due = _owed && menuShown;

			_owed = _seen is { } seen && seen != generation;
			_seen = generation;

			return due;
		}
	}
}
