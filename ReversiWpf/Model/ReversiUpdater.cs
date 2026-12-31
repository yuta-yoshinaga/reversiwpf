using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ReversiWpf
{
	/// @brief アプリケーション本体から独立して更新を確認します。
	/// @fn class ReversiUpdater
	public class ReversiUpdater
	{
		private const string Api = "https://api.github.com/repos/yuta-yoshinaga/reversiwpf/releases/latest";
		private const string Page = "https://github.com/yuta-yoshinaga/reversiwpf/releases/";
		private readonly object gate = new object();
		private bool running;
		private bool manualPending;

		/// @brief 現在のアプリケーション版
		/// @fn string mVersion
		public string mVersion { get; set; }
		/// @brief インストーラーから導入されたかどうか
		/// @fn bool mInstalled
		public bool mInstalled { get; set; }
		/// @brief 一時インストーラーの保存先
		/// @fn string mFolder
		public string mFolder { get; set; }
		/// @brief URLからリリース情報を取得します。
		/// @fn Func<string, string> fetch
		public Func<string, string> fetch { get; set; }
		/// @brief URLからファイルを保存します。
		/// @fn Action<string, string> download
		public Action<string, string> download { get; set; }
		/// @brief インストーラーを開始します。
		/// @fn Action<string, string> start
		public Action<string, string> start { get; set; }
		/// @brief 利用者に確認し、回答を返します。
		/// @fn Func<string, bool> ask
		public Func<string, bool> ask { get; set; }
		/// @brief 利用者にメッセージを表示します。
		/// @fn Action<string> tell
		public Action<string> tell { get; set; }
		/// @brief リリースページを開きます。
		/// @fn Action<string> openPage
		public Action<string> openPage { get; set; }
		/// @brief アプリケーションを終了します。
		/// @fn Action quit
		public Action quit { get; set; }
		/// @brief 同じアプリケーションの別プロセスが起動中か確認します。
		/// @fn Func<bool> otherCopyOpen
		public Func<bool> otherCopyOpen { get; set; }
		/// @brief 保存済み状態を読み込みます。
		/// @fn Func<ReversiUpdateState> load
		public Func<ReversiUpdateState> load { get; set; }
		/// @brief 状態を保存します。
		/// @fn Action<ReversiUpdateState> save
		public Action<ReversiUpdateState> save { get; set; }
		/// @brief 現在の UTC 時刻を取得します。
		/// @fn Func<DateTime> now
		public Func<DateTime> now { get; set; }
		/// @brief 起動時の自動確認設定
		/// @fn bool auto
		public bool auto
		{
			get
			{
				return readState().mAuto;
			}
			set
			{
				var state = readState();
				state.mAuto = value;
				writeState(state);
			}
		}

		/// @brief 一日に一度の自動確認を行います。
		/// @fn void startup()
		public void startup()
		{
			try
			{
				if (!string.IsNullOrEmpty(mFolder) && Directory.Exists(mFolder)) Directory.Delete(mFolder, true);
			}
			catch { }
			var state = readState();
			DateTime current;
			try
			{
				current = now();
			}
			catch { return; }
			if (state.mAuto && (state.mLastCheck == DateTime.MinValue || current - state.mLastCheck >= TimeSpan.FromHours(24) || state.mLastCheck > current))
			{
				check(false);
			}
		}

		/// @brief リリースを一度だけ確認します。
		/// @fn void check(bool manual)
		/// @param manual 手動確認なら true
		public void check(bool manual)
		{
			lock (gate)
			{
				if (running)
				{
					if (manual) manualPending = true;
					return;
				}
				running = true;
				manualPending = manual;
			}
			try
			{
				performCheck();
			}
			catch { }
			finally
			{
				lock (gate) { running = false; manualPending = false; }
			}
		}

		/// @brief タグと現在版を数値として比較します。
		/// @fn bool isNewer(string tag, string current)
		/// @param tag リリースタグ
		/// @param current 現在の版
		/// @return タグがより新しい場合 true
		public static bool isNewer(string tag, string current)
		{
			var pattern = @"\A[0-9]{1,9}\.[0-9]{1,9}\.[0-9]{1,9}\z";
			if (tag == null || current == null || !Regex.IsMatch(tag, pattern) || !Regex.IsMatch(current, pattern))
			{
				return false;
			}
			var a = tag.Split('.');
			var b = current.Split('.');
			for (var i = 0; i < 3; i++)
			{
				var x = int.Parse(a[i], System.Globalization.CultureInfo.InvariantCulture);
				var y = int.Parse(b[i], System.Globalization.CultureInfo.InvariantCulture);
				if (x != y)
				{
					return x > y;
				}
			}
			return false;
		}

		/// @brief リリース情報を確認し、必要なら更新を開始します。
		/// @fn void performCheck()
		private void performCheck()
		{
			string tag;
			string digest;
			string installerName;
			try
			{
				var json = fetch(Api);
				if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException();
				Release release;
				using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
					release = (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(stream);
				if (release == null || string.IsNullOrEmpty(release.tag_name)) throw new InvalidDataException();
				tag = release.tag_name;
				installerName = "ReversiWpf-Setup-" + tag + ".exe";
				digest = null;
				foreach (var asset in release.assets ?? new Asset[0])
				{
					if (asset == null || asset.name != installerName || asset.digest == null) continue;
					if (Regex.IsMatch(asset.digest, @"\Asha256:[0-9a-fA-F]{64}\z")) digest = asset.digest.Substring(7);
				}
			}
			catch
			{
				if (isManual()) tell("更新を確認できませんでした。");
				return;
			}
			var state = readState();
			state.mLastCheck = now();
			writeState(state);
			if (!isNewer(tag, mVersion))
			{
				if (isManual()) tell("最新の版です。");
				return;
			}
			if (!mInstalled || digest == null)
			{
				if (ask("新しい版 " + tag + " があります。(今の版は " + mVersion + ")\nダウンロードページを開きますか？")) openPage(Page + "tag/" + tag);
				return;
			}
			if (!ask("新しい版 " + tag + " があります。(今の版は " + mVersion + ")\nダウンロードして入れ替え、アプリを開き直します。対局は続きから遊べます。\n更新しますか？")) return;
			if (checkOtherCopyOpen()) return;
			var path = Path.Combine(mFolder, installerName);
			try
			{
				if (Directory.Exists(mFolder))
				{
					Directory.Delete(mFolder, true);
				}
				Directory.CreateDirectory(mFolder);
				download(Page + "download/" + tag + "/" + installerName, path);
				byte[] bytes;
				using (var sha = SHA256.Create())
				using (var file = File.OpenRead(path)) bytes = sha.ComputeHash(file);
				var actual = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
				if (!string.Equals(actual, digest, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
				if (checkOtherCopyOpen()) return;
				start(path, "/SILENT /NORESTART /NORESTARTAPPLICATIONS /UPDATE=1");
				quit();
			}
			catch
			{
				try
				{
					if (File.Exists(path)) File.Delete(path);
				}
				catch { }
				if (ask("更新できませんでした。\nダウンロードページを開きますか？")) openPage(Page + "tag/" + tag);
			}
		}

		/// @brief 別のアプリケーションが起動中なら更新を中止します。
		/// @fn bool checkOtherCopyOpen()
		/// @return 別のアプリケーションが起動中なら true
		private bool checkOtherCopyOpen()
		{
			if (!otherCopyOpen()) return false;
			tell("アプリがほかにも開いています。このままでは更新できません。\n\nほかのウィンドウを閉じてから、設定の「今すぐ確認」で更新してください。");
			return true;
		}

		/// @brief 保存済み状態を読み込み、失敗時は既定値を返します。
		/// @fn ReversiUpdateState readState()
		/// @return 読み込んだ状態、または既定の状態
		private ReversiUpdateState readState()
		{
			try
			{
				return load() ?? new ReversiUpdateState();
			}
			catch
			{
				return new ReversiUpdateState();
			}
		}

		/// @brief 状態を保存し、保存時の例外を無視します。
		/// @fn void writeState(ReversiUpdateState state)
		/// @param state 保存する状態
		private void writeState(ReversiUpdateState state)
		{
			try
			{
				save(state);
			}
			catch { }
		}

		/// @brief 現在の確認が手動操作によるものかを返します。
		/// @fn bool isManual()
		/// @return 手動確認中なら true
		private bool isManual()
		{
			lock (gate) return manualPending;
		}

		/// @brief リリース情報のうち、更新に使う部分です。
		/// @fn class Release
		[DataContract]
		private class Release
		{
			[DataMember(Name = "tag_name")] public string tag_name { get; set; }
			[DataMember(Name = "assets")] public Asset[] assets { get; set; }
		}

		/// @brief リリースに付いたファイルです。
		/// @fn class Asset
		[DataContract]
		private class Asset
		{
			[DataMember(Name = "name")] public string name { get; set; }
			[DataMember(Name = "digest")] public string digest { get; set; }
		}
	}
}
