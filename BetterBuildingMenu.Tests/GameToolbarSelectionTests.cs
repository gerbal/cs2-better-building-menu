using BetterBuildingMenu.Services;

using Colossal.UI.Binding;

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
		public void TheToolbarStillKeepsItsSelectedAssetInAnEntityBinding()
		{
			var field = GameToolbarSelection.SelectedAssetField;

			Assert.NotNull(field);
			Assert.Equal(typeof(ValueBinding<Entity>), field!.FieldType);
		}
	}
}
