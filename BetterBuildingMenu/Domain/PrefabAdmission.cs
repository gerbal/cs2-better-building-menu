namespace BetterBuildingMenu.Domain
{
	/// <summary>What an index pass does with one prefab a processor's query returned.</summary>
	public enum AdmissionVerdict
	{
		/// <summary>Leave the index as it is: not ours to list, and nothing of ours to take back.</summary>
		Skip,

		/// <summary>Take out whatever the index holds for this entity, and go no further.</summary>
		Remove,

		/// <summary>Go on: ask the processor, or file the entry it made.</summary>
		Admit,
	}

	/// <summary>
	/// Whether an index pass lists a prefab, decided from facts the pass reads off the game.
	/// </summary>
	/// <remarks>
	/// Two halves, because the processor runs between them and only the system can run it.
	/// <see cref="BeforeProcessor"/> answers from what the game says about the entity;
	/// <see cref="AfterProcessor"/> from what the processor and the asset's author said. The
	/// order of the rules is the order the pass runs them in, and it matters: the blacklist is
	/// asked first and only takes nothing back, while a replaced entity, a Road Builder discard
	/// and an author's exclusion each remove what an earlier pass indexed.
	/// </remarks>
	public static class PrefabAdmission
	{
		/// <summary>The facts the first half reads.</summary>
		/// <param name="FullPass">A full pass builds a new index; a partial one edits the published one.</param>
		/// <param name="Blacklisted">The prefab's name is on the blacklist.</param>
		/// <param name="PlacedInAMenu">The game offers it in one of its build menus.</param>
		/// <param name="IsCurrent">The game still maps the prefab to this entity.</param>
		/// <param name="Created">The entity carries Created: the game made it this frame.</param>
		/// <param name="RoadBuilderDiscarded">Road Builder has discarded the road this entity was.</param>
		public readonly record struct Facts(
			bool FullPass,
			bool Blacklisted,
			bool PlacedInAMenu,
			bool IsCurrent,
			bool Created,
			bool RoadBuilderDiscarded);

		/// <summary>The first half's answer.</summary>
		/// <param name="RemoveReplacedNamesakes">Before going on, take out every namesake entry whose
		/// prefab the game has moved to another entity: a recreated prefab's old entries.</param>
		public readonly record struct Decision(AdmissionVerdict Verdict, bool RemoveReplacedNamesakes = false);

		/// <summary>Whether to ask the processor about this entity at all.</summary>
		public static Decision BeforeProcessor(Facts facts)
		{
			// The blacklist is a list of names written for a flat asset browser. It cannot outrank
			// the build menu: Extractor Lot and Landfill Site Lot are on it and are also tools the
			// Areas and Garbage menus hand the player.
			if (facts.Blacklisted && !facts.PlacedInAMenu)
			{
				return new(AdmissionVerdict.Skip);
			}

			// An entity the game has already replaced, as when it creates and recreates a prefab
			// in one frame, is stale whatever its tags. Only a partial pass can meet one: a full
			// pass reads the entities as they are.
			if (!facts.FullPass && !facts.IsCurrent)
			{
				return new(AdmissionVerdict.Remove);
			}

			// A recreated prefab's old entries: every namesake the game has replaced. A namesake
			// of another type is live, and so is the entry an earlier processor just filed for
			// this entity. Taken out before the discard below, which takes out this entity only.
			var namesakes = !facts.FullPass && facts.Created;

			return facts.RoadBuilderDiscarded
				? new(AdmissionVerdict.Remove, namesakes)
				: new(AdmissionVerdict.Admit, namesakes);
		}

		/// <summary>Whether to file the entry the processor made.</summary>
		/// <param name="processorMadeAnEntry">The processor claimed the prefab.</param>
		/// <param name="authorOverride">The asset's editor category override, if it has one.</param>
		/// <param name="placedInAMenu">The game offers it in one of its build menus.</param>
		public static AdmissionVerdict AfterProcessor(
			bool processorMadeAnEntry,
			FindItCategoryOverride? authorOverride,
			bool placedInAMenu)
		{
			if (!processorMadeAnEntry)
			{
				return AdmissionVerdict.Skip;
			}

			// An author's exclusion is honoured only for assets the game does not itself place in
			// a menu. Removed as well as skipped, so a partial pass drops what an earlier pass indexed.
			return authorOverride is { Excluded: true } && !placedInAMenu
				? AdmissionVerdict.Remove
				: AdmissionVerdict.Admit;
		}

		/// <summary>An admitted entry, refiled where the author's override says.</summary>
		public static void ApplyOverride(PrefabIndex entry, FindItCategoryOverride? authorOverride)
		{
			if (authorOverride is not { } chosen)
			{
				return;
			}

			if (chosen is { Category: { } category, SubCategory: { } subCategory })
			{
				entry.Category = category;
				entry.SubCategory = subCategory;
			}

			if (chosen.PdxModsId is not null)
			{
				entry.PdxModsId = chosen.PdxModsId;
			}
		}
	}
}
