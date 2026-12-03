using BetterBuildingMenu.Domain;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// A milestone is named the way the game's own unlock requirement names it:
	/// Progression.MILESTONE_UNLOCK_REQUIREMENT, "Milestone {INDEX}: {NAME}" in
	/// English, so the number the HUD and the milestone screen count by is there
	/// beside the name.
	/// </summary>
	public sealed class MilestoneTitleTests
	{
		private const string English = "Milestone {INDEX}: {NAME}";

		[Fact]
		public void TheNumberLeadsTheNameAsTheGameWritesIt()
		{
			Assert.Equal("Milestone 1: Tiny Village", MilestoneTitle.Of(1, "Tiny Village", English));
			Assert.Equal("Milestone 20: Megalopolis", MilestoneTitle.Of(20, "Megalopolis", English));
		}

		[Fact]
		public void AnotherLanguageKeepsItsOwnWordOrder()
		{
			Assert.Equal("Meilenstein 3: Großes Dorf", MilestoneTitle.Of(3, "Großes Dorf", "Meilenstein {INDEX}: {NAME}"));
			Assert.Equal("Großes Dorf (3)", MilestoneTitle.Of(3, "Großes Dorf", "{NAME} ({INDEX})"));
		}

		[Fact]
		public void TheEnglishTemplateStandsInWhenTheGameHasNone()
		{
			Assert.Equal("Milestone 2: Small Village", MilestoneTitle.Of(2, "Small Village", null));
		}

		[Fact]
		public void ATemplateThatDropsTheNameIsNotUsed()
		{
			// A translation without {NAME} would print the number alone and lose the
			// name the player knows the milestone by.
			Assert.Equal("Milestone 2: Small Village", MilestoneTitle.Of(2, "Small Village", "Etappe {INDEX}"));
		}

		[Fact]
		public void TheStartIsNotAMilestoneNumber()
		{
			// Index 0 is the city before any milestone; the game never says "Milestone 0".
			Assert.Equal("Founding", MilestoneTitle.Of(0, "Founding", English));
		}

		[Fact]
		public void EveryNameIsTitledAtItsOwnIndex()
		{
			// The UI binding is dense by index, gaps included: entry N stays milestone N.
			Assert.Equal(
				new[] { "", "Milestone 1: Tiny Village", "", "Milestone 3: Large Village" },
				MilestoneTitle.All(new[] { "", "Tiny Village", "", "Large Village" }, English));
		}

		[Fact]
		public void AHeadingPutsTheNumberWhereClippingCannotReachIt()
		{
			// A group heading is cut to its tiles' width, so one tile wide the game's
			// wording reads "MILESTONE…". Number first, the clipped form still says
			// which milestone: "1 · TINY VI…".
			Assert.Equal("1 · Tiny Village", MilestoneTitle.Heading(1, "Tiny Village"));
			Assert.Equal("From the start", MilestoneTitle.Heading(0, "From the start"));
			Assert.Equal(string.Empty, MilestoneTitle.Heading(4, string.Empty));
		}

		[Fact]
		public void NoNameStaysNoName()
		{
			// An empty name is how the index says "no milestone here"; a label made of
			// the number alone would invent one.
			Assert.Equal(string.Empty, MilestoneTitle.Of(4, string.Empty, English));
		}
	}
}
