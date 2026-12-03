using BetterBuildingMenu.Domain;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>The "new" marks the asset menu draws in place of the game's unlock highlights.</summary>
	public sealed class UnlockMarksTests
	{
		private static UnlockMarks InHealthcare()
		{
			var marks = new UnlockMarks();
			marks.Show("Healthcare");
			marks.Add("Healthcare", new[] { (12, "HealthcareHealth"), (3, "HealthcareDeath"), (7, "HealthcareHealth") });
			return marks;
		}

		[Fact]
		public void TheMarksHandedOverAreDrawnWithTheirCategoriesTabs()
		{
			var marks = InHealthcare();

			Assert.Equal(new[] { 3, 7, 12 }, marks.Ids());
			Assert.Equal(new[] { "HealthcareDeath", "HealthcareHealth" }, marks.ShownCategories());
		}

		[Fact]
		public void TheyLastWhileThePlayerStaysInTheMenu()
		{
			var marks = InHealthcare();

			// A reopen, a refresh or a tab change re-applies the same menu.
			marks.Show("Healthcare");
			marks.Add("Healthcare", new (int, string)[0]);

			Assert.Equal(new[] { 3, 7, 12 }, marks.Ids());
		}

		[Fact]
		public void LeavingTheMenuRetiresThem()
		{
			var closed = InHealthcare();
			closed.Show(null);
			Assert.Empty(closed.Ids());
			Assert.Empty(closed.ShownCategories());

			var moved = InHealthcare();
			moved.Show("Roads");
			Assert.Empty(moved.Ids());
		}

		[Fact]
		public void AnotherMenusMarksArriveWithoutRetiringTheShownOnes()
		{
			var marks = InHealthcare();
			marks.Add("Roads", new[] { (40, "RoadsSmallRoads") });

			Assert.Equal(new[] { 3, 7, 12, 40 }, marks.Ids());
			// The strip shows the shown menu's tabs only.
			Assert.Equal(new[] { "HealthcareDeath", "HealthcareHealth" }, marks.ShownCategories());
		}

		[Fact]
		public void TheVersionMovesOnlyOnAChange()
		{
			var marks = InHealthcare();
			var version = marks.Version;

			marks.Show("Healthcare");
			marks.Add("Healthcare", new[] { (12, "HealthcareHealth") });
			Assert.Equal(version, marks.Version);

			marks.Add("Healthcare", new[] { (13, "HealthcareHealth") });
			Assert.NotEqual(version, marks.Version);

			version = marks.Version;
			marks.Show(null);
			Assert.NotEqual(version, marks.Version);
		}

		[Fact]
		public void AnAssetWithNoCategoryIsMarkedButNamesNoTab()
		{
			var marks = new UnlockMarks();
			marks.Show("Landscaping");
			marks.Add("Landscaping", new[] { (5, "") });

			Assert.Equal(new[] { 5 }, marks.Ids());
			Assert.Empty(marks.ShownCategories());
		}

		[Fact]
		public void NothingIsHeldForNoMenu()
		{
			var marks = new UnlockMarks();
			marks.Add("", new[] { (5, "X") });

			Assert.Empty(marks.Ids());
		}
	}
}
