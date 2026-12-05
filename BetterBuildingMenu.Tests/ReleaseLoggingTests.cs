using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// Holds a release's log to what the owner asked for: extremely minimal. Info reaches every
	/// player's log, so a new Info line is a line in thousands of files; diagnostics go to Debug,
	/// which a development build turns on.
	/// </summary>
	public sealed class ReleaseLoggingTests
	{
		// The only Info lines a release writes: one at load, and one summary per full index pass.
		private static readonly string[] Allowed =
		{
			"Mod.cs: Log.Info(nameof(OnLoad));",
			"Systems/PrefabIndexingSystem.cs: Mod.Log.Info(summary);",
		};

		private static string ModSourceRoot([CallerFilePath] string testFile = "") =>
			Path.GetFullPath(Path.Combine(Path.GetDirectoryName(testFile)!, "..", "BetterBuildingMenu"));

		[Fact]
		public void LogsAtInfoOnlyAtLoadAndOncePerFullPass()
		{
			var root = ModSourceRoot();
			var calls = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
				.Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
					&& !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
				.SelectMany(path => File.ReadLines(path)
					.Where(line => Regex.IsMatch(line, @"\bLog\.Info(Format)?\s*\("))
					.Select(line => $"{Path.GetRelativePath(root, path).Replace('\\', '/')}: {line.Trim()}"))
				.OrderBy(call => call)
				.ToArray();

			Assert.Equal(Allowed.OrderBy(call => call), calls);
		}

		[Fact]
		public void TheIndexPassLogsNoLinePerPrefabAtDebug()
		{
			// cm-7bcu. A full pass visits every prefab once per processor whose query takes it,
			// 30,000 and more, so a Debug line each was 40,000-66,000 lines a load wherever Debug
			// was on, and a pass several times slower. Per-prefab traces go to Verbose; the
			// bridge line is one per bridge net, which is what it checks.
			// Every part of the system, and a call split over lines up to its closing ");".
			var perPrefab = Directory.EnumerateFiles(Path.Combine(ModSourceRoot(), "Systems"), "PrefabIndexingSystem*.cs")
				.SelectMany(path => Regex.Matches(File.ReadAllText(path), @"\bLog\.(Debug|Info)(Format)?\s*\((?:(?!\);).)*?prefab\.name(?:(?!\);).)*\);", RegexOptions.Singleline)
					.Select(match => $"{Path.GetFileName(path)}: {Regex.Replace(match.Value, @"\s+", " ")}"))
				.Where(call => !call.Contains("[BRIDGE-NET]"))
				.ToArray();

			Assert.Empty(perPrefab);
		}
	}
}
