using System;
using System.Collections.Generic;

namespace BetterBuildingMenu.Domain
{
	/// <summary>
	/// The table view's metric columns, and whether an entry has a figure for each.
	/// </summary>
	/// <remarks>
	/// "A figure" is what the table's cell draws as one (TableRow.tsx): a cost or upkeep of
	/// any amount, zero included, which the cell calls Free; workers and capacity when known;
	/// a lot with both sides; a level of 1 or more; parking where there is any. Everything else
	/// is a dash or a dot, and a column of nothing but those is dropped (cm-fc7x). The ids are
	/// the UI's AssetMenuMetric, in the table's order; TableColumnsTests holds the two together.
	/// </remarks>
	public static class BuildingCatalogTableColumns
	{
		private static readonly (string Id, Func<BuildingCatalogEntry, bool> Fills)[] Columns =
		{
			("cost", entry => IsFigure(entry.ConstructionCost)),
			("upkeep", entry => IsFigure(entry.Upkeep)),
			("workers", entry => IsFigure(entry.Workers)),
			("capacity", entry => IsFigure(entry.Capacity)),
			// A road's lot is 0 x 0 and a zone has none; the cell shows neither.
			("lot", entry => entry.LotWidth > 0 && entry.LotDepth > 0),
			// A 0 is the game saying this kind of thing has no levels.
			("level", entry => entry.BuildingLevel >= 1),
			("parking", entry => entry.HasParking),
		};

		/// <summary>Every column, in the table's order.</summary>
		public static readonly IReadOnlyList<string> Ids = Array.ConvertAll(Columns, column => column.Id);

		/// <summary>The columns at least one of the entries has a figure for, in the table's order.</summary>
		public static string[] FilledBy(IEnumerable<BuildingCatalogEntry> entries)
		{
			if (entries is null)
			{
				throw new ArgumentNullException(nameof(entries));
			}

			var filled = new bool[Columns.Length];
			var remaining = Columns.Length;

			foreach (BuildingCatalogEntry entry in entries)
			{
				for (int i = 0; i < Columns.Length; i++)
				{
					if (!filled[i] && Columns[i].Fills(entry))
					{
						filled[i] = true;
						remaining--;
					}
				}

				// Most menus fill every column within a few rows; the rest of the set changes nothing.
				if (remaining == 0)
				{
					break;
				}
			}

			var ids = new List<string>(Columns.Length);
			for (int i = 0; i < Columns.Length; i++)
			{
				if (filled[i])
				{
					ids.Add(Columns[i].Id);
				}
			}

			return ids.ToArray();
		}

		/// <summary>A number the cell would print: the formatter dashes a missing or non-finite one.</summary>
		private static bool IsFigure(double? value) =>
			value is double figure && !double.IsNaN(figure) && !double.IsInfinity(figure);
	}
}
