using System.Collections.Generic;
using System.Threading;
using ReversiWpf;
using Xunit;

namespace ReversiWpf.Tests
{
	/// <summary>
	/// A new game that is asked for while a turn is still being played.
	/// </summary>
	public class ReversiPlayResetTest
	{
		private const int AgainstCpu = 0;

		/// <summary>
		/// Plays one move and asks for a new game at a chosen moment of the turn.
		/// </summary>
		private sealed class Turn
		{
			public readonly ReversiPlay Play = new ReversiPlay();
			public readonly List<string> Dialogs = new List<string>();
			public int DrawnAfterRequest;
			public int SizeSeenAfterRequest;
			public bool Requested;
			private readonly Thread _player = Thread.CurrentThread;
			private Thread _request;

			public Turn(int gameSpeed, int endAnimation)
			{
				this.Play.mSetting.mMode = AgainstCpu;
				this.Play.mSetting.mPlayer = 1;
				this.Play.mSetting.mAssist = 0;
				this.Play.mSetting.mGameSpd = gameSpeed;
				this.Play.mSetting.mEndAnim = endAnimation;
				this.Play.mSetting.mEndInterVal = 0;
				this.Play.mSetting.mEndDrawInterVal = 0;
				this.Play.mSetting.mMasuCnt = 8;
				this.Play.reset();
				this.Play.viewMsgDlg = (title, msg) => this.Dialogs.Add(msg);
				this.Play.drawSingle = (y, x, sts, bk, text) =>
				{
					if (Thread.CurrentThread == this._player && this.Requested) this.DrawnAfterRequest++;
				};
			}

			/// <summary>
			/// Black at the left, white next to it, in the given rows of an empty board.
			/// </summary>
			public void Rows(params int[] rows)
			{
				for (var y = 0; y < 8; y++)
				{
					for (var x = 0; x < 8; x++) this.Play.mReversi.setMasuStsForcibly(0, y, x);
				}
				foreach (var y in rows)
				{
					this.Play.mReversi.setMasuStsForcibly(1, y, 0);
					this.Play.mReversi.setMasuStsForcibly(2, y, 1);
				}
				this.Play.mReversi.AnalysisReversi(0, 0);
			}

			/// <summary>
			/// Asks from another thread, as the window does, and returns when the turn can see it.
			/// </summary>
			public void Request(ThreadStart newGame)
			{
				if (this.Requested || Thread.CurrentThread != this._player) return;
				this._request = new Thread(newGame);
				this._request.Start();
				Assert.True(SpinWait.SpinUntil(() => this.Play.mResetPending != 0, 5000), "the new game did not wait for the turn");
				this.SizeSeenAfterRequest = this.Play.mSetting.mMasuCnt;
				this.Requested = true;
			}

			public void Finish()
			{
				Assert.True(this.Requested);
				Assert.True(this._request.Join(20000));
			}

			public void AssertNewGame()
			{
				Assert.Equal(0, this.Play.mReversi.getHistoryCnt());
				Assert.Equal(2, this.Play.mReversi.getBetCnt(1));
				Assert.Equal(2, this.Play.mReversi.getBetCnt(2));
				Assert.Equal(0, this.Play.mGameEndSts);
				Assert.Equal(0, this.Play.mPlayLock);
				Assert.Equal(0, this.Play.mResetPending);
				Assert.Equal(1, this.Play.mCurColor);
			}
		}

		[Fact]
		public void ResetWhileAMoveIsDrawnStopsTheTurn()
		{
			var turn = new Turn(0, 0);
			var count = turn.Play.drawSingle;
			turn.Play.drawSingle = (y, x, sts, bk, text) =>
			{
				count(y, x, sts, bk, text);
				turn.Request(turn.Play.reset);
			};
			turn.Rows(0, 2);

			turn.Play.reversiPlay(0, 2);
			turn.Finish();

			Assert.Equal(0, turn.DrawnAfterRequest);
			Assert.Empty(turn.Dialogs);
			turn.AssertNewGame();
		}

		[Theory]
		[InlineData(0)]
		[InlineData(2)]
		public void ResetBeforeTheCpuMovesStopsTheCpu(int gameSpeed)
		{
			var turn = new Turn(gameSpeed, 0);
			// The number of stones is shown just before the CPU waits.
			turn.Play.curStsMsg = text => turn.Request(turn.Play.reset);

			turn.Play.reversiPlay(3, 5);
			turn.Finish();

			Assert.Equal(0, turn.DrawnAfterRequest);
			turn.AssertNewGame();
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void ResetSkipsThePassMessage(bool reset)
		{
			var turn = new Turn(0, 0);
			if (reset) turn.Play.curStsMsg = text => turn.Request(turn.Play.reset);
			turn.Rows(0, 2);

			turn.Play.reversiPlay(0, 2);

			if (!reset)
			{
				Assert.Equal(new[] { "CPUはパスです。" }, turn.Dialogs);
				return;
			}
			turn.Finish();
			Assert.Empty(turn.Dialogs);
			turn.AssertNewGame();
		}

		[Theory]
		[InlineData("none")]
		[InlineData("erase")]
		[InlineData("animation")]
		public void ResetStopsTheEndAnimationAndItsResult(string moment)
		{
			var turn = new Turn(0, 1);
			var erased = false;
			var count = turn.Play.drawSingle;
			turn.Play.curStsMsg = text =>
			{
				if (text != "") return;
				erased = true;
				if (moment == "erase") turn.Request(turn.Play.reset);
			};
			turn.Play.drawSingle = (y, x, sts, bk, text) =>
			{
				count(y, x, sts, bk, text);
				if (moment == "animation" && erased && sts != 0) turn.Request(turn.Play.reset);
			};
			turn.Rows(0);

			turn.Play.reversiPlay(0, 2);

			Assert.True(erased);
			if (moment == "none")
			{
				Assert.Equal(new[] { "プレイヤー1 = 3 プレイヤー2 = 0あなたの勝ちです。" }, turn.Dialogs);
				Assert.Equal(0, turn.Play.mPlayLock);
				return;
			}
			turn.Finish();
			Assert.Equal(0, turn.DrawnAfterRequest);
			Assert.Empty(turn.Dialogs);
			turn.AssertNewGame();
		}

		[Fact]
		public void NewSettingsWaitForTheTurnAndStartANewGame()
		{
			var turn = new Turn(0, 0);
			var setting = turn.Play.mSetting.Clone();
			setting.mMasuCnt = 6;
			turn.Play.curStsMsg = text => turn.Request(() => { turn.Play.mNextSetting = setting; turn.Play.applyNextSetting(); });
			turn.Rows(0, 2);

			turn.Play.reversiPlay(0, 2);
			turn.Finish();

			Assert.Equal(8, turn.SizeSeenAfterRequest);
			Assert.Same(setting, turn.Play.mSetting);
			Assert.Equal(1, turn.Play.mReversi.getMasuSts(2, 2));
			Assert.Equal(-1, turn.Play.mReversi.getMasuSts(6, 6));
			Assert.Empty(turn.Dialogs);
			turn.AssertNewGame();
		}
	}
}
