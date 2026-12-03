using BetterBuildingMenu.Domain;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// What the asset menu publishes of its unlock marks, and when: on a menu shown, on an unlock
	/// collected while it is shown (cm-2aw3), and on every catalog refresh.
	/// </summary>
	public sealed class UnlockMarkPublisherTests
	{
		private sealed class Published
		{
			public int[]? Ids;
			public string[]? Categories;
			public string[]? Tabs;
			public readonly List<string> Collected = new();
		}

		private static (UnlockMarkPublisher Publisher, Published Out) Make()
		{
			var published = new Published();
			var publisher = new UnlockMarkPublisher(
				ids => published.Ids = ids,
				categories => published.Categories = categories,
				tabs => published.Tabs = tabs);

			return (publisher, published);
		}

		/// <summary>A collection that finds <paramref name="found"/> under whatever menu it is asked about.</summary>
		private static Func<string, IEnumerable<(int Id, string Category)>> Finding(Published published, params (int Id, string Category)[] found) =>
			menu =>
			{
				published.Collected.Add(menu);
				return found;
			};

		/// <summary>Every marked asset sits under a tab named after its id, so a test can see the
		/// tabs were asked of the view.</summary>
		private static string[] TabPerId(IReadOnlyCollection<int> ids) =>
			ids.Select(id => $"tab{id}").ToArray();

		[Fact]
		public void AnUnlockWhileAMenuIsShownIsPublishedWithItsTabOnTheFrameAfter()
		{
			var (publisher, published) = Make();
			publisher.Show("Education");
			publisher.ViewRefreshed(TabPerId);
			publisher.OnFrame(1, Finding(published));
			publisher.OnFrame(1, Finding(published));

			// The unlock's frame: the game has only queued its highlights.
			publisher.OnFrame(2, Finding(published, (5, "EducationEducation")));
			Assert.Empty(published.Collected);

			publisher.OnFrame(2, Finding(published, (5, "EducationEducation")));

			Assert.Equal(new[] { "Education" }, published.Collected);
			Assert.Equal(new[] { 5 }, published.Ids);
			Assert.Equal(new[] { "EducationEducation" }, published.Categories);
			Assert.Equal(new[] { "tab5" }, published.Tabs);
		}

		[Fact]
		public void NoMenuShownCollectsNothing()
		{
			var (publisher, published) = Make();
			publisher.OnFrame(1, Finding(published));
			publisher.OnFrame(2, Finding(published, (5, "EducationEducation")));
			publisher.OnFrame(2, Finding(published, (5, "EducationEducation")));

			Assert.Empty(published.Collected);
			Assert.Null(published.Ids);
		}

		[Fact]
		public void ShowingAMenuPublishesWhatItsOpenFound()
		{
			var (publisher, published) = Make();
			publisher.ViewRefreshed(TabPerId);

			publisher.Show("Education", new[] { (3, "EducationEducation") });

			Assert.Equal(new[] { 3 }, published.Ids);
			Assert.Equal(new[] { "EducationEducation" }, published.Categories);
			Assert.Equal(new[] { "tab3" }, published.Tabs);
		}

		[Fact]
		public void ARefreshRepublishesTheTabsFromItsOwnView()
		{
			var (publisher, published) = Make();
			publisher.Show("Education", new[] { (3, "EducationEducation") });

			publisher.ViewRefreshed(ids => new[] { "fresh" });

			Assert.Equal(new[] { "fresh" }, published.Tabs);
		}

		[Fact]
		public void LeavingTheMenuPublishesNoMarks()
		{
			var (publisher, published) = Make();
			publisher.ViewRefreshed(TabPerId);
			publisher.Show("Education", new[] { (3, "EducationEducation") });

			publisher.Show(null);

			Assert.Null(publisher.ShownMenu);
			Assert.Empty(published.Ids!);
			Assert.Empty(published.Categories!);
			Assert.Empty(published.Tabs!);
		}

		[Fact]
		public void TheUiSystemCollectsUnlocksEveryFrame()
		{
			// The collection only runs if a frame stage calls it; the publisher's tests cannot see
			// the stage go missing, and nothing else would.
			var source = File.ReadAllText(Path.Combine(TestPaths.RepoRoot(), "BetterBuildingMenu", "Systems", "BuildingMenuUISystem.cs"));
			var start = source.IndexOf("private FrameStages CreateFrameStages(", StringComparison.Ordinal);
			Assert.True(start >= 0, "CreateFrameStages is not in BuildingMenuUISystem.cs");
			var body = source.Substring(start, source.IndexOf("\n\t\t}", start, StringComparison.Ordinal) - start);

			Assert.Matches(new Regex(@"frame\.Add\(""unlock marks"",[^\n]*_unlockMarkPublisher\.OnFrame\("), body);
		}
	}
}
