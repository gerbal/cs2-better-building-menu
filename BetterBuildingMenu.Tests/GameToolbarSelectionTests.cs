using BetterBuildingMenu.Services;

using Colossal.UI.Binding;

using System.Collections.Generic;

using Unity.Entities;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// BBM arms a toolbar asset through the toolbar's own SelectAsset, and clears its selectedAsset
	/// where it disarms, so the game's Content setters judge the card BBM armed (cm-bxvx, cm-x256).
	/// </summary>
	/// <remarks>Both are private: a game update that renames or retypes either fails here, rather
	/// than leaving the arm on the bare ToolSystem path and the swaps back, which only a live
	/// session would show.</remarks>
	public sealed class GameToolbarSelectionTests
	{
		[Fact]
		public void TheToolbarStillHasTheSelectAssetItsOwnClicksUse()
		{
			var method = GameToolbarSelection.SelectAssetMethod;

			Assert.NotNull(method);
			Assert.Equal(new[] { typeof(Entity), typeof(bool) }, System.Array.ConvertAll(method!.GetParameters(), p => p.ParameterType));
			Assert.Equal(typeof(void), method.ReturnType);
		}

		[Fact]
		public void TheToolbarStillKeepsItsSelectedPacksAndThemesInEntityLists()
		{
			// SelectAsset edits these in place; BBM reads them around its own arm to see it happen.
			foreach (var field in new[] { GameToolbarSelection.SelectedPacksField, GameToolbarSelection.SelectedThemesField })
			{
				Assert.NotNull(field);
				Assert.Equal(typeof(List<Entity>), field!.FieldType);
			}
		}

		[Fact]
		public void TheToolbarStillPublishesThemThroughGetterBindingsBbmCanPush()
		{
			foreach (var field in new[] { GameToolbarSelection.SelectedPacksBindingField, GameToolbarSelection.SelectedThemesBindingField })
			{
				Assert.NotNull(field);
				Assert.Equal(typeof(GetterValueBinding<List<Entity>>), field!.FieldType);
				Assert.NotNull(field.FieldType.GetMethod(nameof(GetterValueBinding<int>.TriggerUpdate), System.Type.EmptyTypes));
			}
		}

		[Fact]
		public void TheToolbarStillKeepsItsSelectedAssetInAnEntityBinding()
		{
			var field = GameToolbarSelection.SelectedAssetField;

			Assert.NotNull(field);
			Assert.Equal(typeof(ValueBinding<Entity>), field!.FieldType);
		}
	}
}
