using ReversiWpf;
using Xunit;

namespace ReversiWpf.Tests
{
	/// <summary>
	/// Board rules of MyReversi. The expected values are worked out by hand from the
	/// rules of Reversi and are not taken from the constants of the application.
	/// </summary>
	public class MyReversiTest
	{
		private const int None = 0;
		private const int Black = 1;
		private const int White = 2;

		private static readonly string[] InitialBoard =
		{
			"........",
			"........",
			"........",
			"...BW...",
			"...WB...",
			"........",
			"........",
			"........",
		};

		private static MyReversi NewBoard()
		{
			return new MyReversi(8, 8);
		}

		private static MyReversi BoardFrom(string[] rows)
		{
			var board = NewBoard();
			for (var y = 0; y < rows.Length; y++)
			{
				for (var x = 0; x < rows[y].Length; x++)
				{
					board.setMasuStsForcibly(".BW".IndexOf(rows[y][x]), y, x);
				}
			}
			board.AnalysisReversi(0, 0);
			return board;
		}

		private static void AssertBoard(MyReversi board, string[] rows)
		{
			for (var y = 0; y < rows.Length; y++)
			{
				var actual = "";
				for (var x = 0; x < rows[y].Length; x++)
				{
					actual += ".BW"[board.getMasuSts(y, x)];
				}
				Assert.Equal(rows[y], actual);
			}
		}

		[Fact]
		public void ResetPlacesTwoStonesOfEachColor()
		{
			var board = NewBoard();

			AssertBoard(board, InitialBoard);
			Assert.Equal(2, board.getBetCnt(Black));
			Assert.Equal(2, board.getBetCnt(White));
			Assert.Equal(0, board.getHistoryCnt());
			Assert.Equal(0, board.getGameEndSts());
		}

		[Fact]
		public void ResetClearsAStartedGame()
		{
			var board = NewBoard();
			board.setMasuSts(Black, 3, 5);

			board.reset();

			AssertBoard(board, InitialBoard);
			Assert.Equal(2, board.getBetCnt(Black));
			Assert.Equal(2, board.getBetCnt(White));
			Assert.Equal(0, board.getHistoryCnt());
		}

		[Fact]
		public void BlackHasExactlyFourOpeningMoves()
		{
			var board = NewBoard();

			var moves = "";
			for (var y = 0; y < 8; y++)
			{
				for (var x = 0; x < 8; x++)
				{
					if (board.getMasuStsEna(Black, y, x) != 0) moves += y + "," + x + " ";
				}
			}

			Assert.Equal("2,4 3,5 4,2 5,3 ", moves);
		}

		[Fact]
		public void MoveFlipsAllEightDirections()
		{
			var board = BoardFrom(new[]
			{
				"........",
				".B.B.B..",
				"..WWW...",
				".BW.WB..",
				"..WWW...",
				".B.B.B..",
				"........",
				"........",
			});

			Assert.Equal(8, board.getMasuStsCnt(Black, 3, 3));
			Assert.Equal(0, board.setMasuSts(Black, 3, 3));

			AssertBoard(board, new[]
			{
				"........",
				".B.B.B..",
				"..BBB...",
				".BBBBB..",
				"..BBB...",
				".B.B.B..",
				"........",
				"........",
			});
			Assert.Equal(17, board.getBetCnt(Black));
			Assert.Equal(0, board.getBetCnt(White));
		}

		[Fact]
		public void LineThatReachesTheEdgeOrAnEmptySquareIsNotFlipped()
		{
			var board = BoardFrom(new[]
			{
				"........",
				"...B....",
				"...W....",
				".WW.WWWW",
				"........",
				"........",
				"........",
				"........",
			});

			Assert.Equal(1, board.getMasuStsCnt(Black, 3, 3));
			Assert.Equal(0, board.setMasuSts(Black, 3, 3));

			AssertBoard(board, new[]
			{
				"........",
				"...B....",
				"...B....",
				".WWBWWWW",
				"........",
				"........",
				"........",
				"........",
			});
		}

		[Fact]
		public void MoveIsRecordedInTheHistory()
		{
			var board = NewBoard();

			board.setMasuSts(Black, 3, 5);

			Assert.Equal(1, board.getHistoryCnt());
			var move = board.getHistory(0);
			Assert.Equal(Black, move.color);
			Assert.Equal(3, move.point.y);
			Assert.Equal(5, move.point.x);
		}

		[Theory]
		[InlineData(0, 0)] // touches no stone
		[InlineData(3, 3)] // already taken
		[InlineData(2, 3)] // legal for white only
		public void IllegalMoveIsRefusedAndChangesNothing(int y, int x)
		{
			var board = NewBoard();

			Assert.Equal(-1, board.setMasuSts(Black, y, x));

			AssertBoard(board, InitialBoard);
			Assert.Equal(0, board.getHistoryCnt());
		}

		[Fact]
		public void GameEndsOnlyWhenNeitherColorCanMove()
		{
			var rows = new[]
			{
				"BW......",
				"........",
				"........",
				"........",
				"........",
				"........",
				"........",
				"........",
			};
			var board = BoardFrom(rows);
			Assert.Equal(-1, board.getColorEna(White));
			Assert.Equal(0, board.getColorEna(Black));
			Assert.Equal(0, board.getGameEndSts());

			board.setMasuStsForcibly(None, 0, 1);
			board.AnalysisReversi(0, 0);

			Assert.Equal(1, board.getGameEndSts());
			Assert.Equal(1, board.getBetCnt(Black));
			Assert.Equal(0, board.getBetCnt(White));
		}

		[Theory]
		[InlineData(20, 0)]
		[InlineData(0, 20)]
		[InlineData(-1, 0)]
		[InlineData(0, -1)]
		public void SquaresJustOutsideTheLargestBoardAreRefused(int y, int x)
		{
			var board = new MyReversi(20, 20);

			Assert.Equal(-1, board.getMasuSts(y, x));
			Assert.Equal(-1, board.getMasuStsOld(y, x));
			Assert.Equal(0, board.getMasuStsEna(Black, y, x));
			Assert.Equal(-1, board.getMasuStsCnt(Black, y, x));
			Assert.Equal(0, board.getPassEna(Black, y, x));
			Assert.Null(board.getPointAnz(Black, y, x));
			Assert.Equal(-1, board.setMasuSts(Black, y, x));
		}

		[Fact]
		public void LastSquareIsOnTheBoard()
		{
			var board = new MyReversi(20, 20);
			board.setMasuStsForcibly(White, 19, 19);

			Assert.Equal(White, board.getMasuSts(19, 19));
			Assert.Equal(None, board.getMasuStsOld(19, 19));
			Assert.Equal(0, board.getMasuStsCnt(Black, 19, 19));
			Assert.NotNull(board.getPointAnz(Black, 19, 19));
		}

		[Fact]
		public void MoveAndHistoryListsEndAtTheNumberOfSquares()
		{
			var board = new MyReversi(20, 20);

			Assert.NotNull(board.getPoint(Black, 399));
			Assert.Null(board.getPoint(Black, 400));
			Assert.NotNull(board.getHistory(399));
			Assert.Null(board.getHistory(400));
		}

		[Fact]
		public void MoveLeftFromALargerBoardIsRefused()
		{
			var board = new MyReversi(10, 20);
			Assert.NotEqual(0, board.getMasuStsEna(Black, 6, 4));

			board.setMasuCnt(6);

			Assert.Equal(-1, board.setMasuSts(Black, 6, 4));
			Assert.Equal(0, board.getHistoryCnt());
		}

		[Fact]
		public void LargestBoardSizeCanBeSelected()
		{
			var board = new MyReversi(8, 20);

			Assert.Equal(0, board.setMasuCnt(20));
			Assert.Equal(20, board.mMasuCnt);
			Assert.Equal(-1, board.setMasuCnt(21));
			Assert.Equal(20, board.mMasuCnt);
		}
	}
}
