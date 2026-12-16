using NUnit.Framework;
using UnityEngine;
using Gameplay.BlockDrag;

namespace Tests.EditMode
{
    public class BlockGridPlacementFilterTests
    {
        private GameObject gridObject;
        private BlockGrid grid;
        private GameObject shapeObject;
        private BlockShape shape;
        private BlockShapeData shapeData;
        private GameObject blockPrefab;

        [SetUp]
        public void SetUp()
        {
            // Board tự tạo (8x8) khi truy cập, không cần GenerateGrid (cellPrefab null)
            gridObject = new GameObject("TestGrid");
            grid = gridObject.AddComponent<BlockGrid>();

            blockPrefab = new GameObject("BlockPrefab");
            blockPrefab.AddComponent<SpriteRenderer>();

            shapeObject = new GameObject("TestShape");
            shape = shapeObject.AddComponent<BlockShape>();
            shapeData = ScriptableObject.CreateInstance<BlockShapeData>();
            shapeData.rows = new[] { "1" };
            shape.Initialize(shapeData, blockPrefab, BlockRotation.Rot_0, cellSize: 1f);
        }

        [TearDown]
        public void TearDown()
        {
            if (shapeObject != null) Object.DestroyImmediate(shapeObject);
            if (gridObject != null) Object.DestroyImmediate(gridObject);
            if (shapeData != null) Object.DestroyImmediate(shapeData);
            if (blockPrefab != null) Object.DestroyImmediate(blockPrefab);
        }

        [Test]
        public void CanPlaceShape_FilterRejects_ReturnsFalse()
        {
            grid.PlacementFilter = (s, c) => c == new Vector2Int(2, 2);

            Assert.IsFalse(grid.CanPlaceShape(shape, new Vector2Int(0, 0)));
            Assert.IsTrue(grid.CanPlaceShape(shape, new Vector2Int(2, 2)));
        }

        [Test]
        public void CanPlaceShape_NullFilter_UsesBoardOnly()
        {
            grid.PlacementFilter = null;

            Assert.IsTrue(grid.CanPlaceShape(shape, new Vector2Int(0, 0)));
        }

        [Test]
        public void CanShapeBePlacedAnywhere_IgnoresFilter()
        {
            grid.PlacementFilter = (s, c) => false;

            Assert.IsTrue(grid.CanShapeBePlacedAnywhere(shape));
        }

        [Test]
        public void PlaceStaticBlocks_MarksBoardOccupied()
        {
            var cells = new[] { new Vector2Int(1, 1), new Vector2Int(1, 2) };

            grid.PlaceStaticBlocks(cells, blockPrefab, () => BlockSkin.FromColor(Color.red));

            Assert.IsTrue(grid.IsCellOccupied(1, 1));
            Assert.IsTrue(grid.IsCellOccupied(1, 2));
            Assert.AreEqual(2, grid.Board.OccupiedCount);
            Assert.IsNotNull(grid.GetOccupiedBlock(1, 1));
        }
    }
}
