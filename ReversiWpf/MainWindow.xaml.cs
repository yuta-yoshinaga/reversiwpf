////////////////////////////////////////////////////////////////////////////////
///	@file			MainWindow.xaml.cs
///	@brief			MainWindow.xamlクラス
///	@author			Yuta Yoshinaga
///	@date			2017.10.20
///	$Version:		$
///	$Revision:		$
///
/// Copyright (c) 2017 Yuta Yoshinaga. All Rights reserved.
///
/// - 本ソフトウェアの一部又は全てを無断で複写複製（コピー）することは、
///   著作権侵害にあたりますので、これを禁止します。
/// - 本製品の使用に起因する侵害または特許権その他権利の侵害に関しては
///   当社は一切その責任を負いません。
///
////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Timers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Xml.Serialization;

namespace ReversiWpf
{
	////////////////////////////////////////////////////////////////////////////////
	///	@class		MainWindow
	///	@brief		MainWindow.xaml の相互作用ロジッククラス
	///
	////////////////////////////////////////////////////////////////////////////////
	public partial class MainWindow : Window
	{
		delegate void ViewMsgDlgDelegate(string title , string msg);
		delegate void DrawSingleDelegate(int y, int x, int sts, int bk, string text);
		delegate void CurColMsgDelegate(string text);
		delegate void CurStsMsgDelegate(string text);
		delegate void MovesDelegate(string text, bool canUndo);
		delegate void LastMoveDelegate(int y, int x);
		delegate void Reversi_ResizeEndDelegate(object sender, EventArgs e);

		public ReversiSetting m_AppSettings;								//!< アプリ設定
		public ReversiPlay m_ReversiPlay;									//!< リバーシ本体
		private static System.Timers.Timer aTimer;							//!< タイマー
		private System.Windows.Size oldSize;								//!< リサイズ前のサイズ
		private int[,] drawSts = new int[ReversiConst.DEF_MASU_CNT_MAX_VAL, ReversiConst.DEF_MASU_CNT_MAX_VAL];			//!< 描いたステータス
		private int[,] drawBk = new int[ReversiConst.DEF_MASU_CNT_MAX_VAL, ReversiConst.DEF_MASU_CNT_MAX_VAL];			//!< 描いた背景
		private string[,] drawText = new string[ReversiConst.DEF_MASU_CNT_MAX_VAL, ReversiConst.DEF_MASU_CNT_MAX_VAL];	//!< 描いたテキスト
		private int lastMoveY = -1;											//!< 最後に置いた石のY座標
		private int lastMoveX = -1;											//!< 最後に置いた石のX座標
		private ReversiRecord m_Record = new ReversiRecord();				//!< 戦績
		private ReversiCursor keyboardCursor = new ReversiCursor();		//!< キーボードカーソル
		private ReversiUpdater m_Updater;									//!< 更新確認

		[System.Runtime.InteropServices.DllImport("gdi32.dll")]
		public static extern bool DeleteObject(IntPtr hObject);				//!< gdi32.dllのDeleteObjectメソッドの使用を宣言する。

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			コンストラクタ
		///	@fn				MainWindow()
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public MainWindow()
		{
			InitializeComponent();
			this.Height = Math.Min(this.Height, SystemParameters.WorkArea.Height);
			this.Width = Math.Min(this.Width, SystemParameters.WorkArea.Width);
			oldSize.Width = 0;
			oldSize.Height = 0;

			System.IO.Directory.CreateDirectory(System.Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + "\\Y.Y Magic\\ReversiWpf");
			string setPath = System.Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + "\\Y.Y Magic\\ReversiWpf\\" + "AppSetting.xml";
			try
			{
				this.m_AppSettings = this.LoadSettingXml(setPath);
				if(this.m_AppSettings == null)
				{
					this.m_AppSettings = new ReversiSetting();
					this.SaveSettingXml(setPath,ref this.m_AppSettings);
				}
				this.m_ReversiPlay = new ReversiPlay();
				this.m_ReversiPlay.mSetting = this.m_AppSettings;
				this.m_ReversiPlay.viewMsgDlg = this.ViewMsgDlg;
				this.m_ReversiPlay.drawSingle = this.DrawSingle;
				this.m_ReversiPlay.curColMsg = this.CurColMsg;
				this.m_ReversiPlay.curStsMsg = this.CurStsMsg;
				this.m_ReversiPlay.moves = this.MovesMsg;
				this.m_ReversiPlay.lastMove = this.LastMoveMsg;
				this.m_ReversiPlay.gameResult = this.GameResultMsg;
				this.applyTheme();
				this.m_Record = this.LoadXmlFile<ReversiRecord>(this.GetDataPath("Record.xml")) ?? new ReversiRecord();
				this.UpdateWindowTitle();
				ReversiSave save = this.LoadXmlFile<ReversiSave>(this.GetDataPath("Save.xml"));
				this.appInit();
				Task newTask = new Task(() => { if (!this.m_ReversiPlay.restore(save)) this.m_ReversiPlay.reset(); });
				newTask.Start();
				this.m_Updater = this.createUpdater();
				Task updateTask = new Task(() => this.m_Updater.startup());
				updateTask.Start();
			}
			catch (Exception ex)
			{
				System.Console.WriteLine("MainWindow(1) : " + ex.Message);
				System.Console.WriteLine("MainWindow(1) : " + ex.StackTrace);
			}
		}

		/// @brief MainWindow用の更新処理を作成します。
		/// @fn ReversiUpdater createUpdater()
		private ReversiUpdater createUpdater()
		{
			var exePath = Assembly.GetExecutingAssembly().Location;
			var version = FileVersionInfo.GetVersionInfo(exePath);
			var updater = new ReversiUpdater();
			updater.mVersion = version.FileMajorPart + "." + version.FileMinorPart + "." + version.FileBuildPart;
			updater.mInstalled = File.Exists(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(exePath), "unins000.exe"));
			updater.mFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ReversiWpf-update");
			updater.fetch = this.fetchUpdate;
			updater.download = this.downloadUpdate;
			updater.start = (path, args) => Process.Start(new ProcessStartInfo(path, args) { UseShellExecute = false });
			updater.ask = this.askUpdate;
			updater.tell = this.tellUpdate;
			updater.otherCopyOpen = this.isOtherCopyOpen;
			updater.openPage = url => Process.Start(url);
			updater.quit = () => Dispatcher.Invoke(() => Application.Current.Shutdown());
			updater.load = () => this.LoadXmlFile<ReversiUpdateState>(this.GetDataPath("Update.xml"));
			updater.save = value => this.SaveXmlFile(this.GetDataPath("Update.xml"), value);
			updater.now = () => DateTime.UtcNow;
			return updater;
		}

		/// @brief 同じ実行ファイルの別プロセスが起動中か確認します。
		/// @fn bool isOtherCopyOpen()
		/// @return 別の実行ファイルが起動中なら true
		private bool isOtherCopyOpen()
		{
			string exePath;
			int currentId;
			try
			{
				exePath = Assembly.GetExecutingAssembly().Location;
				using (var current = Process.GetCurrentProcess()) currentId = current.Id;
			}
			catch { return false; }
			var processName = System.IO.Path.GetFileNameWithoutExtension(exePath);
			Process[] processes;
			try { processes = Process.GetProcessesByName(processName); }
			catch { return false; }
			var found = false;
			foreach (var process in processes)
			{
				using (process)
				{
					try
					{
						if (process.Id != currentId && string.Equals(process.MainModule.FileName, exePath, StringComparison.OrdinalIgnoreCase)) found = true;
					}
					catch { }
				}
			}
			return found;
		}

		/// @brief リリース情報を取得します。
		/// @fn string fetchUpdate(string url)
		private string fetchUpdate(string url)
		{
			ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
			var request = (HttpWebRequest)WebRequest.Create(url);
			request.UserAgent = "ReversiWpf";
			request.Accept = "application/vnd.github+json";
			request.Timeout = 15000;
			request.ReadWriteTimeout = 15000;
			using (var response = (HttpWebResponse)request.GetResponse())
			using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
			{
				return reader.ReadToEnd();
			}
		}

		/// @brief 更新ファイルを保存します。
		/// @fn void downloadUpdate(string url, string path)
		private void downloadUpdate(string url, string path)
		{
			var request = (HttpWebRequest)WebRequest.Create(url);
			request.UserAgent = "ReversiWpf";
			request.Timeout = 30000;
			request.ReadWriteTimeout = 30000;
			using (var response = (HttpWebResponse)request.GetResponse())
			using (var input = response.GetResponseStream())
			using (var output = File.Create(path))
			{
				input.CopyTo(output);
			}
		}

		/// @brief 更新の確認ダイアログを表示します。
		/// @fn bool askUpdate(string message)
		private bool askUpdate(string message)
		{
			bool result = false;
			Dispatcher.Invoke(() =>
			{
				var owner = this.findVisibleSettingWindow() as Window ?? this;
				result = MessageBox.Show(owner, message, "更新", MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.No) == MessageBoxResult.Yes;
			});
			return result;
		}

		/// @brief 更新の結果を表示します。
		/// @fn void tellUpdate(string message)
		private void tellUpdate(string message)
		{
			Dispatcher.Invoke(() => MessageBox.Show(this.findVisibleSettingWindow() as Window ?? this, message, "更新", MessageBoxButton.OK, MessageBoxImage.Information));
		}

		/// @brief 表示中の設定ウィンドウを探します。
		/// @fn SettingWindow findVisibleSettingWindow()
		private SettingWindow findVisibleSettingWindow()
		{
			foreach (Window window in OwnedWindows)
			{
				var setting = window as SettingWindow;
				if (setting != null && setting.IsVisible) return setting;
			}
			return null;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			BITMAPかImageSourceに変換
		///	@fn				ImageSource ToImageSource(Bitmap bmp)
		///	@param[in]		Bitmap bmp
		///	@return			ImageSource
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public ImageSource ToImageSource(Bitmap bmp)
		{
			var handle = bmp.GetHbitmap();
			try
			{
				return Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
			}
			finally { DeleteObject(handle); }
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			設定XMLファイルロード
		///	@fn				ReversiSetting LoadSettingXml(string path)
		///	@param[in]		string path		設定XMLファイルパス
		///	@return			ReversiSettingオブジェクトインスタンス
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public ReversiSetting LoadSettingXml(string path)
		{
			ReversiSetting ret = null;
			try
			{
				// *** XMLをReversiSettingオブジェクトに読み込む *** //
				XmlSerializer serializer = new XmlSerializer(typeof(ReversiSetting));
				ret = new ReversiSetting();

				using (FileStream fsr = new FileStream(path, FileMode.Open))
				{
					// *** XMLファイルを読み込み、逆シリアル化（復元）する *** //
					ret = (ReversiSetting)serializer.Deserialize(fsr);
				}
			}
			catch (Exception ex)
			{
				System.Console.WriteLine("LoadSettingXml() : " + ex.Message);
				System.Console.WriteLine("LoadSettingXml() : " + ex.StackTrace);
				ret = null;
			}
			return ret;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			設定XMLファイルセーブ
		///	@fn				int SaveSettingXml(string path,ReversiSetting appSet)
		///	@param[in]		string path			設定XMLファイルパス
		///	@param[out]		ReversiSetting appSet	設定XMLファイルオブジェクト
		///	@return			0 : 成功 それ以外 : 失敗
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public int SaveSettingXml(string path,ref ReversiSetting appSet)
		{
			int ret = 0;
			try
			{
				// *** XMLをReversiSettingオブジェクトに読み込む *** //
				XmlSerializer serializer = new XmlSerializer(typeof(ReversiSetting));

				// *** カレントディレクトリに"AppSetting.xml"というファイルで書き出す *** //
				FileStream fsw = new FileStream(path, FileMode.Create);

				// *** オブジェクトをシリアル化してXMLファイルに書き込む *** //
				serializer.Serialize(fsw, appSet);
				fsw.Close();
			}
			catch (Exception exl)
			{
				System.Console.WriteLine("SaveSettingXml() : " + exl.Message);
				System.Console.WriteLine("SaveSettingXml() : " + exl.StackTrace);
				ret = -1;
			}
			return ret;
		}

		/// @brief アプリデータファイルのパスを取得します。
		/// @fn string GetDataPath(string name)
		private string GetDataPath(string name)
		{
			return System.Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + "\\Y.Y Magic\\ReversiWpf\\" + name;
		}

		/// @brief XMLファイルを読み込みます。
		/// @fn T LoadXmlFile<T>(string path)
		private T LoadXmlFile<T>(string path) where T : class
		{
			if (!File.Exists(path)) return null;
			try
			{
				using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
				{
					return (T)new XmlSerializer(typeof(T)).Deserialize(stream);
				}
			}
			catch (Exception ex)
			{
				// *** 壊れたファイルは無いものとして扱う *** //
				System.Console.WriteLine("LoadXmlFile() : " + ex.Message);
				return null;
			}
		}

		/// @brief XMLファイルを一時ファイル経由で保存します。
		/// @fn void SaveXmlFile<T>(string path, T value)
		private void SaveXmlFile<T>(string path, T value)
		{
			string temp = path + ".tmp";
			try
			{
				using (FileStream stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
				{
					new XmlSerializer(typeof(T)).Serialize(stream, value);
				}
				if (File.Exists(path)) File.Replace(temp, path, null);
				else File.Move(temp, path);
			}
			catch (Exception ex)
			{
				System.Console.WriteLine("SaveXmlFile() : " + ex.Message);
			}
		}

		/// @brief 対局の続きを保存します。
		/// @fn void SaveGame()
		private void SaveGame()
		{
			ReversiSave save = this.m_ReversiPlay.getSave();
			if (save != null)
			{
				this.SaveXmlFile(this.GetDataPath("Save.xml"), save);
				return;
			}
			try
			{
				File.Delete(this.GetDataPath("Save.xml"));
			}
			catch (Exception ex)
			{
				System.Console.WriteLine("SaveGame() : " + ex.Message);
			}
		}

		/// @brief 対局結果を戦績に加えて題名を更新します。
		/// @fn void GameResultMsg(int winner, int player, int level)
		private void GameResultMsg(int winner, int player, int level)
		{
			this.SaveGame();
			if (player == 0) return;
			ReversiRecord record = this.LoadXmlFile<ReversiRecord>(this.GetDataPath("Record.xml"));
			if (record != null) this.m_Record = record;
			this.m_Record.add(winner, player, level);
			this.SaveXmlFile(this.GetDataPath("Record.xml"), this.m_Record);
			Dispatcher.Invoke(new Action(this.UpdateWindowTitle));
		}

		/// @brief 現在の戦績を題名に表示します。
		/// @fn void UpdateWindowTitle()
		private void UpdateWindowTitle()
		{
			string[] names = { "弱い", "普通", "強い", "やや強い" };
			int type = this.m_AppSettings.mType;
			string title = "Reversi";
			if (this.m_AppSettings.mMode == ReversiConst.DEF_MODE_ONE && type >= 0 && type < names.Length)
			{
				title += " - " + names[type] + " " + this.m_Record.getWin(type) + "勝 " + this.m_Record.getDraw(type) + "分 " + this.m_Record.getLose(type) + "敗";
			}
			this.Title = title;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			アプリ初期化
		///	@fn				void appInit()
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void appInit()
		{
			// *** tableLayoutPanelの最適化 *** //
			System.Windows.Size formSize = new System.Windows.Size();
			formSize.Width = this.ActualWidth;
			formSize.Height = this.ActualHeight;
			System.Windows.Size tblSize = new System.Windows.Size();
			tblSize.Width = this.grid_reversi_fields.ActualWidth;
			tblSize.Height = this.grid_reversi_fields.ActualHeight;

			System.Windows.Size curSize = tblSize;
			float cellSizeAll = (float)curSize.Height;
			if (curSize.Width < cellSizeAll) cellSizeAll = (float)curSize.Width;
			float cellSize = cellSizeAll / (float)this.m_AppSettings.mMasuCnt;
			float per = cellSize / cellSizeAll * 100F;
			this.grid_reversi_fields.Visibility = Visibility.Collapsed;
			for (int i = 0; i < ReversiConst.DEF_MASU_CNT_MAX_VAL;i++)
			{
				for (int j = 0; j < ReversiConst.DEF_MASU_CNT_MAX_VAL;j++)
				{
					UIElement c = (UIElement)this.grid_reversi_fields.Children.Cast<UIElement>().First(e => Grid.GetRow(e) == i && Grid.GetColumn(e) == j);
					if (c != null)
					{
						if( i < this.m_AppSettings.mMasuCnt && j < this.m_AppSettings.mMasuCnt)
						{
							c.Visibility = Visibility.Visible;
						}
						else
						{
							c.Visibility = Visibility.Collapsed;
						}
					}
					// *** テーブルの列サイズを調整 *** //
					if(j < this.m_AppSettings.mMasuCnt)
					{
						this.grid_reversi_fields.ColumnDefinitions[j].Width = new GridLength(2.0, GridUnitType.Star);
					}
					else
					{
						this.grid_reversi_fields.ColumnDefinitions[j].Width = new GridLength(0.0, GridUnitType.Star);
					}
				}
				// *** テーブルの行サイズを調整 *** //
				if(i < this.m_AppSettings.mMasuCnt)
				{
					this.grid_reversi_fields.RowDefinitions[i].Height = new GridLength(2.0, GridUnitType.Star);
				}
				else
				{
					this.grid_reversi_fields.RowDefinitions[i].Height = new GridLength(0.0, GridUnitType.Star);
				}
			}
			this.grid_reversi_fields.Visibility = Visibility.Visible;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			メッセージダイアログ
		///	@fn				void ViewMsgDlg(string title , string msg)
		///	@param[in]		string title	タイトル
		///	@param[in]		string msg		メッセージ
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void ViewMsgDlg(string title , string msg)
		{
            Dispatcher.Invoke(new ViewMsgDlgDelegate(ViewMsgDlgLocal), title, msg);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			メッセージダイアログ
		///	@fn				void ViewMsgDlgLocal(string title , string msg)
		///	@param[in]		string title	タイトル
		///	@param[in]		string msg		メッセージ
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void ViewMsgDlgLocal(string title , string msg)
		{
			// *** 親を決めないと、別のアプリの使用中に出たメッセージが本体の裏に隠れる *** //
			Window owner = this.OwnedWindows.Cast<Window>().LastOrDefault(w => w.IsVisible) ?? this;
			MessageBox.Show(owner, msg, title, MessageBoxButton.OK, MessageBoxImage.Information);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			1マス描画
		///	@fn				void DrawSingle(int y, int x, int sts, int bk, string text)
		///	@param[in]		int y		Y座標
		///	@param[in]		int x		X座標
		///	@param[in]		int sts		ステータス
		///	@param[in]		int bk		背景
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void DrawSingle(int y, int x, int sts, int bk, string text)
		{
            Dispatcher.Invoke(new DrawSingleDelegate(DrawSingleLocal), y, x, sts, bk, text);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			1マス描画
		///	@fn				void DrawSingleLocal(int y, int x, int sts, int bk, string text)
		///	@param[in]		int y		Y座標
		///	@param[in]		int x		X座標
		///	@param[in]		int sts		ステータス
		///	@param[in]		int bk		背景
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void DrawSingleLocal(int y, int x, int sts, int bk, string text)
		{
			// *** 印だけを描き直せるように覚えておく *** //
			this.drawSts[y, x] = sts;
			this.drawBk[y, x] = bk;
			this.drawText[y, x] = text;
			Canvas curPict = (Canvas) this.grid_reversi_fields.Children.Cast<UIElement>().First(e => Grid.GetRow(e) == y && Grid.GetColumn(e) == x);
			if(
				curPict != null
				&& !Double.IsNaN(curPict.ActualWidth)
				&& !Double.IsNaN(curPict.ActualHeight)
				&& ((int)curPict.ActualWidth != 0)
				&& ((int)curPict.ActualHeight != 0)
			)
			{
				// 描画先とするImageオブジェクトを作成する
				Bitmap canvas = new Bitmap((int)curPict.ActualWidth, (int)curPict.ActualHeight);
				// ImageオブジェクトのGraphicsオブジェクトを作成する
				Graphics g = Graphics.FromImage(canvas);
				g.SmoothingMode = SmoothingMode.HighQuality;
                System.Drawing.Pen curPen1 = new System.Drawing.Pen(m_AppSettings.mBorderColor,2);
				// Brushオブジェクトの作成
				SolidBrush curBru1 = null;
				SolidBrush curBru2 = null;
				SolidBrush curBru3 = null;
                System.Drawing.Color curBkColor = m_AppSettings.mBackGroundColor;
				byte tmpA = curBkColor.A;
				byte tmpR = curBkColor.R;
				byte tmpG = curBkColor.G;
				byte tmpB = curBkColor.B;
                System.Drawing.Color curBkColorRev;

				if (bk == 1) {
					// *** cell_back_blue *** //
					tmpG -= 127;
					if (tmpG < 0) tmpG += 255;
					tmpB += 255;
					if (255 < tmpB) tmpB -= 255;
					curBkColor = System.Drawing.Color.FromArgb(tmpA, tmpR, tmpG, tmpB);
				}
				else if (bk == 2) {
					// *** cell_back_red *** //
					tmpR += 255;
					if(255 < tmpR) tmpR -= 255;
					tmpG -= 127;
					if(tmpG < 0) tmpG += 255;
					tmpB -= 127;
					if(tmpB < 0) tmpB += 255;
					curBkColor = System.Drawing.Color.FromArgb(tmpA, tmpR, tmpG, tmpB);
			    } else if (bk == 3) {
					// *** cell_back_magenta *** //
					tmpR += 255;
					if(255 < tmpR) tmpR -= 255;
					tmpB += 255;
					if(255 < tmpB) tmpB -= 255;
					curBkColor = System.Drawing.Color.FromArgb(tmpA, tmpR, tmpG, tmpB);
			    } else {
					// *** cell_back_green *** //
					curBkColor = System.Drawing.Color.FromArgb(tmpA, tmpR, tmpG, tmpB);
			    }
				curBru1 = new SolidBrush(curBkColor);
				HslColor workCol = HslColor.FromRgb(curBkColor);
				float h = workCol.H + 180F;
				if (359F < h) h -= 360F;
				curBkColorRev = HslColor.ToRgb(new HslColor(h, workCol.S, workCol.L));
				curBru3 = new SolidBrush(curBkColorRev);

				if (sts == ReversiConst.REVERSI_STS_NONE)
				{
				}
				else if (sts == ReversiConst.REVERSI_STS_BLACK)
				{
					curBru2 = new SolidBrush(m_AppSettings.mPlayerColor1);
				}
				else if (sts == ReversiConst.REVERSI_STS_WHITE)
				{
					curBru2 = new SolidBrush(m_AppSettings.mPlayerColor2);
				}

				// 位置(x, y)にActualWidth x ActualHeightの四角を描く
				g.FillRectangle(curBru1, 0, 0, (float)curPict.ActualWidth, (float)curPict.ActualHeight);
				// 位置(x, y)にActualWidth x ActualHeightの四角を描く
				g.DrawRectangle(curPen1, 0, 0, (float)curPict.ActualWidth, (float)curPict.ActualHeight);
				// 先に描いた四角に内接する楕円を黒で描く
				if(curBru2 != null) g.FillEllipse(curBru2, 2, 2, (float)curPict.ActualWidth - 4, (float)curPict.ActualHeight - 4);

				if (y == this.lastMoveY && x == this.lastMoveX && sts != ReversiConst.REVERSI_STS_NONE) {
					float diameter = (float)Math.Max(2.0, Math.Min(curPict.ActualWidth, curPict.ActualHeight) / 4.0);
					float markX = ((float)curPict.ActualWidth - diameter) / 2.0F;
					float markY = ((float)curPict.ActualHeight - diameter) / 2.0F;
					using (SolidBrush markBrush = new SolidBrush(System.Drawing.Color.DarkOrange))
					using (System.Drawing.Pen markPen = new System.Drawing.Pen(System.Drawing.Color.White, 1.0F)) {
						g.FillEllipse(markBrush, markX, markY, diameter, diameter);
						g.DrawEllipse(markPen, markX, markY, diameter, diameter);
					}
				}
				if (text != null && text.Length != 0 && text != "0")
				{
					// フォントオブジェクトの作成
					int fntSize = (int)curPict.ActualWidth;
					if(curPict.ActualHeight < fntSize) fntSize = (int)curPict.ActualHeight;
					fntSize = (int)((double)fntSize * 0.75);
					fntSize /= text.Length;
					if (fntSize < 8) fntSize = 8;
					Font fnt = new Font("MS UI Gothic", fntSize);
                    System.Drawing.Rectangle rect1 = new System.Drawing.Rectangle(0, 0, (int)curPict.ActualWidth, (int)curPict.ActualHeight);
					StringFormat stringFormat = new StringFormat();
					stringFormat.Alignment = StringAlignment.Center;
					stringFormat.LineAlignment = StringAlignment.Center;
					g.DrawString(text, fnt, curBru3, rect1, stringFormat);
					stringFormat.Dispose();
					//リソースを解放する
					fnt.Dispose();
				}
				if (this.keyboardCursor.visible && this.keyboardCursor.y == y && this.keyboardCursor.x == x) {
					using (System.Drawing.Pen cursorPen = new System.Drawing.Pen(System.Drawing.Color.Orange, 3.0F)) g.DrawRectangle(cursorPen, 2, 2, (float)curPict.ActualWidth - 4, (float)curPict.ActualHeight - 4);
				}
				// リソースを解放する
				g.Dispose();
				curPen1.Dispose();
				curBru1.Dispose();
				if(curBru2 != null) curBru2.Dispose();
				curBru3.Dispose();
				// curPictに表示する
				System.Windows.Controls.Image img = new System.Windows.Controls.Image();
				img.Source = this.ToImageSource(canvas);
				img.Width = canvas.Width;
				img.Height = canvas.Height;
				canvas.Dispose();
				Canvas.SetLeft(img, 0);
				Canvas.SetTop(img, 0);
				curPict.Children.Clear();
				curPict.Children.Add(img);
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			現在の色メッセージ
		///	@fn				void CurColMsg(string text)
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void CurColMsg(string text)
		{
            Dispatcher.Invoke(new CurColMsgDelegate(CurColMsgLocal), text);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			現在の色メッセージ
		///	@fn				void CurColMsgLocal(string text)
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void CurColMsgLocal(string text)
		{
			this.label_sts1.Content = text;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			現在のステータスメッセージ
		///	@fn				void CurStsMsg(string text)
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void CurStsMsg(string text)
		{
			Dispatcher.Invoke(new CurStsMsgDelegate(CurStsMsgLocal), text);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			現在のステータスメッセージ
		///	@fn				void CurStsMsgLocal(string text)
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void CurStsMsgLocal(string text)
		{
			this.label_sts2.Content = text;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			マスクリック
		///	@fn				void pictureBox_Click(object sender, MouseButtonEventArgs e)
		///	@param[in]		object sender
		///	@param[in]		MouseButtonEventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void pictureBox_Click(object sender, MouseButtonEventArgs e)
		{
			this.HideMovesFocus();
			this.HideKeyboardCursor();
			int x = Grid.GetColumn((UIElement)sender);
			int y = Grid.GetRow((UIElement)sender);
			this.PlaySquare(y, x);
		}

		/// @brief 棋譜欄がフォーカス中ならウィンドウへ移します。
		/// @fn void HideMovesFocus()
		private void HideMovesFocus()
		{
			if (!this.textBoxMoves.IsKeyboardFocusWithin) return;
			// *** 覚えている棋譜欄へフォーカスが戻らないように、先に忘れさせる *** //
			FocusManager.SetFocusedElement(this, null);
			Keyboard.Focus(this);
		}

		/// @brief 指定したマスを非同期で打ちます。
		/// @fn void PlaySquare(int y, int x)
		private void PlaySquare(int y, int x)
		{
			Task newTask = new Task(() => { this.m_ReversiPlay.reversiPlay(y, x); });
			newTask.Start();
		}

		/// @brief キーボードカーソルを前後のマスに描画します。
		/// @fn void RefreshKeyboardCursor(int oldY, int oldX)
		private void RefreshKeyboardCursor(int oldY, int oldX)
		{
			if (oldY >= 0) this.DrawSingleLocal(oldY, oldX, this.drawSts[oldY, oldX], this.drawBk[oldY, oldX], this.drawText[oldY, oldX]);
			if (this.keyboardCursor.visible) this.DrawSingleLocal(this.keyboardCursor.y, this.keyboardCursor.x, this.drawSts[this.keyboardCursor.y, this.keyboardCursor.x], this.drawBk[this.keyboardCursor.y, this.keyboardCursor.x], this.drawText[this.keyboardCursor.y, this.keyboardCursor.x]);
		}

		/// @brief キーボードカーソルを隠します。
		/// @fn void HideKeyboardCursor()
		private void HideKeyboardCursor()
		{
			if (!this.keyboardCursor.visible) return;
			int y = this.keyboardCursor.y;
			int x = this.keyboardCursor.x;
			this.keyboardCursor.hide();
			this.RefreshKeyboardCursor(y, x);
		}

		/// @brief キーボード入力を処理します。
		/// @fn void Window_PreviewKeyDown(object sender, KeyEventArgs e)
		private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
		{
			if (e.Key == Key.Tab) {
				this.HideKeyboardCursor();
				return;
			}
			if (e.Key == Key.Escape) {
				this.HideKeyboardCursor();
				this.HideMovesFocus();
				e.Handled = true;
				return;
			}
			if (e.Key == Key.F2) {
				this.btn_reset_Click(this.btn_reset, new RoutedEventArgs());
				e.Handled = true;
				return;
			}
			if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && e.Key == Key.Z) {
				if (this.btn_undo.IsEnabled) this.btn_undo_Click(this.btn_undo, new RoutedEventArgs());
				e.Handled = true;
				return;
			}
			if (this.textBoxMoves.IsKeyboardFocusWithin) return;
			int dy = e.Key == Key.Up ? -1 : e.Key == Key.Down ? 1 : 0;
			int dx = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : 0;
			if (dy != 0 || dx != 0) {
				int oldY = this.keyboardCursor.visible ? this.keyboardCursor.y : -1;
				int oldX = this.keyboardCursor.visible ? this.keyboardCursor.x : -1;
				this.keyboardCursor.move(dy, dx, this.m_AppSettings.mMasuCnt);
				this.RefreshKeyboardCursor(oldY, oldX);
				e.Handled = true;
				return;
			}
			if (this.keyboardCursor.visible && (e.Key == Key.Enter || e.Key == Key.Space)) {
				this.PlaySquare(this.keyboardCursor.y, this.keyboardCursor.x);
				e.Handled = true;
			}
		}

		/// @brief 現在のテーマを画面に反映します。
		/// @fn void applyTheme()
		private void applyTheme()
		{
			ReversiTheme theme = ReversiTheme.get(this.m_AppSettings.mTheme);
			Button[] buttons = { this.btn_reset, this.btn_undo, this.btn_setting };
			if (this.m_AppSettings.mTheme == 0) {
				this.ClearValue(BackgroundProperty);
				this.grid_reversi_fields.ClearValue(BackgroundProperty);
				this.label_sts1.ClearValue(ForegroundProperty);
				this.label_sts2.ClearValue(ForegroundProperty);
				this.textBoxMoves.ClearValue(BackgroundProperty);
				this.textBoxMoves.ClearValue(ForegroundProperty);
				foreach (Button button in buttons) {
					button.Style = null;
					button.ClearValue(BackgroundProperty);
					button.ClearValue(ForegroundProperty);
				}
			} else {
				this.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(theme.window.A, theme.window.R, theme.window.G, theme.window.B));
				this.grid_reversi_fields.Background = this.Background;
				SolidColorBrush text = new SolidColorBrush(System.Windows.Media.Color.FromArgb(theme.text.A, theme.text.R, theme.text.G, theme.text.B));
				SolidColorBrush buttonColor = new SolidColorBrush(System.Windows.Media.Color.FromArgb(theme.button.A, theme.button.R, theme.button.G, theme.button.B));
				this.label_sts1.Foreground = text;
				this.label_sts2.Foreground = text;
				this.textBoxMoves.Background = buttonColor;
				this.textBoxMoves.Foreground = text;
				foreach (Button button in buttons) {
					button.Style = (Style)this.FindResource("ThemeButton");
					button.Background = buttonColor;
					button.Foreground = text;
				}
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief				棋譜表示を更新
		///	@fn				void MovesMsg(string text, bool canUndo)
		///	@param[in]		string text	棋譜
		///	@param[in]		bool canUndo	待った可否
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		private void MovesMsg(string text, bool canUndo)
		{
			this.SaveGame();
			Dispatcher.Invoke(new MovesDelegate(MovesMsgLocal), text, canUndo);
		}

		private void MovesMsgLocal(string text, bool canUndo)
		{
			this.textBoxMoves.Text = text;
			this.textBoxMoves.CaretIndex = this.textBoxMoves.Text.Length;
			this.textBoxMoves.ScrollToEnd();
			this.textBoxMoves.ScrollToHorizontalOffset(double.MaxValue);
			this.btn_undo.IsEnabled = canUndo;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief				最後に置いた石の印を更新
		///	@fn				void LastMoveMsg(int y, int x)
		///	@param[in]		int y		Y座標
		///	@param[in]		int x		X座標
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		private void LastMoveMsg(int y, int x)
		{
			Dispatcher.Invoke(new LastMoveDelegate(LastMoveMsgLocal), y, x);
		}

		private void LastMoveMsgLocal(int y, int x)
		{
			int oldY = this.lastMoveY;
			int oldX = this.lastMoveX;
			this.lastMoveY = y;
			this.lastMoveX = x;
			if (oldY >= 0) this.DrawSingleLocal(oldY, oldX, this.drawSts[oldY, oldX], this.drawBk[oldY, oldX], this.drawText[oldY, oldX]);
			if (y >= 0) this.DrawSingleLocal(y, x, this.drawSts[y, x], this.drawBk[y, x], this.drawText[y, x]);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief				待ったクリック
		///	@fn				void btn_undo_Click(object sender, RoutedEventArgs e)
		///	@param[in]		object sender
		///	@param[in]		RoutedEventArgs e
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		private void btn_undo_Click(object sender, RoutedEventArgs e)
		{
			Task newTask = new Task(() => { this.m_ReversiPlay.undo(); });
			newTask.Start();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リセットクリック
		///	@fn				void btn_reset_Click(object sender, RoutedEventArgs e)
		///	@param[in]		object sender
		///	@param[in]		RoutedEventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void btn_reset_Click(object sender, RoutedEventArgs e)
		{
			this.appInit();
			Task newTask = new Task( () => { this.m_ReversiPlay.reset(); } );
			newTask.Start();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			セッティングクリック
		///	@fn				void button2_Click(object sender, RoutedEventArgs e)
		///	@param[in]		object sender
		///	@param[in]		RoutedEventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void btn_setting_Click(object sender, RoutedEventArgs e)
		{
			this.HideKeyboardCursor();
			System.IO.Directory.CreateDirectory(System.Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + "\\Y.Y Magic\\ReversiWpf");
			string setPath = System.Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + "\\Y.Y Magic\\ReversiWpf\\" + "AppSetting.xml";

			SettingWindow form = new SettingWindow(this.m_AppSettings.Clone(), this.m_Updater);
			form.Owner = this;
			if (form.ShowDialog() != true) return;

			this.m_AppSettings = form.mSetting;
			this.applyTheme();
			SaveSettingXml(setPath,ref this.m_AppSettings);
			this.UpdateWindowTitle();

			// *** フォームが必要なくなったところで、Disposeを呼び出す *** //
			this.m_ReversiPlay.mNextSetting = this.m_AppSettings;
			this.appInit();
			Task newTask = new Task(() =>
			{
				System.Threading.Thread.Sleep(500);
				this.m_ReversiPlay.applyNextSetting();
			});
			newTask.Start();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リサイズ終了イベント
		///	@fn				void Reversi_Resize(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void Reversi_ResizeEnd(object sender, EventArgs e)
		{
			// *** リサイズ終了後、再描画とレイアウトロジックを実行する *** //
			System.Console.WriteLine("Reversi_ResizeEnd() : ");

			System.Windows.Size curSize = new System.Windows.Size();
			curSize.Width = this.ActualWidth;
			curSize.Height = this.ActualHeight;
			if(oldSize.Width != curSize.Width || oldSize.Height != curSize.Height)
			{
				// *** ちらつき防止のためウィンドウサイズ変更されたときのみ再描画 *** //
				oldSize.Width = curSize.Width;
				oldSize.Height = curSize.Height;
				this.appInit();
				Task newTask = new Task( () => { this.m_ReversiPlay.drawUpdateForcibly(this.m_AppSettings.mAssist); } );
				newTask.Start();
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			ウィンドウサイズ変更
		///	@fn				void Window_SizeChanged(object sender, SizeChangedEventArgs e)
		///	@param[in]		object sender
		///	@param[in]		SizeChangedEventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			System.Console.WriteLine("Window_SizeChanged() : ");

			// Create a timer with a 0.1 second interval.
			double interval = 100.0;
			if(aTimer != null)
			{
				// *** タイマーキャンセル *** //
				aTimer.Enabled = false;
			}
			aTimer = new System.Timers.Timer(interval);
			// Hook up the event handler for the Elapsed event.
			aTimer.Elapsed += new ElapsedEventHandler(OnTimedEvent);
			// Only raise the event the first time Interval elapses.
			aTimer.AutoReset = false;
			aTimer.Enabled = true;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			タイマーイベント
		///	@fn				void OnTimedEvent(object source, ElapsedEventArgs e)
		///	@param[in]		object source
		///	@param[in]		ElapsedEventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void OnTimedEvent(object source, ElapsedEventArgs e)
		{
			Dispatcher.Invoke(new Reversi_ResizeEndDelegate(this.Reversi_ResizeEnd), source, e);
		}
	}
}
