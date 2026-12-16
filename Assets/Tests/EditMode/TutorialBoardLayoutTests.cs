using System;
using NUnit.Framework;
using UnityEngine;
using Gameplay.BlockDrag;

namespace Tests.EditMode
{
    public class TutorialBoardLayoutTests
    {
        private sealed class Square2 : IShapeFootprint
        {
            public int RowsCount => 2;
            public int ColumnsCount => 2;
            public bool HasBlockAt(int row, int col) => true;
        }

        [Test]
        public void Layout_8x8_HasTargetAtCenter()
        {
            var layout = new TutorialBoardLayout(8, 8);

            Assert.AreEqual(new Vector2Int(3, 3), layout.TargetBase);
            CollectionAssert.AreEquivalent(
                new[] { new Vector2Int(3, 3), new Vector2Int(3, 4), new Vector2Int(4, 3), new Vector2Int(4, 4) },
                layout.TargetCells);
            Assert.IsTrue(layout.IsTarget(new Vector2Int(3, 3)));
            Assert.IsFalse(layout.IsTarget(new Vector2Int(0, 0)));
        }

        [Test]
        public void Layout_8x8_Prefills24CellsExcludingTarget()
        {
            var layout = new TutorialBoardLayout(8, 8);

            Assert.AreEqual(24, layout.PrefilledCells.Count);
            foreach (Vector2Int cell in layout.PrefilledCells)
            {
                CollectionAssert.DoesNotContain(layout.TargetCells, cell);
                bool onCross = cell.x == 3 || cell.x == 4 || cell.y == 3 || cell.y == 4;
                Assert.IsTrue(onCross, $"{cell} không thuộc dấu cộng");
            }
        }

        [Test]
        public void PlacingSquareOnTarget_ClearsTwoRowsTwoColumns_AndEmptiesBoard()
        {
            var layout = new TutorialBoardLayout(8, 8);
            var board = new BlockBoard(8, 8);
            foreach (Vector2Int cell in layout.PrefilledCells)
            {
                board.SetOccupied(cell.x, cell.y, true);
            }

            var square = new Square2();
            Assert.IsTrue(board.CanPlace(square, layout.TargetBase));
            board.Place(square, layout.TargetBase);
            LineClearResult result = board.ClearFullLines();

            Assert.AreEqual(2, result.Rows.Count);
            Assert.AreEqual(2, result.Columns.Count);
            Assert.AreEqual(0, board.OccupiedCount);
        }

        [Test]
        public void Layout_OddSize_TargetStaysInside()
        {
            var layout = new TutorialBoardLayout(9, 7);

            Assert.AreEqual(new Vector2Int(3, 2), layout.TargetBase);
            Assert.AreEqual(4, layout.TargetCells.Count);
            Assert.AreEqual(2 * 7 + 2 * 9 - 8, layout.PrefilledCells.Count);
        }

        [Test]
        public void Layout_TooSmall_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new TutorialBoardLayout(1, 8));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TutorialBoardLayout(8, 1));
        }
    }
}
