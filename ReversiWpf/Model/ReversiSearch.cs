////////////////////////////////////////////////////////////////////////////////
///	@file			ReversiSearch.cs
///	@brief			リバーシ試し打ちクラス実装ファイル
///
////////////////////////////////////////////////////////////////////////////////

using System;

namespace ReversiWpf
{
	////////////////////////////////////////////////////////////////////////////////
	///	@class		ReversiSearch
	///	@brief		乱数で最後まで試し打ちしてCPUの手を選択します
	///
	////////////////////////////////////////////////////////////////////////////////
	public class ReversiSearch
	{
		/// @brief 使用する色数です。
		/// @fn const int ColorCount
		private const int ColorCount = 2;
		/// @brief 盤の大きさです。
		/// @fn readonly int _size
		private readonly int _size;
		/// @brief 番兵を含む盤の幅です。
		/// @fn readonly int _width
		private readonly int _width;
		/// @brief 八方向の隣接位置です。
		/// @fn readonly int[] _steps
		private readonly int[] _steps;
		/// @brief 番兵を含む初期盤面です。
		/// @fn readonly int[] _start
		private readonly int[] _start;
		/// @brief 初期盤面の空き位置です。
		/// @fn readonly int[] _empty
		private readonly int[] _empty;
		/// @brief 試行中に使う盤面です。
		/// @fn readonly int[] _board
		private readonly int[] _board;
		/// @brief 試行中に使う空き位置です。
		/// @fn readonly int[] _free
		private readonly int[] _free;
		/// @brief 試したマスの数です。
		/// @fn int _tries
		private int _tries;
		/// @brief 試行に使う乱数です。
		/// @fn readonly Random _random
		private readonly Random _random;
		/// @brief 試行の中断判定です。
		/// @fn readonly Func<bool> _shouldStop
		private readonly Func<bool> _shouldStop;

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			コンストラクタ
		///	@fn				ReversiSearch(int[] stones, int size, Random random, Func<bool> shouldStop = null)
		///	@param[in]		stones			盤面
		///	@param[in]		size			盤の大きさ
		///	@param[in]		random			乱数
		///	@param[in]		shouldStop		中断判定
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		public ReversiSearch(int[] stones, int size, Random random, Func<bool> shouldStop = null)
		{
			this._size = size;
			this._width = size + 2;
			this._steps = new[] { -this._width - 1, -this._width, -this._width + 1, -1, 1, this._width - 1, this._width, this._width + 1 };
			this._start = new int[this._width * this._width];
			for (var i = 0; i < this._start.Length; i++) this._start[i] = -1;
			this._empty = new int[stones.Length];
			int emptyCount = 0;
			for (var square = 0; square < stones.Length; square++)
			{
				int at = (square / size + 1) * this._width + square % size + 1;
				this._start[at] = stones[square];
				if (stones[square] == ReversiConst.REVERSI_STS_NONE) this._empty[emptyCount++] = at;
			}
			this._board = new int[this._start.Length];
			this._free = new int[emptyCount];
			this._random = random;
			this._shouldStop = shouldStop;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			強さに応じて試すマスの数を返します
		///	@fn				static int budget(int type)
		///	@param[in]		type			CPUの強さ
		///	@return			試すマスの数。大きな盤ほど、1 つの手を試す回数は減ります
		////////////////////////////////////////////////////////////////////////////////
		public static int budget(int type)
		{
			return type == ReversiConst.DEF_TYPE_HARD ? 2000000 : 150000;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			最も勝率の高い手を選びます
		///	@fn				int best(int[] moves, int color, int budget)
		///	@param[in]		moves			合法手
		///	@param[in]		color			手番
		///	@param[in]		budget			試すマスの数
		///	@return			選んだマス
		////////////////////////////////////////////////////////////////////////////////
		public int best(int[] moves, int color, int budget)
		{
			if (moves.Length <= 1) return moves[0];
			var points = new int[moves.Length];
			this._tries = 0;
			do
			{
				if (this._shouldStop != null && this._shouldStop()) return moves[BestIndex(points)];
				for (var i = 0; i < moves.Length; i++)
				{
					points[i] += this.playout(moves[i], color);
				}
			} while (this._tries < budget);
			return moves[BestIndex(points)];
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			最も点数の高い先頭の手を返します
		///	@fn				int BestIndex(int[] points)
		///	@param[in]		points			評価点
		///	@return			配列位置
		////////////////////////////////////////////////////////////////////////////////
		private static int BestIndex(int[] points)
		{
			int best = 0;
			for (var i = 1; i < points.Length; i++) if (points[i] > points[best]) best = i;
			return best;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			一手打ってから全員が乱数で最後まで打ちます
		///	@fn				int playout(int first, int own)
		///	@param[in]		first			最初に打つマス
		///	@param[in]		own			最初に打つ色
		///	@return			単独一位なら2、同率一位なら1、それ以外は0
		////////////////////////////////////////////////////////////////////////////////
		private int playout(int first, int own)
		{
			Array.Copy(this._start, this._board, this._start.Length);
			Array.Copy(this._empty, this._free, this._free.Length);
			int left = this._free.Length;
			int color = own;
			int from = 0;
			for (; from < left && this._free[from] != (first / this._size + 1) * this._width + first % this._size + 1; from++) { }
			int skipped = 0;
			while (skipped < ColorCount && left > 0)
			{
				this._tries++;
				int chosen = -1;
				for (var n = 0; n < left; n++)
				{
					this._tries++;
					if (from >= left) from = 0;
					int at = this._free[from];
					for (var d = 0; d < this._steps.Length; d++)
					{
						int step = this._steps[d];
						int index = at + step;
						int stone = this._board[index];
						if (stone <= 0 || stone == color) continue;
						while (true)
						{
							index += step;
							stone = this._board[index];
							if (stone <= 0 || stone == color) break;
						}
						if (stone != color) continue;
						for (index -= step; index != at; index -= step) this._board[index] = color;
						chosen = from;
					}
					if (chosen >= 0) break;
					from++;
				}
				if (chosen < 0) skipped++;
				else
				{
					skipped = 0;
					this._board[this._free[chosen]] = color;
					this._free[chosen] = this._free[--left];
				}
				color = 3 - color;
				from = left > 1 ? this._random.Next(left) : 0;
			}
			int ownCount = 0;
			for (var i = 0; i < this._board.Length; i++) if (this._board[i] == own) ownCount++;
			int result = 2;
			for (var other = 1; other <= ColorCount; other++)
			{
				if (other == own) continue;
				int count = 0;
				for (var i = 0; i < this._board.Length; i++) if (this._board[i] == other) count++;
				if (count > ownCount) return 0;
				if (count == ownCount) result = 1;
			}
			return result;
		}
	}
}
