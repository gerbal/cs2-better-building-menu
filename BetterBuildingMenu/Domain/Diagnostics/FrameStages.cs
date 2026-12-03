using System;
using System.Collections.Generic;

namespace BetterBuildingMenu.Domain
{
	/// <summary>The per-frame work of a UI system, in order, each stage on its own.</summary>
	/// <remarks>
	/// The game's UpdateSystem reports an exception out of a system's OnUpdate as a critical
	/// error, every frame it recurs, and nothing after the throw runs, the binding flush
	/// included. Here a stage that throws is reported once by name and skipped for that frame,
	/// and the stages after it still run. The delegates are made once, when a stage is added,
	/// so a frame allocates nothing.
	/// </remarks>
	public sealed class FrameStages
	{
		private readonly List<(string Name, Action Run)> _stages = new();
		private readonly LogOnce _reported = new();
		private readonly Action<string, Exception> _report;

		public FrameStages(Action<string, Exception> report)
		{
			_report = report;
		}

		public void Add(string name, Action run) => _stages.Add((name, run));

		public void RunAll()
		{
			for (var i = 0; i < _stages.Count; i++)
			{
				var stage = _stages[i];

				try
				{
					stage.Run();
				}
				catch (Exception ex)
				{
					if (_reported.IsFirst(stage.Name))
					{
						_report(stage.Name, ex);
					}
				}
			}
		}
	}
}
