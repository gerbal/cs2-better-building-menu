using BetterBuildingMenu.Systems;

using Colossal.UI.Binding;

using Game.UI.InGame;

using System.Reflection;

using Unity.Entities;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// A cleared unlock highlight is redrawn through two private toolbar bindings: a game update that
	/// renames or retypes either fails here, rather than leaving the pip drawn with only a log line.
	/// </summary>
	public sealed class UnlockHighlightFieldTests
	{
		private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

		[Fact]
		public void TheToolbarStillRedrawsItsGroupsThroughARawValueBinding() =>
			Assert.Equal(typeof(RawValueBinding), typeof(ToolbarUISystem).GetField(BuildingMenuUISystem.ToolbarGroupsBindingName, Private)?.FieldType);

		[Fact]
		public void TheToolbarStillRedrawsItsCategoriesThroughARawMapBinding() =>
			Assert.Equal(typeof(RawMapBinding<Entity>), typeof(ToolbarUISystem).GetField(BuildingMenuUISystem.AssetMenuCategoriesBindingName, Private)?.FieldType);
	}
}
