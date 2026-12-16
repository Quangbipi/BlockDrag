using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.BlockDrag
{
    /// <summary>
    /// Bố cục bàn tutorial: ô mục tiêu 2x2 ở giữa, lấp sẵn hình dấu cộng (2 hàng + 2 cột đi qua ô mục tiêu).
    /// Đặt khối 2x2 vào ô mục tiêu sẽ phá đủ 2 hàng + 2 cột và làm trống bàn.
    /// </summary>
    public sealed class TutorialBoardLayout
    {
        public const int TargetSize = 2;

        private readonly List<Vector2Int> targetCells = new List<Vector2Int>();
        private readonly List<Vector2Int> prefilledCells = new List<Vector2Int>();

        public int Rows { get; }
        public int Columns { get; }

        /// <summary>Góc trên-trái (row, col) của ô mục tiêu 2x2</summary>
        public Vector2Int TargetBase { get; }

        public IReadOnlyList<Vector2Int> TargetCells => targetCells;
        public IReadOnlyList<Vector2Int> PrefilledCells => prefilledCells;

        public TutorialBoardLayout(int rows, int columns)
        {
            if (rows < TargetSize) throw new ArgumentOutOfRangeException(nameof(rows));
            if (columns < TargetSize) throw new ArgumentOutOfRangeException(nameof(columns));

            Rows = rows;
            Columns = columns;
            TargetBase = new Vector2Int((rows - TargetSize) / 2, (columns - TargetSize) / 2);

            for (int r = 0; r < rows; r++)
            {
                bool inTargetRows = IsTargetRow(r);
                for (int c = 0; c < columns; c++)
                {
                    bool inTargetCols = IsTargetColumn(c);
                    if (inTargetRows && inTargetCols)
                    {
                        targetCells.Add(new Vector2Int(r, c));
                    }
                    else if (inTargetRows || inTargetCols)
                    {
                        prefilledCells.Add(new Vector2Int(r, c));
                    }
                }
            }
        }

        /// <summary>Khối đặt tại baseCoord có khớp đúng ô mục tiêu không</summary>
        public bool IsTarget(Vector2Int baseCoord)
        {
            return baseCoord == TargetBase;
        }

        private bool IsTargetRow(int row)
        {
            return row >= TargetBase.x && row < TargetBase.x + TargetSize;
        }

        private bool IsTargetColumn(int col)
        {
            return col >= TargetBase.y && col < TargetBase.y + TargetSize;
        }
    }
}
