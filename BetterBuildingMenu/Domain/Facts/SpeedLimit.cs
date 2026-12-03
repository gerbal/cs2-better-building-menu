namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// A network's speed limit as the player is told it: the number on the
	/// game's speed signs.
	/// </summary>
	/// <remarks>
	/// A RoadPrefab is authored in km/h at twice the speed it is signed for, and
	/// vehicles drive at the authored value. The component the index reads holds
	/// metres per second, written by NetInitializeSystem as authored / 3.6. The
	/// game then picks the sign whose TrafficSignData.m_SpeedLimit is nearest the
	/// authored km/h, and every sign is authored at twice the number painted on
	/// it: EU_Speedlimit40 carries 80, EU_Speedlimit120 carries 240 (read live on
	/// 1.7, 2026-12-03). So a Small Road, authored 80, is signed 40. No vanilla UI
	/// prints a speed limit, so the sign is the only reading a player has.
	/// Tracks, paths, waterways and taxiways have no signs. They use the same
	/// scale: a tram is authored 160 and a train 320.
	/// </remarks>
	public static class SpeedLimit
	{
		private const float SecondsPerHourOverMetresPerKilometre = 3.6f;

		/// <summary>How much faster the game authors a speed than it signs it.</summary>
		private const float AuthoredOverSigned = 2f;

		public static float KilometresPerHour(float metresPerSecond)
		{
			return metresPerSecond * SecondsPerHourOverMetresPerKilometre / AuthoredOverSigned;
		}
	}
}
