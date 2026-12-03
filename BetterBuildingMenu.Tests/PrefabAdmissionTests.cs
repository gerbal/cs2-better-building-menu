using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Domain.Enums;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>Whether an index pass lists a prefab: the chain that ran untested inside the system.</summary>
	public sealed class PrefabAdmissionTests
	{
		private static readonly PrefabAdmission.Facts Plain = new(
			FullPass: true, Blacklisted: false, PlacedInAMenu: false, IsCurrent: true, Created: false, RoadBuilderDiscarded: false);

		private static readonly PrefabAdmission.Facts Partial = Plain with { FullPass = false };

		[Fact]
		public void AnOrdinaryPrefabGoesToItsProcessor()
		{
			Assert.Equal(new PrefabAdmission.Decision(AdmissionVerdict.Admit), PrefabAdmission.BeforeProcessor(Plain));
			Assert.Equal(new PrefabAdmission.Decision(AdmissionVerdict.Admit), PrefabAdmission.BeforeProcessor(Partial));
		}

		[Fact]
		public void TheBlacklistSkipsWithoutTakingAnythingBack()
		{
			Assert.Equal(AdmissionVerdict.Skip, PrefabAdmission.BeforeProcessor(Plain with { Blacklisted = true }).Verdict);
			// Even a stale or discarded entity: the blacklist is asked first and only skips.
			Assert.Equal(AdmissionVerdict.Skip, PrefabAdmission.BeforeProcessor(Partial with { Blacklisted = true, IsCurrent = false, RoadBuilderDiscarded = true }).Verdict);
		}

		[Fact]
		public void TheBuildMenuOutranksTheBlacklist()
		{
			// Extractor Lot and Landfill Site Lot are on the blacklist and are tools the Areas and
			// Garbage menus hand the player.
			Assert.Equal(AdmissionVerdict.Admit, PrefabAdmission.BeforeProcessor(Plain with { Blacklisted = true, PlacedInAMenu = true }).Verdict);
		}

		[Fact]
		public void APartialPassTakesOutAnEntityTheGameHasReplaced()
		{
			Assert.Equal(AdmissionVerdict.Remove, PrefabAdmission.BeforeProcessor(Partial with { IsCurrent = false }).Verdict);
		}

		[Fact]
		public void AFreshlyCreatedPrefabClearsItsReplacedNamesakesOnAPartialPassOnly()
		{
			Assert.Equal(
				new PrefabAdmission.Decision(AdmissionVerdict.Admit, RemoveReplacedNamesakes: true),
				PrefabAdmission.BeforeProcessor(Partial with { Created = true }));
			Assert.False(PrefabAdmission.BeforeProcessor(Plain with { Created = true }).RemoveReplacedNamesakes);
		}

		[Fact]
		public void ARoadBuilderDiscardIsTakenOutAfterItsReplacedNamesakes()
		{
			Assert.Equal(AdmissionVerdict.Remove, PrefabAdmission.BeforeProcessor(Plain with { RoadBuilderDiscarded = true }).Verdict);
			Assert.Equal(
				new PrefabAdmission.Decision(AdmissionVerdict.Remove, RemoveReplacedNamesakes: true),
				PrefabAdmission.BeforeProcessor(Partial with { Created = true, RoadBuilderDiscarded = true }));
		}

		[Fact]
		public void NothingIsFiledThatTheProcessorDidNotClaim()
		{
			Assert.Equal(AdmissionVerdict.Skip, PrefabAdmission.AfterProcessor(false, null, placedInAMenu: true));
			Assert.Equal(AdmissionVerdict.Skip, PrefabAdmission.AfterProcessor(false, new FindItCategoryOverride(true, null, null, null), placedInAMenu: false));
		}

		[Fact]
		public void AnAuthorsExclusionTakesBackOnlyWhatNoMenuPlaces()
		{
			var excluded = new FindItCategoryOverride(Excluded: true, null, null, null);

			Assert.Equal(AdmissionVerdict.Remove, PrefabAdmission.AfterProcessor(true, excluded, placedInAMenu: false));
			Assert.Equal(AdmissionVerdict.Admit, PrefabAdmission.AfterProcessor(true, excluded, placedInAMenu: true));
			Assert.Equal(AdmissionVerdict.Admit, PrefabAdmission.AfterProcessor(true, null, placedInAMenu: false));
		}

		[Fact]
		public void AnOverrideRefilesTheEntryAndNamesItsModOnlyWhereItSaysSo()
		{
			var entry = TestPrefabs.Entry(1, PrefabCategory.Props, PrefabSubCategory.Props_Misc);
			entry.PdxModsId = "123";

			PrefabAdmission.ApplyOverride(entry, null);
			PrefabAdmission.ApplyOverride(entry, new FindItCategoryOverride(false, PrefabCategory.Networks, null, null));
			Assert.Equal((PrefabCategory.Props, PrefabSubCategory.Props_Misc, "123"), (entry.Category, entry.SubCategory, entry.PdxModsId));

			PrefabAdmission.ApplyOverride(entry, new FindItCategoryOverride(false, PrefabCategory.Networks, PrefabSubCategory.Networks_Paths, "456"));
			Assert.Equal((PrefabCategory.Networks, PrefabSubCategory.Networks_Paths, "456"), (entry.Category, entry.SubCategory, entry.PdxModsId));
		}
	}
}
