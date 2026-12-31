using ReversiWpf;
using Xunit;

namespace ReversiWpf.Tests
{
	/// <summary>
	/// The result message of ReversiPlay at the end of a game.
	/// </summary>
	public class ReversiPlayEndTest
	{
		private const int AgainstCpu = 0;
		private const int TwoPlayers = 1;

		private static string Result(int mode, int player, int black, int white)
		{
			var play = new ReversiPlay();
			play.mSetting.mMode = mode;
			play.mSetting.mEndAnim = 0;
			play.mCurColor = player;
			play.mReversi.setMasuCnt(8);
			for (var y = 0; y < 8; y++)
			{
				for (var x = 0; x < 8; x++)
				{
					play.mReversi.setMasuStsForcibly(0, y, x);
				}
			}
			for (var x = 0; x < black; x++) play.mReversi.setMasuStsForcibly(1, 0, x);
			for (var x = 0; x < white; x++) play.mReversi.setMasuStsForcibly(2, 7, x);
			play.mReversi.AnalysisReversi(0, 0);
			var messages = "";
			play.viewMsgDlg = (title, msg) => messages += title + "|" + msg;

			play.reversiPlayEnd();
			play.reversiPlayEnd(); // the result is shown only once

			return messages;
		}

		[Theory]
		[InlineData(5, 4, "プレイヤー1の勝ちです。")]
		[InlineData(4, 5, "プレイヤー2の勝ちです。")]
		[InlineData(5, 5, "引き分けです。")]
		public void TwoPlayersSeeWhoWon(int black, int white, string result)
		{
			Assert.Equal(
				$"ゲーム終了|プレイヤー1 = {black} プレイヤー2 = {white}{result}",
				Result(TwoPlayers, 1, black, white));
		}

		[Theory]
		[InlineData(1, 5, 4, "あなたの勝ちです。")]
		[InlineData(1, 4, 5, "あなたの負けです。")]
		[InlineData(1, 5, 5, "引き分けです。")]
		[InlineData(2, 4, 5, "あなたの勝ちです。")]
		[InlineData(2, 5, 4, "あなたの負けです。")]
		[InlineData(2, 5, 5, "引き分けです。")]
		public void HumanAgainstCpuSeesTheirOwnResult(int player, int black, int white, string result)
		{
			Assert.Equal(
				$"ゲーム終了|プレイヤー1 = {black} プレイヤー2 = {white}{result}",
				Result(AgainstCpu, player, black, white));
		}
	}
}
