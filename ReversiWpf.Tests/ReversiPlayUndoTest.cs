using System.Collections.Generic;
using System.Linq;
using ReversiWpf;
using Xunit;

namespace ReversiWpf.Tests
{
	/// <summary>
	/// Taking a move back, the record of the moves and the mark of the last one.
	/// Random moves are only compared with a state that was read before.
	/// </summary>
	public class ReversiPlayUndoTest
	{
		private const int AgainstCpu = 0;
		private const int TwoPlayers = 1;

		private static ReversiPlay Game(int mode, int player = 1, int type = 0)
		{
			var play = new ReversiPlay();
			play.mSetting.mMode = mode;
			play.mSetting.mPlayer = player;
			play.mSetting.mType = type;
			play.mSetting.mMasuCnt = 8;
			play.mSetting.mGameSpd = 0;
			play.mSetting.mEndAnim = 0;
			play.reset();
			return play;
		}

		private static string Board(ReversiPlay play)
		{
			return string.Concat(from y in Enumerable.Range(0, 8) from x in Enumerable.Range(0, 8) select play.mReversi.getMasuSts(y, x).ToString());
		}

		private static (int color, int y, int x)[] History(ReversiPlay play)
		{
			return Enumerable.Range(0, play.mReversi.getHistoryCnt()).Select(i => play.mReversi.getHistory(i)).Select(h => (h.color, h.point.y, h.point.x)).ToArray();
		}

		[Fact]
		public void UndoTakesBackOneMoveOfTwoPlayers()
		{
			var play = Game(TwoPlayers);
			play.reversiPlay(3, 5);
			var board = Board(play);
			play.reversiPlay(2, 5);
			Assert.NotEqual(board, Board(play));
			Assert.Equal(1, play.mCurColor);

			play.undo();

			Assert.Equal(board, Board(play));
			Assert.Equal(new[] { (1, 3, 5) }, History(play));
			Assert.Equal(2, play.mCurColor);
			Assert.Equal(1, play.mUndone);
			Assert.Equal(0, play.mPlayLock);
			play.reversiPlay(4, 5); // the board stays playable
			Assert.Equal(new[] { (1, 3, 5), (2, 4, 5) }, History(play));
		}

		[Theory]
		[InlineData(1, 0)]
		[InlineData(2, 0)]
		[InlineData(1, 2)]
		[InlineData(2, 2)]
		public void UndoAgainstTheCpuGoesBackToTheLastTurnOfTheHuman(int player, int type)
		{
			var play = Game(AgainstCpu, player, type);
			var board = Board(play);
			var opening = History(play);
			Assert.Equal(player - 1, opening.Length);
			var point = play.mReversi.getPoint(player, 0);
			play.reversiPlay(point.y, point.x);
			Assert.Equal(opening.Length + 2, History(play).Length);

			play.undo();

			Assert.Equal(board, Board(play));
			Assert.Equal(opening, History(play));
			Assert.Equal(player, play.mCurColor);
			Assert.Equal(0, play.mReversi.getColorEna(player));
			Assert.Equal(1, play.mUndone);
		}

		[Theory]
		[InlineData(TwoPlayers, 1)]
		[InlineData(AgainstCpu, 1)]
		[InlineData(AgainstCpu, 2)] // only the opening move of the CPU
		public void UndoWithoutAMoveOfTheHumanDoesNothing(int mode, int player)
		{
			var play = Game(mode, player);
			var history = History(play);
			var board = Board(play);

			Assert.Equal(-1, play.movesToKeep());
			play.undo();

			Assert.Equal(board, Board(play));
			Assert.Equal(history, History(play));
			Assert.Equal(0, play.mUndone);
		}

		[Fact]
		public void UndoIsIgnoredWhileAMoveIsPlayed()
		{
			var play = Game(TwoPlayers);
			play.reversiPlay(3, 5);
			play.mPlayLock = 1;

			play.undo();

			Assert.Equal(new[] { (1, 3, 5) }, History(play));
			Assert.Equal(1, play.mPlayLock);
			Assert.Equal(0, play.mUndone);
		}

		[Fact]
		public void AFinishedGameCannotBeTakenBack()
		{
			var play = Game(TwoPlayers);
			play.reversiPlay(3, 5);
			play.reversiPlayEnd();
			play.mPlayLock = 0;

			Assert.Equal(-1, play.movesToKeep());
			play.undo();

			Assert.Equal(new[] { (1, 3, 5) }, History(play));
			Assert.Equal(0, play.mUndone);
		}

		[Fact]
		public void ResetForgetsThatAMoveWasTakenBack()
		{
			var play = Game(TwoPlayers);
			play.reversiPlay(3, 5);
			play.undo();
			Assert.Equal(1, play.mUndone);

			play.reset();

			Assert.Equal(0, play.mUndone);
		}

		[Fact]
		public void TheMovesAreReportedWithColorColumnAndRow()
		{
			var play = Game(TwoPlayers);
			var reports = new List<(string text, bool canUndo)>();
			play.moves = (text, canUndo) => reports.Add((text, canUndo));
			play.reset();
			Assert.Equal(("", false), reports.Last());

			play.reversiPlay(3, 5);
			Assert.Equal(("1f4", true), reports.Last());
			play.reversiPlay(2, 5);
			Assert.Equal(("1f4 2f3", true), reports.Last());
			play.undo();
			Assert.Equal(("1f4", true), reports.Last());
			play.undo();
			Assert.Equal(("", false), reports.Last());
		}

		[Fact]
		public void AMoveIsReportedBeforeTheCpuAnswers()
		{
			var play = Game(AgainstCpu);
			var reports = new List<string>();
			play.moves = (text, canUndo) => reports.Add(text);

			play.reversiPlay(3, 5);

			Assert.Equal("1f4", reports.First());
			Assert.Equal(2, reports.Last().Split(' ').Length);
			Assert.StartsWith("1f4 2", reports.Last());
		}

		[Fact]
		public void TheLastMoveIsReported()
		{
			var play = Game(TwoPlayers);
			var marks = new List<(int y, int x)>();
			play.lastMove = (y, x) => marks.Add((y, x));
			play.reset();
			Assert.Equal((-1, -1), marks.Last());

			play.reversiPlay(3, 5);
			Assert.Equal((3, 5), marks.Last());
			play.reversiPlay(2, 5);
			Assert.Equal((2, 5), marks.Last());
			play.undo();
			Assert.Equal((3, 5), marks.Last());
			marks.Clear();
			play.drawUpdateForcibly(0); // a resized window draws the mark again
			Assert.Equal((3, 5), marks.Last());
		}

		[Theory]
		[InlineData(0, 3)]
		[InlineData(1, -1)] // the animation moves the stones, so no square is the last one
		public void TheEndKeepsTheMarkOnlyWithoutAnimation(int animation, int row)
		{
			var play = Game(TwoPlayers);
			play.reversiPlay(3, 5);
			play.mSetting.mEndAnim = animation;
			play.mSetting.mEndInterVal = 0;
			play.mSetting.mEndDrawInterVal = 0;
			var marks = new List<int>();
			var drawnBeforeTheMark = 0;
			play.drawSingle = (y, x, sts, bk, text) => { if (marks.Count == 0) drawnBeforeTheMark++; };
			play.lastMove = (y, x) => marks.Add(y);

			play.reversiPlayEnd();

			Assert.Equal(row, marks.Last());
			Assert.Equal(0, drawnBeforeTheMark);
		}
	}
}
