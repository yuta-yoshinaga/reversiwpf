using System;

namespace ReversiWpf
{
	/// @brief 更新確認の設定と最終確認時刻を表します。
	/// @fn class ReversiUpdateState
	public class ReversiUpdateState
	{
		/// @brief 起動時に自動で更新を確認するかどうか
		/// @fn bool mAuto
		public bool mAuto = true;

		/// @brief 最後に更新を確認した UTC 時刻
		/// @fn DateTime mLastCheck
		public DateTime mLastCheck = DateTime.MinValue;
	}
}
