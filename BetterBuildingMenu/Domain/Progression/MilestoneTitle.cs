using System.Globalization;

namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// A milestone's label, number and name together, as the game's own unlock
	/// requirement writes it.
	/// </summary>
	/// <remarks>
	/// Vanilla's locked-asset requirement uses Progression.MILESTONE_UNLOCK_REQUIREMENT,
	/// "Milestone {INDEX}: {NAME}" in English. The HUD and the milestone screen count
	/// by the number, so a bare name like "Grand Village" left the player to work out
	/// how far off it was.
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
	}
}
