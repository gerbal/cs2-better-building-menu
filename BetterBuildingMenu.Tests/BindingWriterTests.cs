using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Utilities;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>The writer every binding of ours uses: the game's own, which writes a null as null.</summary>
	public sealed class BindingWriterTests
	{
		private static string[] Written<T>(T value)
		{
			var writer = new RecordingJsonWriter();
			new BindingWriter<T>().Write(writer, value);
			return writer.Tokens.ToArray();
		}

		[Fact]
		public void APrimitiveIsWrittenAsTheGameWritesIt()
		{
			Assert.Equal(new[] { "Write:Int32:3" }, Written(3));
			Assert.Equal(new[] { "Write:Boolean:True" }, Written(true));
			Assert.Equal(new[] { "Write:Single:1.5" }, Written(1.5f));
			Assert.Equal(new[] { "Write:String:clinic" }, Written("clinic"));
		}

		[Fact]
		public void ANullIsWrittenAsNullRatherThanThrown()
		{
			// The game's string and array writers write the null and then throw, which would
			// skip the binding's flush until it recovers.
			Assert.Equal(new[] { "WriteNull" }, Written<string>(null!));
			Assert.Equal(new[] { "WriteNull" }, Written<string[]>(null!));
		}

		[Fact]
		public void AnArraysNullElementIsWrittenAsNull()
		{
			Assert.Equal(
				new[] { "ArrayBegin:2", "Write:String:Founding", "WriteNull", "ArrayEnd" },
				Written(new[] { "Founding", null! }));
		}

		[Fact]
		public void ARecordWritesItself()
		{
			var count = new MenuCategoryCount("Parks", 3);
			var expected = new RecordingJsonWriter();
			count.Write(expected);

			Assert.Equal(expected.Tokens, Written(count));
			Assert.Equal(new[] { "ArrayBegin:1" }, Written(new[] { count })[..1]);
		}
	}
}
