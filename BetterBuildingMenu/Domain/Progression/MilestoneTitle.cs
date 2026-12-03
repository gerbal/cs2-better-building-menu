using System.Collections.Generic;
using System.Globalization;

namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// A milestone's label, number and name together.
	/// </summary>
	/// <remarks>
	/// The HUD and the milestone screen count by the number, so a bare name like
	/// "Grand Village" left the player to work out how far off it was. Where there is
	/// room (a hover card's Requires line) the label is worded as vanilla's own
	/// locked-asset requirement words it, Progression.MILESTONE_UNLOCK_REQUIREMENT,
	/// "Milestone {INDEX}: {NAME}" in English. A group heading is cut to its tiles'
	/// width instead, and one tile wide that wording clips to "MILESTONE…", so a
	/// heading leads with the number: <see cref="Heading"/>.
	/// </remarks>
	public static class MilestoneTitle
	{
		/// <summary>The game's key for the template.</summary>
		public const string TemplateKey = "Progression.MILESTONE_UNLOCK_REQUIREMENT";

		/// <summary>The English template, for when the game has none.</summary>
		public const string FallbackTemplate = "Milestone {INDEX}: {NAME}";

		/// <param name="index">The milestone's index; 0 is the city before any milestone.</param>
		/// <param name="name">The milestone's own name, already translated.</param>
		/// <param name="template">The game's template in the active language, or null.</param>
		public static string Of(int index, string name, string? template)
		{
			if (index <= 0 || string.IsNullOrEmpty(name))
			{
				return name;
			}

			var pattern = template is not null && template.Contains("{NAME}") ? template : FallbackTemplate;

			return pattern
				.Replace("{INDEX}", index.ToString(CultureInfo.InvariantCulture))
				.Replace("{NAME}", name);
		}

		/// <summary>Every name titled by <see cref="Of"/>, each at its own index.</summary>
		public static string[] All(IReadOnlyList<string> names, string? template)
		{
			var titles = new string[names.Count];

			for (var i = 0; i < titles.Length; i++)
			{
				titles[i] = Of(i, names[i], template);
			}

			return titles;
		}

		/// <summary>A group heading's form, number first so clipping leaves it: "1 · Tiny Village".</summary>
		public static string Heading(int index, string name) =>
			index <= 0 || string.IsNullOrEmpty(name)
				? name
				: index.ToString(CultureInfo.InvariantCulture) + " · " + name;
	}
}
