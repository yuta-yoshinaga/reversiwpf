using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml.Serialization;
using ReversiWpf;
using Xunit;

namespace ReversiWpf.Tests
{
	/// <summary>The result that goes to the record, and a game that goes on after a restart.</summary>
	public class ReversiPlaySaveTest
	{
		private const int AgainstCpu = 0;
		private const int TwoPlayers = 1;

		private static ReversiPlay New(int mode, int player = 1, int type = 0)
		{
			var play = new ReversiPlay();
			play.mSetting.mMode = mode;
			play.mSetting.mPlayer = player;
			play.mSetting.mType = type;
			play.mSetting.mMasuCnt = 8;
			play.mSetting.mGameSpd = 0;
			play.mSetting.mEndAnim = 0;
			play.mSetting.mEndInterVal = 0;
			play.mSetting.mEndDrawInterVal = 0;
			return play;
		}

		private static void PlayFirstLegal(ReversiPlay play)
		{
			var point = play.mReversi.getPoint(play.mCurColor, 0);
			play.reversiPlay(point.y, point.x);
		}

		private static ReversiPlay Game(int mode, int player = 1, int moves = 0, int type = 0)
		{
			var play = New(mode, player, type);
			play.reset();
			for (var i = 0; i < moves; i++) PlayFirstLegal(play);
			return play;
		}

		private static string Board(ReversiPlay play)
		{
			return string.Concat(from y in Enumerable.Range(0, 8) from x in Enumerable.Range(0, 8) select play.mReversi.getMasuSts(y, x).ToString());
		}

		/// <summary>An empty board with stones in row 0 for black and in row 7 for white.</summary>
		private static void Fill(ReversiPlay play, int black, int white)
		{
			for (var y = 0; y < 8; y++) for (var x = 0; x < 8; x++) play.mReversi.setMasuStsForcibly(0, y, x);
			for (var x = 0; x < black; x++) play.mReversi.setMasuStsForcibly(1, 0, x);
			for (var x = 0; x < white; x++) play.mReversi.setMasuStsForcibly(2, 7, x);
			play.mReversi.AnalysisReversi(0, 0);
		}

		[Theory]
		[InlineData(AgainstCpu, 1, 2, false, 5, 3, 1, 1)]
		[InlineData(AgainstCpu, 1, 0, false, 3, 5, 2, 1)]
		[InlineData(AgainstCpu, 2, 1, false, 3, 5, 2, 2)]
		[InlineData(AgainstCpu, 2, 0, false, 4, 4, 0, 2)]
		[InlineData(AgainstCpu, 1, 0, true, 5, 3, 1, 0)] // a move was taken back, so it does not count
		[InlineData(TwoPlayers, 1, 0, false, 5, 3, 1, 0)]
		[InlineData(TwoPlayers, 1, 0, true, 5, 3, 1, 0)]
		public void TheResultNamesTheWinnerTheHumanAndTheStrength(int mode, int player, int type, bool undone, int black, int white, int winner, int human)
		{
			var play = Game(mode, player, 0, type);
			Fill(play, black, white);
			play.mUndone = undone ? 1 : 0;
			var results = new List<(int, int, int)>();
			var message = "";
			play.gameResult = (w, h, level) => results.Add((w, h, level));
			play.viewMsgDlg = (title, msg) => message += msg;

			play.reversiPlayEnd();
			play.reversiPlayEnd();

			Assert.Equal((winner, human, type), Assert.Single(results));
			Assert.Equal(undone && mode == AgainstCpu, message.EndsWith("\n待ったを使ったので、戦績には数えません。"));
		}

		[Theory]
		[InlineData(TwoPlayers, 1, 5, 0)]
		[InlineData(AgainstCpu, 1, 2, 0)]
		[InlineData(AgainstCpu, 2, 0, 0)] // only the opening move of the CPU
		[InlineData(AgainstCpu, 2, 2, 2)]
		public void AGameGoesOnFromItsSave(int mode, int player, int moves, int type)
		{
			var play = Game(mode, player, moves, type);
			play.mUndone = 1;
			var serializer = new XmlSerializer(typeof(ReversiSave));
			var text = new StringWriter();
			serializer.Serialize(text, play.getSave());
			var restored = New(mode, player, type);
			var reports = new List<string>();
			restored.moves = (record, canUndo) => reports.Add(record);

			Assert.True(restored.restore((ReversiSave)serializer.Deserialize(new StringReader(text.ToString()))));

			Assert.Equal(Board(play), Board(restored));
			Assert.Equal(play.movesText(), restored.movesText());
			Assert.Equal(play.movesText(), reports.Last());
			Assert.Equal(play.mCurColor, restored.mCurColor);
			Assert.Equal(play.movesToKeep(), restored.movesToKeep());
			Assert.Equal(1, restored.mUndone);
			Assert.Equal(0, restored.mPlayLock);
			Assert.Equal(0, restored.mGameEndSts);
			PlayFirstLegal(restored);
			Assert.True(restored.mReversi.getHistoryCnt() > play.mReversi.getHistoryCnt());
		}

		[Fact]
		public void AFinishedOrUntouchedGameIsNotSaved()
		{
			Assert.Null(Game(TwoPlayers).getSave());
			var play = Game(TwoPlayers, 1, 1);
			Assert.NotNull(play.getSave());
			play.reversiPlayEnd();
			Assert.Null(play.getSave());
		}

		[Fact]
		public void ABrokenSaveIsRefusedAndTheGameIsNotTouched()
		{
			var broken = new[]
			{
				null, "", " ", "x", "1", "1f", "1f0", "1f99", "9f4", "1F4", "1a1", "1f-4", "1f99999999999", "1i4",
				"2f4", // white cannot begin
				"1f4 1f4", "1f4 1f3", "1f4  2f3", "1f4 2f3 ", "1f4 2f3 1zz", "1f4\n",
			};
			foreach (var moves in broken)
			{
				var play = Game(TwoPlayers, 1, 2);
				var board = Board(play);
				Assert.False(play.restore(new ReversiSave { mMode = 1, mType = 0, mPlayer = 1, mMasuCnt = 8, mMoves = moves }), "accepted: " + moves);
				Assert.Equal(board, Board(play));
				Assert.Equal(0, play.mPlayLock);
			}
			Assert.False(New(TwoPlayers).restore(null));
			Assert.False(New(TwoPlayers).restore(new ReversiSave { mMode = 1, mType = 0, mPlayer = 1, mMasuCnt = 8, mUndone = 2, mMoves = "1f4" }));
			Assert.True(New(TwoPlayers).restore(new ReversiSave { mMode = 1, mType = 0, mPlayer = 1, mMasuCnt = 8, mMoves = "1f4 2f3" }));
		}

		[Theory]
		[InlineData(1, 0)]
		[InlineData(2, 0)]
		[InlineData(1, 2)]
		public void AMoveIsSavedBeforeTheCpuAnswersAndItAnswersAfterARestart(int player, int type)
		{
			var play = Game(AgainstCpu, player, 0, type);
			var before = play.mReversi.getHistoryCnt();
			var saves = new List<ReversiSave>();
			play.moves = (record, canUndo) => saves.Add(play.getSave());
			PlayFirstLegal(play);
			var save = saves.First();
			Assert.Equal(before + 1, save.mMoves.Split(' ').Length);
			var restored = New(AgainstCpu, player, type);

			Assert.True(restored.restore(save));

			Assert.StartsWith(save.mMoves + " ", restored.movesText());
			Assert.Equal(before + 2, restored.mReversi.getHistoryCnt());
			Assert.Equal(player, restored.mCurColor);
			Assert.Equal(0, restored.mReversi.getColorEna(player));
			Assert.Equal(0, restored.mPlayLock);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void AFinishedGameCountsEvenWhenANewGameIsAskedForAtOnce(bool newGameWaits)
		{
			var play = Game(AgainstCpu);
			play.mSetting.mEndAnim = 1;
			for (var y = 0; y < 8; y++) for (var x = 0; x < 8; x++) play.mReversi.setMasuStsForcibly(0, y, x);
			play.mReversi.setMasuStsForcibly(1, 0, 0);
			play.mReversi.setMasuStsForcibly(2, 0, 1);
			play.mReversi.AnalysisReversi(0, 0);
			var results = new List<int>();
			var player = Thread.CurrentThread;
			var animated = false;
			Thread reset = null;
			play.gameResult = (winner, human, level) => results.Add(winner);
			play.curColMsg = text => { if (text == "") { animated = true; Assert.Single(results); } };
			play.drawSingle = (y, x, sts, bk, text) =>
			{
				if (!newGameWaits || reset != null || Thread.CurrentThread != player) return;
				reset = new Thread(play.reset);
				reset.Start();
				Assert.True(SpinWait.SpinUntil(() => play.mResetPending != 0, 5000));
			};

			play.reversiPlay(0, 2); // the last move of the game

			if (newGameWaits) Assert.True(reset.Join(20000));
			Assert.Equal(new[] { 1 }, results);
			Assert.Equal(!newGameWaits, animated);
		}

		/// <summary>The window may close while the last move is drawn, so the result must not wait for that.</summary>
		[Theory]
		[InlineData(1)]
		[InlineData(2)] // the CPU makes the last move
		public void TheLastMoveReportsItsResultBeforeItIsDrawn(int player)
		{
			var play = Game(AgainstCpu, player);
			for (var y = 0; y < 8; y++) for (var x = 0; x < 8; x++) play.mReversi.setMasuStsForcibly(0, y, x);
			play.mReversi.setMasuStsForcibly(1, 0, 0);
			play.mReversi.setMasuStsForcibly(2, 0, 1);
			play.mReversi.AnalysisReversi(0, 0);
			var results = new List<(int, int, int)>();
			var early = 0;
			var savable = 0;
			play.gameResult = (winner, human, level) => { results.Add((winner, human, level)); if (play.getSave() != null) savable++; };
			play.drawSingle = (y, x, sts, bk, text) => { if (results.Count == 0) early++; };
			play.moves = (text, canUndo) => { if (canUndo || play.getSave() != null) savable++; };

			if (player == 1) play.reversiPlay(0, 2);
			else play.reversiPlaySub(1, 1);

			Assert.Equal(new[] { (1, player, 0) }, results);
			Assert.Equal(0, early);
			Assert.Equal(0, savable);
			Assert.Equal(1, play.mGameEndSts);
			play.reset(); // the next game counts again
			Assert.Single(results);
			play.reversiPlayEnd();
			Assert.Equal(2, results.Count);
		}

		/// <summary>The settings are changed twice during one turn of the CPU.</summary>
		[Theory]
		[InlineData(6, 10)]
		[InlineData(8, 6)]
		[InlineData(6, 8)] // back to the rules of the game that is still played
		public void TheNewestSettingsWin(int firstSize, int secondSize)
		{
			var play = Game(AgainstCpu);
			var player = Thread.CurrentThread;
			var first = play.mSetting.Clone();
			first.mMasuCnt = firstSize;
			first.mGameSpd = 1;
			var second = play.mSetting.Clone();
			second.mMasuCnt = secondSize;
			second.mGameSpd = 2;
			var tasks = new List<Thread>();
			play.drawSingle = (y, x, sts, bk, text) =>
			{
				if (tasks.Count != 0 || Thread.CurrentThread != player) return;
				play.mNextSetting = first;
				play.mNextSetting = second;
				for (var i = 0; i < 2; i++) tasks.Add(new Thread(play.applyNextSetting));
				tasks.ForEach(t => t.Start());
				Thread.Sleep(50); // let both wait for the turn; the result must be the same without it
			};

			play.reversiPlay(3, 5);
			tasks.ForEach(t => Assert.True(t.Join(20000)));

			Assert.Same(second, play.mSetting);
			Assert.Equal(1000, play.mSetting.mPlayCpuInterVal);
			Assert.NotEqual(0, play.mReversi.getMasuSts(secondSize / 2, secondSize / 2));
			Assert.Equal(-1, play.mReversi.getMasuSts(secondSize, 0));
			Assert.Equal(secondSize != 8, play.mReversi.getHistoryCnt() == 0);
			Assert.Equal(0, play.mPlayLock);
			Assert.Equal(0, play.mResetPending);
		}

		[Fact]
		public void OnlyAChangeOfTheRulesStartsANewGame()
		{
			var play = Game(AgainstCpu, 1, 1);
			ReversiSetting Changed(Action<ReversiSetting> change)
			{
				var setting = play.mSetting.Clone();
				change(setting);
				return setting;
			}

			Assert.True(play.canContinue(Changed(s => { })));
			Assert.True(play.canContinue(Changed(s => { s.mAssist = 0; s.mGameSpd = 2; s.mEndAnim = 1; })));
			Assert.False(play.canContinue(Changed(s => s.mMode = 1)));
			Assert.False(play.canContinue(Changed(s => s.mType = 1)));
			Assert.False(play.canContinue(Changed(s => s.mPlayer = 2)));
			Assert.False(play.canContinue(Changed(s => s.mMasuCnt = 6)));
			var save = play.getSave();
			save.mMasuCnt = 6;
			Assert.False(New(AgainstCpu).restore(save));
			play.reversiPlayEnd();
			Assert.False(play.canContinue(Changed(s => { })));
		}

		[Fact]
		public void OtherSettingsAreUsedWithoutTouchingTheGame()
		{
			var play = Game(TwoPlayers, 1, 3);
			var board = Board(play);
			var moves = play.movesText();
			var setting = play.mSetting.Clone();
			setting.mGameSpd = 2;
			var drawn = 0;
			play.drawSingle = (y, x, sts, bk, text) => drawn++;

			play.mNextSetting = setting;
			play.applyNextSetting();

			Assert.Same(setting, play.mSetting);
			Assert.Equal(1000, play.mSetting.mPlayCpuInterVal);
			Assert.Equal(100, play.mSetting.mPlayDrawInterVal);
			Assert.Equal(board, Board(play));
			Assert.Equal(moves, play.movesText());
			Assert.True(drawn >= 64); // new colors need a new picture of every square
			Assert.Equal(0, play.mPlayLock);
		}
	}
}
