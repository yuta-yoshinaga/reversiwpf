using System.Diagnostics;
using System.ComponentModel;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows;
using System.Windows.Automation;

/// <summary>
/// Lets the real installed app update itself, as a person would: with its own windows and its own requests.
/// Only the answers of GitHub are not real (FakeGitHub), so the app needs no switch for tests.
/// </summary>
internal static class Program
{
    private const string Yes = "6", No = "7";
    private static string FileVersion(string exe) => FileVersionInfo.GetVersionInfo(exe).FileVersion?.Trim() ?? "";

    private static T WaitFor<T>(Func<T> look, string what, int seconds = 60)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow <= until)
        {
            try { var found = look(); if (!EqualityComparer<T>.Default.Equals(found, default)) { Console.WriteLine("ok: " + what); return found; } }
            catch (Exception ex) when (ex is ElementNotAvailableException or ElementNotEnabledException or COMException or IOException or UnauthorizedAccessException or InvalidOperationException) { }
            DispatcherPump(); Thread.Sleep(100);
        }
        throw new TimeoutException("waited too long for: " + what);
    }
    private static void DispatcherPump() => System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);

    // Find every top-level window for the process, including owned WPF windows and dialogs.
    private static IEnumerable<AutomationElement> Elements(int pid, AutomationProperty property, object value)
    {
        var windows = AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid));
        foreach (AutomationElement window in windows)
        {
            if (window.GetCurrentPropertyValue(property, true).Equals(value)) yield return window;
            var children = window.FindAll(TreeScope.Descendants, new PropertyCondition(property, value));
            foreach (AutomationElement child in children) yield return child;
        }
    }
    private static AutomationElement ById(int pid, string id) => Elements(pid, AutomationElement.AutomationIdProperty, id).FirstOrDefault();
    private static void Click(int pid, string id) => WaitFor(() =>
    {
        var button = ById(pid, id); if (button == null) return false;
        ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke(); return true;
    }, "a click on " + id);
    private static void WaitForGame(int pid, string moves, string what) => WaitFor(() =>
        ById(pid, "textBoxMoves") is { } box && ((ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern)).Current.Value == moves, what);
    private static AutomationElement MessageBox(int pid, string text, string what) => WaitFor(() => Elements(pid, AutomationElement.ClassNameProperty, "#32770").FirstOrDefault(dialog =>
        dialog.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition).Cast<AutomationElement>().Any(part => part.Current.Name.Contains(text, StringComparison.Ordinal))), what);
    private static void AssertNoMessageBox(int pid, string text, string what)
    {
        var until = DateTime.UtcNow.AddSeconds(3);
        while (DateTime.UtcNow < until)
        {
            if (Elements(pid, AutomationElement.ClassNameProperty, "#32770").Any(dialog => dialog.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition).Cast<AutomationElement>().Any(part => part.Current.Name.Contains(text, StringComparison.Ordinal))))
                throw new InvalidOperationException("failed: " + what);
            DispatcherPump(); Thread.Sleep(100);
        }
        Console.WriteLine("ok: " + what);
    }
    private static void Answer(int pid, string text, string button)
    {
        var box = MessageBox(pid, text, "a question with '" + text + "'");
        AutomationElement Find(string id) => box.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id));
        WaitFor(() => Find(No).Current.HasKeyboardFocus, "No is the default answer");
        ((InvokePattern)Find(button).GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }
    private static Process Running(string exe) => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)).FirstOrDefault(p =>
        string.Equals(p.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase));
    private static void SaveScreen()
    {
        try { Directory.CreateDirectory("artifacts/screen"); var size = System.Windows.Forms.Screen.PrimaryScreen!.Bounds.Size; using var bitmap = new System.Drawing.Bitmap(size.Width, size.Height); using var graphics = System.Drawing.Graphics.FromImage(bitmap); graphics.CopyFromScreen(0, 0, 0, 0, size); bitmap.Save("artifacts/screen/update-failure.png"); }
        catch (Exception ex) { Console.Error.WriteLine("could not save screen: " + ex.Message); }
    }
    private static void Assert(bool ok, string message) { if (!ok) throw new InvalidOperationException("failed: " + message); Console.WriteLine("ok: " + message); }

    private static IEnumerable<(int Pid, string Path, DateTime Started)> BrowserProcesses()
    {
        using var searcher = new ManagementObjectSearcher("SELECT ProcessId, ExecutablePath, CreationDate FROM Win32_Process");
        using var results = searcher.Get();
        foreach (ManagementObject process in results)
        {
            using (process)
            {
                int pid = Convert.ToInt32(process["ProcessId"]);
                string path = process["ExecutablePath"] as string ?? "";
                DateTime started = ManagementDateTimeConverter.ToDateTime((string)process["CreationDate"]);
                yield return (pid, path, started);
            }
        }
    }
    private static int FindBrowser(string url, DateTime since, HashSet<int> baseline)
    {
        foreach (var proc in BrowserProcesses())
        {
            if (baseline.Contains(proc.Pid) || proc.Started < since || proc.Path.Length == 0) continue;
            try { if (ProcessCommandLine(proc.Pid).Contains(url, StringComparison.OrdinalIgnoreCase)) return proc.Pid; }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception or UnauthorizedAccessException) { }
        }
        return 0;
    }
    private static string ProcessCommandLine(int pid)
    {
        using var searcher = new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId=" + pid);
        using var results = searcher.Get(); return results.Cast<ManagementObject>().Select(p => p["CommandLine"] as string ?? "").FirstOrDefault() ?? "";
    }
    private static void KillBrowser(int pid) { try { Process.GetProcessById(pid).Kill(true); } catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception) { } }

    internal static void Run(string exe, string nextInstaller, string nextVersion)
    {
        new System.Windows.Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Y.Y Magic", "ReversiWpf");
        Directory.CreateDirectory(data);
        foreach (string file in Directory.GetFiles(data, "*.xml")) File.Delete(file);
        File.WriteAllText(Path.Combine(data, "Save.xml"), "<?xml version=\"1.0\"?><ReversiSave><mMode>0</mMode><mType>2</mType><mPlayer>1</mPlayer><mMasuCnt>8</mMasuCnt><mUndone>0</mUndone><mMoves>1f4 2d3</mMoves></ReversiSave>");
        File.WriteAllText(Path.Combine(data, "Record.xml"), "<?xml version=\"1.0\"?><ReversiRecord><mWin><int>4</int><int>0</int><int>0</int><int>0</int></mWin><mDraw><int>0</int><int>0</int><int>0</int><int>0</int></mDraw><mLose><int>1</int><int>0</int><int>0</int><int>0</int></mLose></ReversiRecord>");
        string state = Path.Combine(data, "Update.xml");
        File.WriteAllText(state, "<?xml version=\"1.0\"?><ReversiUpdateState><mAuto>true</mAuto></ReversiUpdateState>");
        string oldVersion = FileVersion(exe);
        using var gitHub = new FakeGitHub(nextInstaller, nextVersion);
        using var store = new X509Store(StoreName.Root, StoreLocation.LocalMachine); store.Open(OpenFlags.ReadWrite);
        using var certificate = X509CertificateLoader.LoadCertificate(gitHub.Certificate.Export(X509ContentType.Cert)); store.Add(certificate);
        Process old = null; Process updated = null; Process second = null; int browserPid = 0; string browserPath = ""; DateTime browserSince = DateTime.MinValue; HashSet<int> baseline = new();
        try
        {
            var start = new ProcessStartInfo(exe) { UseShellExecute = false }; start.Environment["HTTPS_PROXY"] = gitHub.ProxyUrl;
            old = Process.Start(start) ?? throw new InvalidOperationException("could not start the installed app"); int pid = old.Id;
            Answer(pid, nextVersion, No);
            WaitForGame(pid, "1f4 2d3", "the installed app goes on with the saved game");
            Assert(File.ReadAllText(state) is var kept && kept.Contains("<mLastCheck>", StringComparison.Ordinal) && !kept.Contains("<mLastCheck>0001", StringComparison.Ordinal), "the check time is kept");
            Click(pid, "btn_setting");
            var check = WaitFor(() => ById(pid, "checkBoxUpdate"), "the choice to check at the start");
            Assert(((TogglePattern)check.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState == ToggleState.On, "the check at the start is on");
            ((TogglePattern)check.GetCurrentPattern(TogglePattern.Pattern)).Toggle(); Click(pid, "buttonSave");
            WaitFor(() => File.ReadAllText(state).Contains("<mAuto>false</mAuto>", StringComparison.Ordinal), "the check at the start is turned off");
            Click(pid, "btn_setting");
            Assert(((TogglePattern)WaitFor(() => ById(pid, "checkBoxUpdate"), "the settings show the choice").GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState == ToggleState.Off, "the settings show that it is off");
            gitHub.Corrupt = true; Click(pid, "buttonUpdate"); Answer(pid, nextVersion, Yes); Answer(pid, "更新できませんでした", No);
            Assert(!old.HasExited && FileVersion(exe) == oldVersion, "a corrupt installer is refused and the app goes on");
            gitHub.Corrupt = false; second = Process.Start(start) ?? throw new InvalidOperationException("could not start second app");
            WaitForGame(second.Id, "1f4 2d3", "a second copy is open");
            AssertNoMessageBox(second.Id, nextVersion, "automatic update is off in the second copy");
            Click(pid, "buttonUpdate"); Answer(pid, nextVersion, Yes);
            var blocked = MessageBox(pid, "ほかにも開いています", "the update is blocked while a second copy is open");
            ((WindowPattern)blocked.GetCurrentPattern(WindowPattern.Pattern)).Close();
            Assert(!old.HasExited && FileVersion(exe) == oldVersion, "the app stays open while the second copy blocks the installer");
            second.CloseMainWindow(); WaitFor(() => second.HasExited, "the second copy closes"); second.Dispose(); second = null;
            Click(pid, "buttonUpdate"); Answer(pid, nextVersion, Yes);
            WaitFor(() => old.HasExited, "the old app ends"); WaitFor(() => FileVersion(exe) == nextVersion + ".0", "the installed app is replaced", 180);
            updated = WaitFor(() => Running(exe), "the new app starts by itself");
            WaitForGame(updated.Id, "1f4 2d3", "the new app goes on with the saved game");
            updated.CloseMainWindow(); WaitFor(() => updated.HasExited, "the new app closes"); updated.Dispose(); updated = null;
            var record = System.Xml.Linq.XDocument.Load(Path.Combine(data, "Record.xml"));
            var wins = record.Descendants("mWin").First().Element("int").Value;
            var losses = record.Descendants("mLose").First().Element("int").Value;
            Assert(wins == "4" && losses == "1", "the record stays at four wins and one loss");
            gitHub.Version = "100.0.0"; gitHub.Corrupt = true;
            baseline = BrowserProcesses().Select(p => p.Pid).ToHashSet(); browserSince = DateTime.Now;
            updated = Process.Start(start) ?? throw new InvalidOperationException("could not start updated app"); int nextPid = updated.Id;
            WaitForGame(nextPid, "1f4 2d3", "the updated app opens with the saved game");
            Click(nextPid, "btn_setting"); Click(nextPid, "buttonUpdate"); Answer(nextPid, "100.0.0", Yes); Answer(nextPid, "更新できませんでした", Yes);
            const string url = "https://github.com/yuta-yoshinaga/reversiwpf/releases/tag/100.0.0";
            browserPid = WaitFor(() => FindBrowser(url, browserSince, baseline), "the download page opens", 30);
            browserPath = BrowserProcesses().First(p => p.Pid == browserPid).Path;
            Assert(true, "the download page opens in a new browser process");
            // The main window cannot close while the settings are open.
            Click(nextPid, "buttonCancel"); WaitFor(() => ById(nextPid, "buttonCancel") == null, "the settings close");
            updated.Refresh(); Assert(updated.CloseMainWindow(), "the app is asked to close");
            WaitFor(() => updated.HasExited, "the app closes after opening the download page");
            var expected = new[] { "https://api.github.com/repos/yuta-yoshinaga/reversiwpf/releases/latest", $"https://github.com/yuta-yoshinaga/reversiwpf/releases/download/{nextVersion}/ReversiWpf-Setup-{nextVersion}.exe", "https://github.com/yuta-yoshinaga/reversiwpf/releases/download/100.0.0/ReversiWpf-Setup-100.0.0.exe" };
            var appUrls = gitHub.Urls.Where(request => !request.Contains("/releases/tag/", StringComparison.Ordinal)).Distinct().Order(StringComparer.Ordinal);
            Assert(appUrls.SequenceEqual(expected.Order(StringComparer.Ordinal)), "the app asked only for latest and the two installers");
            Assert(gitHub.Errors.Length == 0, "every fake GitHub request was answered");
        }
        catch
        {
            SaveScreen(); Console.Error.WriteLine("requests: " + string.Join(" | ", gitHub.Urls.Concat(gitHub.Errors))); throw;
        }
        finally
        {
            if (browserPid != 0)
            {
                foreach (var browser in BrowserProcesses().Where(p => !baseline.Contains(p.Pid) && p.Started >= browserSince && string.Equals(p.Path, browserPath, StringComparison.OrdinalIgnoreCase))) KillBrowser(browser.Pid);
            }
            try { if (second is { HasExited: false }) second.Kill(true); } catch { }
            try { if (updated is { HasExited: false }) updated.Kill(true); } catch { }
            try { if (old is { HasExited: false }) old.Kill(true); } catch { }
            store.Remove(certificate);
        }
    }

    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        if (args.Length != 3) { Console.Error.WriteLine("usage: UpdateTest <installed exe> <next installer> <next version>"); return 1; }
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI"))) { Console.Error.WriteLine("UpdateTest trusts a machine-wide certificate and runs only in CI"); return 2; }
        try { Run(Path.GetFullPath(args[0]), Path.GetFullPath(args[1]), args[2]); Console.WriteLine("UpdateTest: ok"); return 0; }
        catch (Exception ex) { Console.Error.WriteLine("UpdateTest: " + ex); return 1; }
    }
}
