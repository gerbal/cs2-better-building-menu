using BetterBuildingMenu.Domain;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// When the asset menu looks again for the game's unlock highlights under the menu it shows:
	/// the frame after the index moves, since that is when the game's highlights land.
	/// </summary>
	public sealed class UnlockHighlightWatchTests
	{
		/// <summary>A watch that has seen <paramref name="generation"/> settle.</summary>
		private static UnlockHighlightWatch Settled(int generation)
		{
			var watch = new UnlockHighlightWatch();
			watch.ShouldCollect(menuShown: true, generation);
			watch.ShouldCollect(menuShown: true, generation);
			return watch;
		}

		[Fact]
		public void AMoveWhileAMenuIsShownIsCollectedOnTheNextFrame()
		{
			var watch = Settled(1);

			// The unlock's frame: the game has only queued its highlights.
			Assert.False(watch.ShouldCollect(menuShown: true, generation: 2));
			Assert.True(watch.ShouldCollect(menuShown: true, generation: 2));
		}

		[Fact]
		public void EachMoveIsCollectedOnce()
		{
			var watch = Settled(1);

			watch.ShouldCollect(menuShown: true, generation: 2);
			watch.ShouldCollect(menuShown: true, generation: 2);

			Assert.False(watch.ShouldCollect(menuShown: true, generation: 2));
			Assert.False(watch.ShouldCollect(menuShown: true, generation: 2));
		}

		[Fact]
		public void AnUnmovedIndexNeverAsks()
		{
			var watch = new UnlockHighlightWatch();

			// The first look only learns where the index stands.
			Assert.False(watch.ShouldCollect(menuShown: true, generation: 7));
			Assert.False(watch.ShouldCollect(menuShown: true, generation: 7));
			Assert.False(watch.ShouldCollect(menuShown: true, generation: 7));
		}

		[Fact]
		public void NothingIsCollectedWithNoMenuShown()
		{
			var watch = Settled(1);

			Assert.False(watch.ShouldCollect(menuShown: false, generation: 2));
			Assert.False(watch.ShouldCollect(menuShown: false, generation: 2));
			Assert.False(watch.ShouldCollect(menuShown: true, generation: 2));
		}

		[Fact]
		public void AMenuOpenedInTheUnlocksFrameStillCollectsWhatLandsAfter()
		{
			// The open cleared the menu before the game's highlights landed, so the next
			// frame has to look again.
			var watch = Settled(1);

			Assert.False(watch.ShouldCollect(menuShown: false, generation: 2));
			Assert.True(watch.ShouldCollect(menuShown: true, generation: 2));
		}

		[Fact]
		public void ABurstCollectsAfterEveryMove()
		{
			var watch = Settled(1);

			Assert.False(watch.ShouldCollect(menuShown: true, generation: 2));
			Assert.True(watch.ShouldCollect(menuShown: true, generation: 3));
			Assert.True(watch.ShouldCollect(menuShown: true, generation: 3));
			Assert.False(watch.ShouldCollect(menuShown: true, generation: 3));
		}
	}
}
