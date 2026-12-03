using BetterBuildingMenu.Domain;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// The speed a player is told is the one on the game's signs, which is half
	/// what the prefab is authored with. The component the index reads holds the
	/// authored km/h divided by 3.6 (NetInitializeSystem), and the game picks a
	/// sign whose TrafficSignData.m_SpeedLimit is nearest that authored km/h.
	/// Read live on 1.7 (2026-12-03): the sign painted 40 is authored 80, the
	/// one painted 120 is authored 240, and every EU sign from 30 to 120 is half
	/// its m_SpeedLimit.
	/// </summary>
	public sealed class SpeedLimitTests
	{
		[Fact]
		public void ASmallRoadReadsLikeItsSign()
		{
			// Small Road: RoadData 22.22 m/s, authored 80, signed 40.
			Assert.Equal(40f, SpeedLimit.KilometresPerHour(80f / 3.6f), 3);
		}

		[Fact]
		public void AHighwayReadsLikeTheGamesLargestSign()
		{
			// Highway: RoadData 66.67 m/s, authored 240, signed 120. Reported as
			// 240 km/h before this was fixed.
			Assert.Equal(120f, SpeedLimit.KilometresPerHour(240f / 3.6f), 3);
		}

		[Fact]
		public void EveryNetworkTypeUsesTheSameScale()
		{
			// Tracks have no signs, but the authored values only make sense halved:
			// a tram authored 160 and a train 320.
			Assert.Equal(80f, SpeedLimit.KilometresPerHour(160f / 3.6f), 3);
			Assert.Equal(160f, SpeedLimit.KilometresPerHour(320f / 3.6f), 3);
		}
	}
}
