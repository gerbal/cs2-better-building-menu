using BetterBuildingMenu.Domain;

using System.Collections.Generic;
using System.Linq;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// Arming a card the game's pack rule cannot match keeps the player's packs (cm-cncl).
	/// </summary>
	public sealed class ArmedPackPinTests
	{
		private const int Chicago = 51013;
		private const int Hotels = 36916;
		private const int Self = 90;

		private static readonly (int Index, bool IsTheme)[] NoRequirements = System.Array.Empty<(int, bool)>();

		private static VanillaAssetFacts PackLess(bool isModAsset = false) =>
			new(null, null, hasPackBuffer: false, isModAsset: isModAsset);

		private static VanillaToolbarSelection Packs(bool vanilla = false, bool mods = false, params int[] packs) =>
			new(null, packs, vanilla, mods);

		[Fact]
		public void APackLessCardArmedUnderATickedPackIsPinned()
		{
			Assert.True(ArmedPackPin.Applies(PackLess(), Packs(packs: Chicago)));
			// Mods does not save it: a base-game asset is not a mod asset.
			Assert.True(ArmedPackPin.Applies(PackLess(), Packs(mods: true, packs: Chicago)));
		}

		[Fact]
		public void NothingIsPinnedWhereTheGameKeepsThePacksAnyway()
		{
			Assert.False(ArmedPackPin.Applies(PackLess(), Packs()));
			Assert.False(ArmedPackPin.Applies(PackLess(), Packs(vanilla: true, packs: Chicago)));
			Assert.False(ArmedPackPin.Applies(new VanillaAssetFacts(null, new[] { Chicago }, true, false), Packs(packs: Chicago)));
			Assert.False(ArmedPackPin.Applies(new VanillaAssetFacts(null, null, hasPackBuffer: true, isModAsset: false), Packs(packs: Chicago)));
		}

		[Fact]
		public void AModAssetIsNeverPinned() =>
			// A self entry points at the asset, which carries ModPrerequisiteData, so IsModAsset
			// (:1092) would read it as a mod pack and stop calling the asset a mod asset.
			Assert.False(ArmedPackPin.Applies(PackLess(isModAsset: true), Packs(packs: Chicago)));

		[Fact]
		public void OnlyALoneSelfEntryIsTheMarker()
		{
			Assert.True(ArmedPackPin.IsOwnMarker(new[] { Self }, Self));
			Assert.False(ArmedPackPin.IsOwnMarker(System.Array.Empty<int>(), Self));
			Assert.False(ArmedPackPin.IsOwnMarker(new[] { Self, Chicago }, Self));
			Assert.False(ArmedPackPin.IsOwnMarker(new[] { Chicago }, Self));
		}

		[Fact]
		public void TheIndexerReadsAMarkedAssetAsPackLess()
		{
			var facts = VanillaAssetFacts.From(NoRequirements, new[] { (Self, false) }, false, selfIndex: Self);

			Assert.False(facts.HasPackBuffer);
			Assert.Empty(facts.AssetPacks);
		}

		[Fact]
		public void TheIndexerKeepsAGenuineEmptyBuffer() =>
			Assert.True(VanillaAssetFacts.From(NoRequirements, System.Array.Empty<(int, bool)>(), false, selfIndex: Self).HasPackBuffer);

		[Fact]
		public void TheIndexerDropsOnlyTheSelfEntry()
		{
			var facts = VanillaAssetFacts.From(NoRequirements, new[] { (Self, false), (Hotels, false) }, false, selfIndex: Self);

			Assert.True(facts.HasPackBuffer);
			Assert.Equal(new[] { Hotels }, facts.AssetPacks);
		}

		// ---- The game's rule, transcribed, so a drift in it fails here and not in a city ----

		/// <summary>One AssetPackElement: the entity it names, whether that is a real pack
		/// (AssetPackData), and whether it carries ModPrerequisiteData.</summary>
		private readonly record struct PackEntry(int Pack, bool IsRealPack, bool HasModPrerequisite);

		/// <summary>ToolbarUISystem.IsModAsset, :1092-1109.</summary>
		private static bool IsModAsset(bool hasModPrerequisite, IReadOnlyList<PackEntry>? buffer) =>
			hasModPrerequisite && (buffer is null || !buffer.Any(entry => entry.HasModPrerequisite));

		/// <summary>ToolbarUISystem.IsMatchingPack, :1111-1155.</summary>
		private static bool IsMatchingPack(bool hasModPrerequisite, IReadOnlyList<PackEntry>? buffer, IReadOnlyList<int> packs, bool vanilla, bool mods)
		{
			var flag = packs.Count > 0 || vanilla || mods;

			if (IsModAsset(hasModPrerequisite, buffer))
			{
				return mods || !flag;
			}

			if (buffer is null)
			{
				return vanilla || !flag;
			}

			if (packs.Count == 0)
			{
				return !flag;
			}

			var flag2 = false;

			foreach (var entry in buffer)
			{
				foreach (var pack in packs)
				{
					if (entry.Pack == pack)
					{
						return true;
					}

					if (entry.IsRealPack)
					{
						flag2 = true;
					}
				}
			}

			return !flag2;
		}

		/// <summary>SelectAsset's pack branch, :836-841, with FilterPacksByAsset :1454-1486: the
		/// packs kept are the real packs the asset carries.</summary>
		private static int[] PacksAfterArming(bool hasModPrerequisite, IReadOnlyList<PackEntry>? buffer, int[] packs, bool vanilla, bool mods) =>
			IsMatchingPack(hasModPrerequisite, buffer, packs, vanilla, mods)
				? packs
				: (buffer ?? new List<PackEntry>()).Where(entry => entry.IsRealPack).Select(entry => entry.Pack).ToArray();

		[Fact]
		public void TheGameDropsThePacksForAnUnmarkedPackLessCard() =>
			Assert.Empty(PacksAfterArming(false, null, new[] { Chicago }, false, false));

		[Fact]
		public void TheGameKeepsThePacksForAMarkedOne() =>
			Assert.Equal(new[] { Chicago }, PacksAfterArming(false, new[] { new PackEntry(Self, false, false) }, new[] { Chicago }, false, false));

		[Fact]
		public void AMarkerLeftWhereThePinNoLongerAppliesMakesTheGameWorse()
		{
			// Review of the first cut: the marker was decided once, when the card was armed. Untick the
			// pack (the game re-arms the same card) and tick Base game, and the marked card fails the
			// rule an unmarked one passes, so the game swapped it for another.
			var marked = new[] { new PackEntry(Self, false, false) };

			Assert.True(IsMatchingPack(false, null, System.Array.Empty<int>(), vanilla: true, mods: false));
			Assert.False(IsMatchingPack(false, marked, System.Array.Empty<int>(), vanilla: true, mods: false));
		}

		[Fact]
		public void ReleasingWhereThePinDoesNotApplyNeverBringsBackADrop()
		{
			// Why the marker may follow Applies every frame: wherever it does not apply, the
			// unmarked card already keeps the packs.
			foreach (var packs in new[] { System.Array.Empty<int>(), new[] { Chicago }, new[] { Chicago, Hotels } })
			foreach (var vanilla in new[] { false, true })
			foreach (var mods in new[] { false, true })
			{
				var selection = new VanillaToolbarSelection(null, packs, vanilla, mods);

				if (!ArmedPackPin.Applies(PackLess(), selection))
				{
					Assert.Equal(packs, PacksAfterArming(false, null, packs, vanilla, mods));
				}
			}
		}

		[Fact]
		public void ACardPutBackAfterAContentWriteNeverCostsThePacks()
		{
			// cm-tzku: the guard re-arms the card BBM had armed when a Content write swapped it, and
			// that re-arm runs the game's SelectAsset, marker included where the pin applies.
			var buffers = new (string Name, PackEntry[]? Entries)[]
			{
				("none", null),
				("empty", System.Array.Empty<PackEntry>()),
				("other pack", new[] { new PackEntry(Hotels, true, false) }),
				("ticked pack", new[] { new PackEntry(Chicago, true, false) }),
			};

			foreach (var packs in new[] { System.Array.Empty<int>(), new[] { Chicago } })
			foreach (var vanilla in new[] { false, true })
			foreach (var mods in new[] { false, true })
			foreach (var modAsset in new[] { false, true })
			foreach (var (name, entries) in buffers)
			{
				var facts = VanillaAssetFacts.From(
					NoRequirements,
					entries?.Select(entry => (entry.Pack, entry.HasModPrerequisite)).ToArray(),
					modAsset);
				var selection = new VanillaToolbarSelection(null, packs, vanilla, mods);

				if (!ContentToggleGuard.KeepsCard(shownAfter: true, facts, selection))
				{
					continue;
				}

				var marked = ArmedPackPin.Applies(facts, selection) ? new[] { new PackEntry(Self, false, modAsset) } : entries;

				Assert.True(
					PacksAfterArming(modAsset, marked, packs, vanilla, mods).SequenceEqual(packs),
					$"packs={packs.Length} vanilla={vanilla} mods={mods} mod={modAsset} buffer={name}");
			}
		}

		[Fact]
		public void ACardIsPutBackWhereverArmingItCostsNoPacks()
		{
			// A pack-less card shown through a DLC tick, then Mods ticked: the game's rule fails it, but
			// cutting the packs to the card's own leaves them as they were, so dropping it took a card
			// the rail still shows for nothing. The empty buffer is left out: the rail's own rule hides
			// it under a ticked pack, where only IsMatchingPack's !flag2 branch passes it.
			var buffers = new (string Name, PackEntry[]? Entries)[]
			{
				("none", null),
				("other pack", new[] { new PackEntry(Hotels, true, false) }),
				("ticked pack", new[] { new PackEntry(Chicago, true, false) }),
			};

			foreach (var packs in new[] { System.Array.Empty<int>(), new[] { Chicago } })
			foreach (var vanilla in new[] { false, true })
			foreach (var mods in new[] { false, true })
			foreach (var modAsset in new[] { false, true })
			foreach (var (name, entries) in buffers)
			{
				var facts = VanillaAssetFacts.From(
					NoRequirements,
					entries?.Select(entry => (entry.Pack, entry.HasModPrerequisite)).ToArray(),
					modAsset);
				var selection = new VanillaToolbarSelection(null, packs, vanilla, mods);
				var marked = ArmedPackPin.Applies(facts, selection) ? new[] { new PackEntry(Self, false, modAsset) } : entries;

				if (PacksAfterArming(modAsset, marked, packs, vanilla, mods).SequenceEqual(packs))
				{
					Assert.True(
						ContentToggleGuard.KeepsCard(shownAfter: true, facts, selection),
						$"packs={packs.Length} vanilla={vanilla} mods={mods} mod={modAsset} buffer={name}");
				}
			}
		}

		[Fact]
		public void ThePinAppliesExactlyWhereItTurnsADropIntoAKeep()
		{
			var buffers = new (string Name, PackEntry[]? Entries)[]
			{
				("none", null),
				("empty", System.Array.Empty<PackEntry>()),
				("other pack", new[] { new PackEntry(Hotels, true, false) }),
				("ticked pack", new[] { new PackEntry(Chicago, true, false) }),
			};

			foreach (var packs in new[] { System.Array.Empty<int>(), new[] { Chicago } })
			foreach (var vanilla in new[] { false, true })
			foreach (var mods in new[] { false, true })
			foreach (var modAsset in new[] { false, true })
			foreach (var (name, entries) in buffers)
			{
				var facts = VanillaAssetFacts.From(
					NoRequirements,
					entries?.Select(entry => (entry.Pack, entry.HasModPrerequisite)).ToArray(),
					modAsset);
				var applies = ArmedPackPin.Applies(facts, new VanillaToolbarSelection(null, packs, vanilla, mods));

				// The marker is the asset itself, so it carries the asset's own ModPrerequisiteData.
				var marked = applies ? new[] { new PackEntry(Self, false, modAsset) } : entries;
				var drops = !PacksAfterArming(modAsset, entries, packs, vanilla, mods).SequenceEqual(packs);
				var keepsMarked = PacksAfterArming(modAsset, marked, packs, vanilla, mods).SequenceEqual(packs);

				var label = $"packs={packs.Length} vanilla={vanilla} mods={mods} mod={modAsset} buffer={name}";

				// Every pin turns a drop into a keep.
				if (applies)
				{
					Assert.True(drops && keepsMarked, label);
				}

				// And every drop a self entry could fix is pinned, mod assets apart (excluded on purpose).
				var fixable = drops && PacksAfterArming(modAsset, new[] { new PackEntry(Self, false, modAsset) }, packs, vanilla, mods).SequenceEqual(packs);
				if (fixable && entries is null && !modAsset)
				{
					Assert.True(applies, label);
				}
			}
		}
	}
}
