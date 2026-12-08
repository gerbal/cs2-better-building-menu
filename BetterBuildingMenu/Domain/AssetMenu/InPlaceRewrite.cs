using System.Collections.Generic;

namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// Whether a list was edited in place: the same instance, with other contents.
	/// </summary>
	/// <remarks>
	/// The game's toolbar keeps its selected packs and themes in lists its bindings compare by
	/// reference, so an edit in place is one its bindings never push, and nothing downstream hears.
	/// A new instance is the binding's own business: it pushes that itself.
	/// </remarks>
	public static class InPlaceRewrite
	{
		/// <param name="before">The list read before, or null.</param>
		/// <param name="contentsBefore">Its contents then, copied.</param>
		/// <param name="after">The list read after, or null.</param>
		/// <param name="contentsAfter">Its contents now.</param>
		public static bool Happened<T>(object? before, IReadOnlyList<T> contentsBefore, object? after, IReadOnlyList<T> contentsAfter)
		{
			if (before is null || !ReferenceEquals(before, after))
			{
				return false;
			}

			if (contentsBefore.Count != contentsAfter.Count)
			{
				return true;
			}

			var comparer = EqualityComparer<T>.Default;

			for (var i = 0; i < contentsBefore.Count; i++)
			{
				if (!comparer.Equals(contentsBefore[i], contentsAfter[i]))
				{
					return true;
				}
			}

			return false;
		}
	}
}
