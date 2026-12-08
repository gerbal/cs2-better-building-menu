using System;
using System.Collections.Generic;

namespace BetterBuildingMenu.Domain
{
	/// <summary>What the guard asks for once a Content toggle has run.</summary>
	public enum ContentToggleOutcome
	{
		/// <summary>Leave the tool as the toggle left it.</summary>
		Nothing,

		/// <summary>Put the default tool back: the toggle armed an asset where none was, or the card
		/// BBM had armed should go and the toggle armed the binding's stale pick in its place.</summary>
		Disarm,

		/// <summary>Arm <see cref="ContentToggleGuard.Card"/> again: the toggle swapped or disarmed
		/// the card BBM had armed, and the new selection still shows it.</summary>
		Rearm,
	}

	/// <summary>
	/// Undoes what the game's Base game, Mods and pack toggles arm when the Content facet drives them.
	/// </summary>
	/// <remarks>
	/// <para><c>ToolbarUISystem.SetVanillaSelected</c>, <c>SetModsSelected</c> and
	/// <c>SetSelectedAssetPacks</c> (:592-664) re-arm from the toolbar's <c>selectedAsset</c> binding:
	/// its asset if the new selection passes it, otherwise the open category's first unlocked asset,
	/// or for a pack write the category's first asset in the packs (<c>GetClosestAssetInPacks</c>).
	/// Unticking Mods with nothing armed armed Tiny Park and opened the Leisure infoview,
	/// and our prefab-changed handler read that as the player picking in vanilla's UI and closed the
	/// asset menu.</para>
	/// <para>An arm that does not go through the toolbar's <c>SelectAsset</c> never updates that
	/// binding (<c>Apply</c> writes it only with <c>updateTool</c>, :898-901), so with such a card armed
	/// the setters start from whatever the binding last held and swap or disarm the card, though
	/// vanilla keeps a card the new selection still passes (cm-tzku). The guard remembers that card and asks for it back, or, where the new selection
	/// should drop it, for nothing armed: vanilla would judge the card itself there and pick from
	/// its category, while the game's pick here came from the stale binding, which can be anything
	/// the player chose in the vanilla toolbar long before.</para>
	/// <para>The UI arms this just before it fires the game's trigger and settles it just after, in
	/// the same handler, so every handler the write sets off runs while it is armed; the next frame
	/// settles one that was not.</para>
	/// </remarks>
	public sealed class ContentToggleGuard
	{
		private bool _armed;
		private bool _hadPrefab;

		/// <summary>The card BBM had armed when the toggle ran, by prefab entity index; 0 when none.</summary>
		public int Card { get; private set; }

		/// <summary>A toggle is about to run: whether an asset was armed before it, and which card BBM
		/// had armed, if the armed asset is one.</summary>
		public void Arm(bool hadPrefab, int armedCard = 0)
		{
			_armed = true;
			_hadPrefab = hadPrefab;
			Card = hadPrefab ? armedCard : 0;
		}

		/// <summary>Whether a prefab change now is the toggle's, not the player's.</summary>
		public bool KeepsMenuOpen => _armed;

		/// <summary>Ends the guard, once the toggle has run.</summary>
		/// <param name="armedNow">The prefab entity index armed now; 0 when none.</param>
		/// <param name="keepsCard">Whether <see cref="Card"/> should stay armed under the selection
		/// the toggle made; asked when the toggle took it away, or left the tool alone. If not,
		/// nothing stays armed.</param>
		/// <param name="toolLeftAlone">The setters ran without touching the tool, as with the gamepad
		/// (<c>updateTool</c> is false): the card still armed is then no verdict on it.</param>
		public ContentToggleOutcome Settle(int armedNow, Func<int, bool> keepsCard, bool toolLeftAlone = false)
		{
			if (!_armed)
			{
				return ContentToggleOutcome.Nothing;
			}

			_armed = false;
			var card = Card;

			if (!_hadPrefab)
			{
				return armedNow != 0 ? ContentToggleOutcome.Disarm : ContentToggleOutcome.Nothing;
			}

			// An asset vanilla's own UI armed: the binding names it, so the game judged it as vanilla
			// does. Off the gamepad, the card still armed is one the game's own rule kept.
			if (card == 0 || (armedNow == card && !toolLeftAlone))
			{
				return ContentToggleOutcome.Nothing;
			}

			if (armedNow == card)
			{
				return keepsCard(card) ? ContentToggleOutcome.Nothing : ContentToggleOutcome.Disarm;
			}

			return keepsCard(card) ? ContentToggleOutcome.Rearm : ContentToggleOutcome.Disarm;
		}

		/// <summary>
		/// Whether the card BBM had armed should stay armed under the selection a Content write made.
		/// </summary>
		/// <remarks>
		/// Only where the rail still shows it, and only where arming it keeps the packs: the game's
		/// <c>SelectAsset</c> keeps them where <c>IsMatchingPack</c> passes the card or
		/// <see cref="ArmedPackPin"/> marks it, and otherwise cuts them to the card's own, which changes
		/// nothing where those are what is ticked. A card shown only through a DLC tick but sitting in a
		/// real pack that is not ticked fails all of these, and arming it would undo the tick the player
		/// just made, so it goes and nothing stays armed. Where no <c>SelectAsset</c> follows, nothing
		/// cuts the packs, and the rail alone decides.
		/// </remarks>
		/// <param name="shownAfter">Whether the Content axis shows the card under <paramref name="after"/>.</param>
		/// <param name="isPack">Whether an entity index is a pack the game's selection can hold (carries
		/// <c>AssetPackData</c>); null counts every entry, as <see cref="AssetPackReach"/> does without a directory.</param>
		/// <param name="selectAssetFollows">Whether the game runs <c>SelectAsset</c> on the card after the
		/// write: a re-arm does, and so does the toolbar's every-frame check while its <c>selectedAsset</c>
		/// names another asset. Not for a card the gamepad left armed that the toolbar names.</param>
		public static bool KeepsCard(
			bool shownAfter,
			VanillaAssetFacts card,
			VanillaToolbarSelection after,
			Func<int, bool>? isPack = null,
			bool selectAssetFollows = true) =>
			shownAfter
			&& (!selectAssetFollows
				|| VanillaToolbarFilter.PassesPacks(card, after)
				|| ArmedPackPin.Applies(card, after)
				|| NamesNoPack(card, after.SelectedPacks, isPack)
				|| CutLeavesPacks(card, after.SelectedPacks, isPack));

		/// <summary>Whether <c>IsMatchingPack</c> passes a card whose buffer names no real pack, with a
		/// pack selected (<c>return !flag2</c>); the rail's copy of the visibility filter does not.</summary>
		private static bool NamesNoPack(VanillaAssetFacts card, IReadOnlyList<int> selected, Func<int, bool>? isPack)
		{
			if (card.IsModAsset || !card.HasPackBuffer || selected.Count == 0)
			{
				return false;
			}

			foreach (var pack in card.AssetPacks)
			{
				if (isPack is null || isPack(pack))
				{
					return false;
				}
			}

			return true;
		}

		/// <summary>Whether <c>FilterPacksByAsset</c>, which selects every real pack the card carries,
		/// would leave exactly the packs already selected.</summary>
		private static bool CutLeavesPacks(VanillaAssetFacts card, IReadOnlyList<int> selected, Func<int, bool>? isPack)
		{
			var own = new HashSet<int>();

			foreach (var pack in card.AssetPacks)
			{
				if (isPack is null || isPack(pack))
				{
					own.Add(pack);
				}
			}

			return own.SetEquals(selected);
		}
	}
}
