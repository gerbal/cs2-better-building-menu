using BetterBuildingMenu.Domain;

using System.Collections.Generic;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// SelectAsset cuts the toolbar's packs and themes to an asset's own by editing its lists, and
	/// their bindings compare by reference, so nothing downstream hears unless BBM pushes them.
	/// </summary>
	public sealed class InPlaceRewriteTests
	{
		[Fact]
		public void TheSameListWithOtherContentsWasRewrittenInPlace()
		{
			var list = new List<int> { 4211, 4212 };
			var before = list.ToArray();
			list.Clear();
			list.Add(36916);

			Assert.True(InPlaceRewrite.Happened(list, before, list, list));
		}

		[Fact]
		public void EmptiedInPlaceCounts()
		{
			var list = new List<int> { 4211 };
			var before = list.ToArray();
			list.Clear();

			Assert.True(InPlaceRewrite.Happened(list, before, list, list));
		}

		[Fact]
		public void TheSameContentsAreNoRewrite()
		{
			var list = new List<int> { 4211 };

			Assert.False(InPlaceRewrite.Happened(list, list.ToArray(), list, list));
		}

		[Fact]
		public void ANewListIsTheBindingsOwnToPush()
		{
			var before = new List<int> { 4211 };
			var after = new List<int> { 36916 };

			Assert.False(InPlaceRewrite.Happened(before, before.ToArray(), after, after));
			Assert.False(InPlaceRewrite.Happened(null, System.Array.Empty<int>(), after, after));
		}
	}
}
