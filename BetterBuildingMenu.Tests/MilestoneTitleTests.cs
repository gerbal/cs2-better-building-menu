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
		public void NoNameStaysNoName()
		{
			// An empty name is how the index says "no milestone here"; a label made of
			// the number alone would invent one.
			Assert.Equal(string.Empty, MilestoneTitle.Of(4, string.Empty, English));
		}
	}
}
