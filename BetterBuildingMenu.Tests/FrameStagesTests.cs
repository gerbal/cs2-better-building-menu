using BetterBuildingMenu.Domain;

using System;
using System.Collections.Generic;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// The per-frame work of a UI system, run so one failing stage costs only itself.
	/// </summary>
	/// <remarks>
	/// The game's UpdateSystem reports any exception out of a system's OnUpdate as a
	/// critical error, every frame it recurs, and the rest of that OnUpdate never runs,
	/// including the binding flush.
	/// </remarks>
	public sealed class FrameStagesTests
	{
		[Fact]
		public void RunsEveryStageWhenOneThrows()
		{
			var ran = new List<string>();
			var stages = new FrameStages((_, _) => { });
			stages.Add("first", () => ran.Add("first"));
			stages.Add("broken", () => throw new InvalidOperationException("boom"));
			stages.Add("last", () => ran.Add("last"));

			stages.RunAll();

			Assert.Equal(new[] { "first", "last" }, ran);
		}

		[Fact]
		public void ReportsAFailingStageOnceAcrossFrames()
		{
			var reports = new List<(string Stage, string Message)>();
			var stages = new FrameStages((stage, ex) => reports.Add((stage, ex.Message)));
			stages.Add("broken", () => throw new InvalidOperationException("boom"));

			stages.RunAll();
			stages.RunAll();
			stages.RunAll();

			Assert.Equal(new[] { ("broken", "boom") }, reports);
		}

		[Fact]
		public void ReportsEachFailingStageSeparately()
		{
			var reports = new List<string>();
			var stages = new FrameStages((stage, _) => reports.Add(stage));
			stages.Add("one", () => throw new InvalidOperationException());
			stages.Add("two", () => throw new ArgumentException());

			stages.RunAll();
			stages.RunAll();

			Assert.Equal(new[] { "one", "two" }, reports);
		}

		[Fact]
		public void AStageAddedLaterRunsInOrder()
		{
			// Bindings register their flush as they are created, after the first frame can run.
			var ran = new List<int>();
			var stages = new FrameStages((_, _) => { });
			stages.Add("a", () => ran.Add(1));
			stages.RunAll();
			stages.Add("b", () => ran.Add(2));

			stages.RunAll();

			Assert.Equal(new[] { 1, 1, 2 }, ran);
		}
	}
}
