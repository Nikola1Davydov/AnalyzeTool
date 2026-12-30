using System.Collections.Concurrent;
using System.IO;
using System.Text.Json;
using System.Windows.Interop;
using System.Windows.Threading;
using AnalyseTool.Hosting.Commands;
using AnalyseTool.Hosting.WebView.Automation;
using AnalyseTool.Hosting.WebView.Runtime;
using AnalyseTool.Hosting.WebView.Transport;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Web.WebView2.Core;

namespace AnalyseTool.Hosting.Tests;

/// <summary>An AI client reads and operates a page: in a real WebView2, without Revit.</summary>
[NotInParallel("webview2")]
public sealed class PageDriverTests
{
    private const string Page = """
        <!doctype html><html><head><title>Rooms</title></head><body>
        <h1>Room sheets</h1><p>Two <b>levels</b> found.</p>
        <label>Prefix <input id="prefix" value="A-"></label>
        <label>Search <input id="search"></label>
        <label>Day <input id="day" type="date"></label>
        <label>Level <select id="level"><option>EG</option><option>OG1</option></select></label>
        <label><input id="all" type="checkbox"> All rooms</label>
        <input type="password" aria-label="Secret" value="hunter2">
        <input type="file" aria-label="Upload">
        <div style="display:none"><button>Hidden</button></div>
        <table><tr><th>Room</th><th>Area</th></tr><tr><td>Office</td><td>12</td></tr></table>
        <button id="run">Run</button><button disabled>Later</button>
        <button id="delete">Delete</button><button id="slow">Ask late</button><button id="settings">Settings</button><button id="cover">Cover</button><button id="broken">Break</button>
        <p id="out">nothing yet</p>
        <div style="height:3000px"></div><button id="far">Far away</button>
        <script>
          const $ = (id) => document.getElementById(id), out = (text) => $('out').textContent = text;
          const pending = new Map(); let seq = 0;
          chrome.webview.addEventListener('message', (e) => { const call = pending.get(e.data.id); if (call) call(e.data); });
          const invoke = (command, payload) => new Promise((done) => { const id = 'c' + ++seq; pending.set(id, done); chrome.webview.postMessage({ type: 'request', id, command, payload }); });
          let changes = 0; $('prefix').addEventListener('input', (e) => { if (e.isTrusted) changes++; });
          $('run').onclick = async (e) => { const r = await invoke('rooms.Run', { a: 1 }); out(`${e.isTrusted} ${$('prefix').value} ${changes} ${$('level').value} ${$('all').checked} ${$('day').value} ${r.payload}`); };
          $('settings').onclick = async () => { const r = await invoke('SetScriptingEnabled', { enabled: true }); out('settings: ' + r.error?.code); };
          $('slow').onclick = () => setTimeout(() => out(confirm('Rename 54 doors?') ? 'renamed' : 'as before'), 2500);
          $('delete').onclick = () => out(confirm('Delete 3 rooms?') ? 'deleted' : 'kept');
          let timer; $('search').addEventListener('input', () => { clearTimeout(timer); timer = setTimeout(async () => { await invoke('rooms.Find'); out('found ' + $('search').value); }, 450); });
          $('far').onclick = () => out('far clicked');
          $('broken').onclick = () => { throw new Error('kaput'); };
          $('prefix').addEventListener('keydown', (e) => { if (e.key === 'Enter') out('entered ' + $('prefix').value); });
          $('cover').onclick = () => { const d = document.createElement('div'); d.textContent = 'A dialog'; d.style = 'position:fixed;inset:0;background:#fff'; document.body.append(d); };
        </script></body></html>
        """;

    [Test]
    public async Task Read_ShowsTheTextAndNumbersWhatCanBeOperated()
    {
        await RunAsync(async (driver, _) =>
        {
            var page = await driver.ReadAsync(CancellationToken.None);

            using (Assert.Multiple())
            {
                await Assert.That(page.Title).IsEqualTo("Rooms");
                await Assert.That(page.Content).Contains("# Room sheets");
                await Assert.That(page.Content).Contains("Two levels found.");
                await Assert.That(page.Content).Contains("textbox \"Prefix\" = \"A-\"");
                await Assert.That(page.Content).Contains("select \"Level\" = \"EG\" options: EG | OG1");
                await Assert.That(page.Content).Contains("checkbox \"All rooms\" unchecked");
                await Assert.That(page.Content).Contains("Office | 12");
                await Assert.That(page.Content).Contains("button \"Later\" disabled");
                await Assert.That(page.Content).DoesNotContain("Hidden");
                await Assert.That(page.Content).DoesNotContain("hunter2");
                await Assert.That(page.Errors).IsEmpty();
                await Assert.That(page.Busy).IsFalse();
            }
        });
    }

    [Test]
    public async Task Act_FillsTheFormAndClicks_ThePageGetsRealInput_AndItsCommandHasEnded()
    {
        await RunAsync(async (driver, commands) =>
        {
            var page = await driver.ReadAsync(CancellationToken.None);
            await driver.ActAsync(new PageAction(PageActionKind.Type, Number(page, "Prefix"), "B-ä"), CancellationToken.None);
            await driver.ActAsync(new PageAction(PageActionKind.Type, Number(page, "Day"), "2026-12-30"), CancellationToken.None);
            await driver.ActAsync(new PageAction(PageActionKind.Choose, Number(page, "Level"), "OG1"), CancellationToken.None);
            await driver.ActAsync(new PageAction(PageActionKind.Click, Number(page, "All rooms")), CancellationToken.None);
            var after = await driver.ActAsync(new PageAction(PageActionKind.Click, Number(page, "Run")), CancellationToken.None);

            await Assert.That(after.Content).Contains("true B-ä 1 OG1 true 2026-12-30 42");
            await Assert.That(commands).IsEquivalentTo(["rooms.Run"]);

            var entered = await driver.ActAsync(new PageAction(PageActionKind.Press, Number(page, "Prefix"), "Enter"), CancellationToken.None);
            await Assert.That(entered.Content).Contains("entered B-ä");
            var emptied = await driver.ActAsync(new PageAction(PageActionKind.Type, Number(page, "Prefix"), ""), CancellationToken.None);
            await Assert.That(emptied.Content).Contains("textbox \"Prefix\" = \"\"");
            var far = await driver.ActAsync(new PageAction(PageActionKind.Click, Number(page, "Far away")), CancellationToken.None);
            await Assert.That(far.Content).Contains("far clicked");
        });
    }

    [Test]
    public async Task Act_TypingInAFieldThatWaitsForAPause_ReturnsTheNewAnswer()
    {
        await RunAsync(async (driver, _) =>
        {
            var page = await driver.ReadAsync(CancellationToken.None);
            foreach (var text in new[] { "one", "two" })
            {
                var after = await driver.ActAsync(new PageAction(PageActionKind.Type, Number(page, "Search"), text), CancellationToken.None);
                await Assert.That(after.Content).Contains("found " + text);
            }
        });
    }

    [Test]
    public async Task Act_WithThePointerShown_DoesTheSame_AndThePointerIsNoPartOfThePage()
    {
        await RunAsync(async (driver, _) =>
        {
            var page = await driver.ReadAsync(CancellationToken.None);
            await driver.ActAsync(new PageAction(PageActionKind.Type, Number(page, "Prefix"), "B-ä"), CancellationToken.None);
            await driver.ActAsync(new PageAction(PageActionKind.Choose, Number(page, "Level"), "OG1"), CancellationToken.None);
            await driver.ActAsync(new PageAction(PageActionKind.Click, Number(page, "All rooms")), CancellationToken.None);
            var after = await driver.ActAsync(new PageAction(PageActionKind.Click, Number(page, "Run")), CancellationToken.None);

            // Three letters, three inputs; the click goes through the layer of the pointer
            await Assert.That(after.Content).Contains("true B-ä 3 OG1 true 42");
            await Assert.That(after.Content.Split('\n')).DoesNotContain("AI");
            await Refused(driver, new PageAction(PageActionKind.Click, 999), "no element 999");
        }, animate: true);
    }

    [Test]
    public async Task Parts_OfAText_AreAtMostForty_AndKeepEveryCharacterWhole()
    {
        var emoji = "👩‍🔧ä1";
        var text = string.Concat(Enumerable.Repeat("Raum ä👍", 50));

        await Assert.That(PageDriver.Parts(emoji)).IsEquivalentTo(["👩‍🔧", "ä", "1"]);
        await Assert.That(PageDriver.Parts(text).Count()).IsLessThanOrEqualTo(40);
        await Assert.That(string.Concat(PageDriver.Parts(text))).IsEqualTo(text);
    }

    [Test]
    [Arguments(true, "renamed")]
    [Arguments(false, "as before")]
    public async Task AQuestion_NobodyAnswersYet_SaysSo_AndTheUserDecidesLater(bool answer, string result)
    {
        // The page asks when the action of the client is long over: as after a click of the user
        var asked = new TaskCompletionSource<string>();
        var answered = new TaskCompletionSource<bool>();
        await RunAsync(async (driver, _) =>
        {
            driver.QuestionTimeout = TimeSpan.FromMilliseconds(300);
            var page = await driver.ReadAsync(CancellationToken.None);
            await driver.ActAsync(new PageAction(PageActionKind.Click, Number(page, "Ask late")), CancellationToken.None);
            var question = await asked.Task.WaitAsync(TimeSpan.FromSeconds(20));

            var waiting = await Assert.ThrowsAsync<CommandException>(() => driver.ReadAsync(CancellationToken.None));
            answered.SetResult(answer);
            await Task.Delay(300);
            var after = await driver.ReadAsync(CancellationToken.None);

            await Assert.That(question).IsEqualTo("Rename 54 doors?");
            await Assert.That(waiting!.Code).IsEqualTo(PageErrorCodes.PageWaitsForUser);
            await Assert.That(after.Content).Contains(result);
            await Assert.That(after.Notes.Single()).Contains(answer ? "they answered OK" : "they answered Cancel");
        }, ask: (_, message) =>
        {
            asked.SetResult(message);
            return answered.Task;
        });
    }

    [Test]
    public async Task Act_ACommandNotOpenToAiClients_NeverRuns()
    {
        await RunAsync(async (driver, commands) =>
        {
            var page = await driver.ReadAsync(CancellationToken.None);
            var after = await driver.ActAsync(new PageAction(PageActionKind.Click, Number(page, "Settings")), CancellationToken.None);

            await Assert.That(after.Content).Contains("settings: " + PageErrorCodes.CommandNotForAi);
            await Assert.That(commands).IsEmpty();
        });
    }

    [Test]
    public async Task Act_AQuestionOfThePage_IsForTheUser_AndTheActionWaitsForThem()
    {
        var questions = new List<string>();
        await RunAsync(async (driver, _) =>
        {
            var page = await driver.ReadAsync(CancellationToken.None);
            var kept = await driver.ActAsync(new PageAction(PageActionKind.Click, Number(page, "Delete")), CancellationToken.None);
            var deleted = await driver.ActAsync(new PageAction(PageActionKind.Click, Number(page, "Delete")), CancellationToken.None);

            await Assert.That(questions).IsEquivalentTo(["Delete 3 rooms?", "Delete 3 rooms?"]);
            await Assert.That(kept.Content).Contains("kept");
            await Assert.That(kept.Notes.Single()).Contains("they answered Cancel");
            await Assert.That(deleted.Content).Contains("deleted");
            await Assert.That(deleted.Notes.Single()).Contains("they answered OK");
        }, ask: async (_, message) =>
        {
            questions.Add(message);
            await Task.Delay(1000);
            return questions.Count == 2;
        });
    }

    [Test]
    public async Task Act_WhatCannotBeDone_SaysWhy()
    {
        await RunAsync(async (driver, _) =>
        {
            var page = await driver.ReadAsync(CancellationToken.None);
            await Refused(driver, new PageAction(PageActionKind.Click, Number(page, "Later")), "disabled");
            await Refused(driver, new PageAction(PageActionKind.Click, Number(page, "Upload")), "only the user");
            await Refused(driver, new PageAction(PageActionKind.Choose, Number(page, "Level"), "UG"), "EG | OG1");
            await Refused(driver, new PageAction(PageActionKind.Click, 999), "no element 999");

            var broken = await driver.ActAsync(new PageAction(PageActionKind.Click, Number(page, "Break")), CancellationToken.None);
            await Assert.That(broken.Errors.Single()).Contains("kaput");

            await driver.ActAsync(new PageAction(PageActionKind.Click, Number(page, "Cover")), CancellationToken.None);
            await Refused(driver, new PageAction(PageActionKind.Click, Number(page, "Run")), "covered by \"A dialog\"");
        });
    }

    [Test]
    public async Task Capture_IsAPicture()
    {
        await RunAsync(async (driver, _) =>
        {
            var picture = await driver.CaptureAsync(CancellationToken.None);

            await Assert.That(picture.Length).IsGreaterThan(1000);
            await Assert.That(picture.Skip(1).Take(3)).IsEquivalentTo("PNG"u8.ToArray());
        });
    }

    private static async Task Refused(PageDriver driver, PageAction action, string reason)
    {
        var refused = await Assert.ThrowsAsync<CommandException>(() => driver.ActAsync(action, CancellationToken.None));
        await Assert.That(refused!.Code).IsEqualTo(PageErrorCodes.PageActionRefused);
        await Assert.That(refused.Message).Contains(reason);
    }

    private static int Number(PageSnapshot page, string name)
    {
        var line = page.Content.Split('\n').Single(line => line.StartsWith('[') && line.Contains($"\"{name}\""));
        return int.Parse(line[1..line.IndexOf(']')]);
    }

    /// <summary>Opens the page in a WebView2 on a thread of its own and runs the test there.</summary>
    private static async Task RunAsync(Func<PageDriver, IReadOnlyCollection<string>, Task> test, bool animate = false, Func<CoreWebView2ScriptDialogKind, string, Task<bool>>? ask = null)
    {
        Skip.When(WebViewEnvironmentProvider.GetRuntimeVersion() is null, "The WebView2 runtime is not installed.");
        var folder = Directory.CreateTempSubdirectory("AnalyseTool-page-").FullName;
        await File.WriteAllTextAsync(Path.Combine(folder, "index.html"), Page);
        var done = new TaskCompletionSource();
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            _ = OnUiAsync();
            Dispatcher.Run();

            async Task OnUiAsync()
            {
                CoreWebView2Controller? controller = null;
                // Outside the screen: a picture needs a window that shows
                using var window = new HwndSource(new HwndSourceParameters("page") { PositionX = -4000, PositionY = -4000, Width = 900, Height = 700 });
                try
                {
                    var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(folder, "profile"));
                    controller = await environment.CreateCoreWebView2ControllerAsync(window.Handle);
                    controller.Bounds = new System.Drawing.Rectangle(0, 0, 900, 700);
                    var core = controller.CoreWebView2;
                    core.SetVirtualHostNameToFolderMapping("page.test.local", folder, CoreWebView2HostResourceAccessKind.Allow);
                    var executor = new Executor();
                    var transport = new WebViewTransport(core, Dispatcher.CurrentDispatcher, executor, null, new JsonSerializerOptions(JsonSerializerDefaults.Web), new WebViewEvents(), NullLogger.Instance)
                    {
                        AllowsCommand = command => command.StartsWith("rooms.", StringComparison.Ordinal)
                    };
                    transport.Attach();
                    var driver = await PageDriver.AttachAsync(core, () => transport.IsBusy, animate, ask ?? ((_, _) => throw new InvalidOperationException("The user was asked.")));
                    core.Navigate("https://page.test.local/index.html");
                    await test(driver, executor.Commands);
                    done.SetResult();
                }
                catch (Exception exception)
                {
                    done.SetException(exception);
                }
                finally
                {
                    controller?.Close();
                    Dispatcher.CurrentDispatcher.InvokeShutdown();
                }
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        try
        {
            await done.Task.WaitAsync(TimeSpan.FromSeconds(60));
        }
        finally
        {
            try
            {
                Directory.Delete(folder, true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // The browser process still closes; the temp folder is cleaned by Windows
            }
        }
    }

    private sealed class Executor : ICommandExecutor
    {
        public ConcurrentQueue<string> Commands { get; } = new();

        public async Task<CommandResult> ExecuteAsync(CommandRequest request)
        {
            Commands.Enqueue(request.Command);
            await Task.Delay(700);
            return new CommandResult(42, null);
        }
    }
}
