using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using ReversiWpf;
using Xunit;

namespace ReversiWpf.Tests
{
	/// <summary>The updater without a network, a window or a real installer. Everything that it does is recorded.</summary>
	public class ReversiUpdaterTest : IDisposable
	{
		private const string Api = "https://api.github.com/repos/yuta-yoshinaga/reversiwpf/releases/latest";
		private const string Page = "https://github.com/yuta-yoshinaga/reversiwpf/releases/";
		private static readonly DateTime Now = new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc);
		private static readonly byte[] Installer = Encoding.ASCII.GetBytes("MZ the new installer");

		private readonly string root = Directory.CreateTempSubdirectory("updater-").FullName;
		private readonly List<string> urls = new List<string>();
		private readonly List<string> questions = new List<string>();
		private readonly List<string> told = new List<string>();
		private readonly List<string> opened = new List<string>();
		private readonly List<(string path, string args, byte[] content)> started = new List<(string, string, byte[])>();
		private readonly Queue<bool> answers = new Queue<bool>();
		/// <summary>One answer per question whether another copy of the app is open; no more answers mean no.</summary>
		private readonly Queue<bool> copies = new Queue<bool>();
		private ReversiUpdateState state = new ReversiUpdateState();
		private int saves;
		private int quits;

		public void Dispose()
		{
			Directory.Delete(root, true);
		}

		private static string Digest(byte[] file)
		{
			return "sha256:" + string.Concat(SHA256.HashData(file).Select(b => b.ToString("x2")));
		}

		private static string Release(string tag, string name = null, string digest = null)
		{
			return "{\"html_url\":\"https://evil.example/page\",\"tag_name\":\"" + tag + "\",\"author\":{\"id\":1},\"assets\":[" +
				"{\"name\":\"ReversiWpf-" + tag + ".zip\",\"digest\":\"sha256:" + new string('0', 64) + "\"}," +
				"{\"name\":\"" + (name ?? "ReversiWpf-Setup-" + tag + ".exe") + "\",\"digest\":" + (digest ?? "\"" + Digest(Installer) + "\"") +
				",\"browser_download_url\":\"https://evil.example/setup.exe\"}]}";
		}

		private string Folder { get { return Path.Combine(root, "ReversiWpf-update"); } }

		private ReversiUpdater New(string version = "1.2.0", string reply = null, byte[] file = null, bool installed = true)
		{
			return new ReversiUpdater
			{
				mVersion = version,
				mInstalled = installed,
				mFolder = Folder,
				fetch = url => { urls.Add(url); return reply ?? Release("1.3.0"); },
				download = (url, path) => { urls.Add(url); File.WriteAllBytes(path, file ?? Installer); },
				start = (path, args) => started.Add((path, args, File.ReadAllBytes(path))),
				ask = text => { questions.Add(text); return answers.Count != 0 && answers.Dequeue(); },
				tell = text => told.Add(text),
				openPage = url => opened.Add(url),
				quit = () => quits++,
				otherCopyOpen = () => copies.Count != 0 && copies.Dequeue(),
				load = () => state,
				save = s => { state = s; saves++; },
				now = () => Now
			};
		}

		private void AssertNothingShownOrStarted()
		{
			Assert.Empty(questions);
			Assert.Empty(told);
			Assert.Empty(opened);
			Assert.Empty(started);
			Assert.Equal(0, quits);
		}

		[Theory]
		[InlineData("1.2.0", "1.2.1", true)]
		[InlineData("1.2.0", "1.3.0", true)]
		[InlineData("1.2.0", "2.0.0", true)]
		[InlineData("1.9.0", "1.10.0", true)]
		[InlineData("1.2.9", "1.2.10", true)]
		[InlineData("1.2.0", "1.2.0", false)]
		[InlineData("1.2.0", "1.1.9", false)]
		[InlineData("1.10.0", "1.9.0", false)]
		[InlineData("2.0.0", "1.99.99", false)]
		[InlineData("1.2.0", "v1.3.0", false)]
		[InlineData("1.2.0", "1.3", false)]
		[InlineData("1.2.0", "1.3.0.0", false)]
		[InlineData("1.2.0", "1.3.0-beta", false)]
		[InlineData("1.2.0", "1.3.0\n", false)]
		[InlineData("1.2.0", "../1.3.0", false)]
		[InlineData("1.2.0", "１.3.0", false)]
		[InlineData("1.2.0", "99999999999.0.0", false)]
		[InlineData("1.2.0", "", false)]
		[InlineData("1.2.0", null, false)]
		[InlineData("broken", "1.3.0", false)]
		public void VersionsAreComparedAsNumbers(string current, string tag, bool newer)
		{
			Assert.Equal(newer, ReversiUpdater.isNewer(tag, current));
		}

		[Theory]
		[InlineData(true, false, 1)] // found before the download
		[InlineData(false, true, 2)] // opened during the download
		public void TheAppStaysOpenWhileAnotherCopyWouldBlockTheInstaller(bool before, bool after, int requests)
		{
			copies.Enqueue(before);
			copies.Enqueue(after);
			answers.Enqueue(true);
			answers.Enqueue(true);
			var updater = New();

			updater.check(true);

			Assert.Equal(requests, urls.Count);
			Assert.Empty(started);
			Assert.Empty(opened);
			Assert.Equal(0, quits);
			Assert.Single(questions);
			Assert.Equal("アプリがほかにも開いています。このままでは更新できません。\n\nほかのウィンドウを閉じてから、設定の「今すぐ確認」で更新してください。", Assert.Single(told));

			// It works after the other copy is closed.
			copies.Clear();
			updater.check(true);
			Assert.Single(started);
			Assert.Equal(1, quits);
		}

		[Theory]
		[InlineData(true, -24 * 365, true)]
		[InlineData(true, -24, true)]
		[InlineData(true, -23, false)]
		[InlineData(true, 1, true)] // the clock was wrong
		[InlineData(false, -24 * 365, false)]
		public void TheStartChecksOnceADay(bool auto, int hours, bool checks)
		{
			state = new ReversiUpdateState { mAuto = auto, mLastCheck = Now.AddHours(hours) };

			New(reply: Release("1.2.0")).startup();

			Assert.Equal(checks ? new[] { Api } : new string[0], urls);
			Assert.Equal(auto, state.mAuto);
			Assert.Equal(checks ? Now : Now.AddHours(hours), state.mLastCheck);
			AssertNothingShownOrStarted();
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void AMissingOrUnreadableStateMeansTheFirstCheck(bool throws)
		{
			var updater = New();
			updater.load = () => throws ? throw new IOException() : null;

			updater.startup();

			Assert.Equal(new[] { Api }, urls);
			Assert.True(state.mAuto);
			Assert.Equal(Now, state.mLastCheck);
		}

		[Fact]
		public void AStateThatCannotBeSavedDoesNotStopTheCheck()
		{
			var updater = New();
			updater.save = s => throw new UnauthorizedAccessException();

			updater.startup();

			Assert.Single(questions);
		}

		[Theory]
		[InlineData("offline")]
		[InlineData("<html>")]
		[InlineData("null")]
		[InlineData("[]")]
		[InlineData("")]
		public void AFailedCheckIsSilentAtTheStartAndToldWhenAskedFor(string reply)
		{
			var updater = New(reply: reply);
			if (reply == "offline") updater.fetch = url => throw new WebException();

			updater.startup();

			AssertNothingShownOrStarted();
			Assert.Equal(0, saves); // the next start tries again

			updater.check(true);

			Assert.Contains("確認できませんでした", Assert.Single(told));
			Assert.Equal(0, saves);
		}

		[Fact]
		public void AskingWorksWhenTheCheckAtTheStartIsOff()
		{
			state = new ReversiUpdateState { mAuto = false, mLastCheck = Now };

			New(reply: Release("1.2.0")).check(true);

			Assert.Contains("最新", Assert.Single(told));
			Assert.False(state.mAuto);
			Assert.Empty(questions);
		}

		[Fact]
		public void AnAcceptedUpdateIsDownloadedCheckedAndStartedThenTheAppEnds()
		{
			answers.Enqueue(true);

			New().startup();

			Assert.Equal(new[] { Api, Page + "download/1.3.0/ReversiWpf-Setup-1.3.0.exe" }, urls);
			var question = Assert.Single(questions);
			Assert.Contains("1.3.0", question);
			Assert.Contains("1.2.0", question);
			Assert.Contains("更新しますか", question);
			var run = Assert.Single(started);
			Assert.Equal(Path.Combine(Folder, "ReversiWpf-Setup-1.3.0.exe"), run.path);
			Assert.Equal("/SILENT /NORESTART /NORESTARTAPPLICATIONS /UPDATE=1", run.args);
			Assert.Equal(Installer, run.content);
			Assert.Equal(1, quits);
			Assert.Empty(opened);
			Assert.Empty(told);
		}

		[Fact]
		public void NothingHappensWithoutAnAcceptance()
		{
			answers.Enqueue(false);

			New().startup();

			Assert.Equal(new[] { Api }, urls);
			Assert.Single(questions);
			Assert.Empty(started);
			Assert.Empty(opened);
			Assert.Equal(0, quits);
			Assert.Equal(Now, state.mLastCheck); // not again today
		}

		[Theory]
		[InlineData("another file")]
		[InlineData("an early end")]
		[InlineData("a broken connection")]
		[InlineData("a refused start")]
		public void NothingIsInstalledAfterAFailureAndThePageIsOffered(string failure)
		{
			var file = failure == "another file" ? Encoding.ASCII.GetBytes("MZ something else") : failure == "an early end" ? Installer.Take(5).ToArray() : Installer;
			var updater = New(file: file);
			if (failure == "a broken connection") updater.download = (url, path) => { File.WriteAllBytes(path, Installer); throw new WebException(); };
			if (failure == "a refused start") updater.start = (path, args) => throw new System.ComponentModel.Win32Exception(5);
			answers.Enqueue(true);
			answers.Enqueue(true);

			updater.startup();

			Assert.Empty(started);
			Assert.Equal(0, quits);
			Assert.Equal(2, questions.Count);
			Assert.Contains("更新できませんでした", questions[1]);
			Assert.Equal(new[] { Page + "tag/1.3.0" }, opened);
			Assert.Empty(Directory.GetFiles(root, "*.exe", SearchOption.AllDirectories));
		}

		[Theory]
		[InlineData(null, "null")]
		[InlineData(null, "\"sha512:00\"")]
		[InlineData(null, "\"sha256:00\"")]
		[InlineData("Setup.exe", null)]
		public void AReleaseThatCannotBeCheckedOnlyOpensItsPage(string name, string digest)
		{
			answers.Enqueue(true);

			New(reply: Release("1.3.0", name, digest)).startup();

			Assert.Equal(new[] { Api }, urls);
			Assert.Contains("ダウンロードページ", Assert.Single(questions));
			Assert.Equal(new[] { Page + "tag/1.3.0" }, opened);
			Assert.Empty(started);
			Assert.Equal(0, quits);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void AnAppWithoutTheInstallerOnlyOpensThePage(bool accepts)
		{
			answers.Enqueue(accepts);

			New(installed: false).startup();

			Assert.Equal(new[] { Api }, urls);
			Assert.Contains("ダウンロードページ", Assert.Single(questions));
			Assert.Equal(accepts ? new[] { Page + "tag/1.3.0" } : new string[0], opened);
			Assert.Empty(started);
			Assert.Equal(0, quits);
		}

		[Fact]
		public void AnUppercaseDigestIsTheSame()
		{
			answers.Enqueue(true);

			New(reply: Release("1.3.0", null, "\"sha256:" + Digest(Installer).Substring(7).ToUpperInvariant() + "\"")).startup();

			Assert.Single(started);
		}

		[Fact]
		public void OnlyOneCheckRunsAndAskingMeanwhileTellsItsResult()
		{
			var updater = New(reply: Release("1.2.0"));
			using (var fetching = new ManualResetEventSlim())
			using (var go = new ManualResetEventSlim())
			{
				var fetch = updater.fetch;
				updater.fetch = url => { fetching.Set(); Assert.True(go.Wait(20000, TestContext.Current.CancellationToken)); return fetch(url); };
				var first = new Thread(updater.startup);
				first.Start();
				Assert.True(fetching.Wait(20000, TestContext.Current.CancellationToken));

				updater.check(true); // returns at once

				Assert.Empty(told);
				go.Set();
				Assert.True(first.Join(20000));
				Assert.Contains("最新", Assert.Single(told));
				Assert.Single(urls);
			}

			updater.fetch = url => throw new WebException();
			updater.check(false); // the next check is silent again
			Assert.Single(told);
			updater.check(true);
			Assert.Equal(2, told.Count);
		}

		[Fact]
		public void TheInstallerOfTheLastUpdateIsRemovedAtTheNextStart()
		{
			answers.Enqueue(true);
			New().startup();
			Assert.True(File.Exists(started[0].path));

			New("1.3.0").startup(); // checked today already

			Assert.False(Directory.Exists(Folder));
			Assert.Single(urls, Api);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void TheCheckAtTheStartCanBeChanged(bool auto)
		{
			state = new ReversiUpdateState { mAuto = !auto, mLastCheck = Now };
			var updater = New();

			Assert.Equal(!auto, updater.auto);
			updater.auto = auto;

			Assert.Equal(auto, updater.auto);
			Assert.Equal(auto, state.mAuto);
			Assert.Equal(Now, state.mLastCheck);
		}
	}
}
