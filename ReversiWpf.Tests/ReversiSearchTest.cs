using System;
using System.Linq;
using ReversiWpf;
using Xunit;

namespace ReversiWpf.Tests
{
	/// <summary>
	/// The CPU that plays random games to the end. The position has two empty squares and only one
	/// line of play after each of them, so the best move does not depend on the seed.
	/// </summary>
	public class ReversiSearchTest
	{
		private const int Size = 6;
		// Black loses by 4 with square 0 and wins by 12 with square 11.
		// If white never moved, black would win with both.
		private const string Position = "022111" + "222110" + "122221" + "122222" + "121122" + "111122";

		private static int[] Stones(int color)
		{
			return Position.Select(c => c == '0' || color == 1 ? c - '0' : 3 - (c - '0')).ToArray();
		}

		[Theory]
		[InlineData(1)]
		[InlineData(2)]
		public void ItFindsTheOnlyWinningMoveForBothColors(int color)
		{
			for (var seed = 0; seed < 10; seed++)
			{
				Assert.Equal(11, new ReversiSearch(Stones(color), Size, new Random(seed)).best(new[] { 0, 11 }, color, 500));
				Assert.Equal(11, new ReversiSearch(Stones(color), Size, new Random(seed)).best(new[] { 11, 0 }, color, 500));
			}
		}

		[Fact]
		public void TheOnlyMoveIsTakenAndTheInputIsNotChanged()
		{
			var stones = Stones(1);
			var search = new ReversiSearch(stones, Size, new Random(1));

			Assert.Equal(0, search.best(new[] { 0 }, 1, 500));
			Assert.Equal(11, search.best(new[] { 0, 11 }, 1, 500));
			Assert.Equal(11, search.best(new[] { 0, 11 }, 1, 500)); // each game starts from the same board
			Assert.Equal(Stones(1), stones);
		}

		[Fact]
		public void EveryMoveIsTriedEvenWithoutABudget()
		{
			Assert.Equal(11, new ReversiSearch(Stones(1), Size, new Random(1)).best(new[] { 0, 11 }, 1, 0));
		}

		[Fact]
		public void ItStopsAtOnceWhenANewGameWaits()
		{
			var asked = 0;
			var search = new ReversiSearch(Stones(1), Size, new Random(1), () => ++asked > 1);

			search.best(new[] { 0, 11 }, 1, int.MaxValue);

			Assert.Equal(2, asked);
		}

		[Fact]
		public void AStrongerCpuTriesMore()
		{
			Assert.True(ReversiSearch.budget(3) > 0);
			Assert.True(ReversiSearch.budget(2) >= ReversiSearch.budget(3) * 4);
		}

		[Theory]
		[InlineData(0, 2)]
		[InlineData(1, 1)]
		[InlineData(1, 2)]
		[InlineData(3, 1)]
		[InlineData(3, 2)]
		[InlineData(2, 2)]
		public void AWholeGameIsPlayedToTheEnd(int type, int player)
		{
			var play = new ReversiPlay();
			play.mSetting.mMode = 0;
			play.mSetting.mType = type;
			play.mSetting.mPlayer = player;
			play.mSetting.mMasuCnt = 6;
			play.mSetting.mGameSpd = 0;
			play.mSetting.mEndAnim = 0;
			play.reset();
			for (var i = 0; i < 40 && play.mGameEndSts == 0; i++)
			{
				Assert.Equal(0, play.mReversi.getColorEna(player));
				var point = play.mReversi.getPoint(player, 0);
				play.reversiPlay(point.y, point.x);
			}

			Assert.Equal(1, play.mGameEndSts);
			Assert.NotEqual(0, play.mReversi.getGameEndSts());
		}

		[Theory]
		[InlineData(3)]
		[InlineData(2)]
		public void TheStrongCpusUseTheSearch(int type)
		{
			// White is the CPU. It has the winning position above with the colors exchanged, so it must take square 11.
			for (var i = 0; i < 5; i++)
			{
				var play = new ReversiPlay();
				play.mSetting.mMode = 0;
				play.mSetting.mType = type;
				play.mSetting.mPlayer = 1;
				play.mSetting.mMasuCnt = 6;
				play.mSetting.mGameSpd = 0;
				play.mSetting.mEndAnim = 0;
				play.reset();
				var stones = Stones(2);
				for (var at = 0; at < stones.Length; at++) play.mReversi.setMasuStsForcibly(stones[at], at / 6, at % 6);
				play.mReversi.AnalysisReversi(0, 0);

				play.reversiPlayCpu(2, 1);

				var move = play.mReversi.getHistory(0);
				Assert.Equal((2, 1, 5), (move.color, move.point.y, move.point.x));
			}
		}
	}
}
