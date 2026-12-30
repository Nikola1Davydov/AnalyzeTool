using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using AnalyseTool.Hosting.Commands;
using Microsoft.Web.WebView2.Core;

namespace AnalyseTool.Hosting.WebView.Automation;

/// <summary>
///     Reads and operates one WebView: the page as text with numbered elements, clicks and typing as the input of a real
///     mouse and keyboard (DevTools protocol), pictures. Every call on the UI thread of the WebView.
/// </summary>
internal sealed class PageDriver
{
    private const int MaxContent = 20_000;
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(15);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly Dictionary<string, (string Code, int KeyCode, string? Text)> Keys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Enter"] = ("Enter", 13, "\r"),
        ["Tab"] = ("Tab", 9, null),
        ["Escape"] = ("Escape", 27, null),
        ["Space"] = ("Space", 32, " "),
        ["Backspace"] = ("Backspace", 8, null),
        ["Delete"] = ("Delete", 46, null),
        ["ArrowUp"] = ("ArrowUp", 38, null),
        ["ArrowDown"] = ("ArrowDown", 40, null),
        ["ArrowLeft"] = ("ArrowLeft", 37, null),
        ["ArrowRight"] = ("ArrowRight", 39, null),
        ["Home"] = ("Home", 36, null),
        ["End"] = ("End", 35, null),
        ["PageUp"] = ("PageUp", 33, null),
        ["PageDown"] = ("PageDown", 34, null)
    };

    private readonly CoreWebView2 _core;
    private readonly Func<bool> _busy;
    private readonly bool _animate;
    private readonly Func<CoreWebView2ScriptDialogKind, string, Task<bool>> _askUser;
    private readonly List<string> _notes = [];
    private bool _loading;
    private TaskCompletionSource? _question;
    private bool _typed;
    private int _next = 1;

    /// <summary>Gets or sets how long a call waits for the user to answer a question of the page.</summary>
    internal TimeSpan QuestionTimeout { get; set; } = TimeSpan.FromSeconds(45);

    private PageDriver(CoreWebView2 core, Func<bool> busy, bool animate, Func<CoreWebView2ScriptDialogKind, string, Task<bool>> askUser)
    {
        _core = core;
        _busy = busy;
        _animate = animate;
        _askUser = askUser;
    }

    /// <summary>Prepares a WebView, before it navigates.</summary>
    /// <param name="core">The WebView.</param>
    /// <param name="busy">Whether a command of the page still runs.</param>
    /// <param name="animate">Show the user what happens: a pointer goes to the element, the text comes letter by letter.</param>
    /// <param name="askUser">Shows a dialog of the page to the user; whether they said OK. Only they answer, never the client.</param>
    public static async Task<PageDriver> AttachAsync(CoreWebView2 core, Func<bool> busy, bool animate, Func<CoreWebView2ScriptDialogKind, string, Task<bool>> askUser)
    {
        var driver = new PageDriver(core, busy, animate, askUser) { _loading = true };

        // Not the dialogs of the WebView: OnScriptDialog shows them, and knows while one waits for the user
        core.Settings.AreDefaultScriptDialogsEnabled = false;
        core.ScriptDialogOpening += driver.OnScriptDialog;
        core.NavigationStarting += (_, args) => driver._loading = !args.Cancel;
        core.NavigationCompleted += (_, _) => driver._loading = false;
        core.DownloadStarting += (_, args) =>
        {
            args.Cancel = true;
            driver._notes.Add("The page wanted to download a file; that is only for the user.");
        };
        core.GetDevToolsProtocolEventReceiver("Page.fileChooserOpened").DevToolsProtocolEventReceived += (_, _) =>
            driver._notes.Add("The page asked for a file of the user; only the user can choose one.");

        await core.AddScriptToExecuteOnDocumentCreatedAsync(PageScript.Errors);
        await core.CallDevToolsProtocolMethodAsync("Page.enable", "{}");
        await core.CallDevToolsProtocolMethodAsync("Page.setInterceptFileChooserDialog", """{"enabled":true}""");
        // The client opens the page again to see its changed files
        await core.CallDevToolsProtocolMethodAsync("Network.enable", "{}");
        await core.CallDevToolsProtocolMethodAsync("Network.setCacheDisabled", """{"cacheDisabled":true}""");
        // The window need not be the active one: the user may be working in Revit
        await core.CallDevToolsProtocolMethodAsync("Emulation.setFocusEmulationEnabled", """{"enabled":true}""");
        return driver;
    }

    /// <summary>Waits until the page is quiet, then reads it.</summary>
    public async Task<PageSnapshot> ReadAsync(CancellationToken cancellationToken)
    {
        await QuestionAsync(cancellationToken);
        var busy = !await SettleAsync(cancellationToken);
        var read = await RunAsync<ReadResult>($"read({MaxContent})", cancellationToken);
        _next = Math.Max(_next, read.Next);
        var notes = _notes.ToList();
        _notes.Clear();
        return new PageSnapshot(read.Title ?? "", read.Content ?? "", read.Truncated, busy, read.Errors ?? [], notes);
    }

    /// <summary>Does one thing on the page, then reads it.</summary>
    public async Task<PageSnapshot> ActAsync(PageAction action, CancellationToken cancellationToken)
    {
        await QuestionAsync(cancellationToken);
        _typed = action.Kind is PageActionKind.Type or PageActionKind.Press;
        await (action.Kind switch
        {
            PageActionKind.Click => ClickAsync(Element(action), cancellationToken),
            PageActionKind.Type => TypeAsync(Element(action), action.Text ?? "", cancellationToken),
            PageActionKind.Choose => ChooseAsync(Element(action), action.Text ?? "", cancellationToken),
            PageActionKind.Press => PressAsync(action, cancellationToken),
            _ => throw new CommandException(CommandErrorCodes.BadRequest, $"Unknown action {action.Kind}.")
        });
        await ShowAsync("rest()", cancellationToken);
        return await ReadAsync(cancellationToken);
    }

    /// <summary>A PNG of what the window shows.</summary>
    public async Task<byte[]> CaptureAsync(CancellationToken cancellationToken)
    {
        await QuestionAsync(cancellationToken);
        await SettleAsync(cancellationToken);
        // The page as it is, without the pointer
        await ShowAsync("clear()", cancellationToken);
        using var stream = new MemoryStream();
        await _core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream).WaitAsync(CallTimeout, cancellationToken);
        return stream.ToArray();
    }


    private static int Element(PageAction action)
    {
        return action.Element ?? throw new CommandException(CommandErrorCodes.BadRequest, $"{action.Kind} needs the number of an element, as the page text shows it in [ ].");
    }

    private async Task ClickAsync(int element, CancellationToken cancellationToken)
    {
        var point = await RunAsync<ScriptResult>($"locate({element})", cancellationToken);
        if (_animate)
        {
            await AimAsync(element, cancellationToken);
            // The page may have moved it meanwhile
            point = await RunAsync<ScriptResult>($"locate({element})", cancellationToken);
            await ShowAsync("wave()", cancellationToken);
        }

        await MouseAsync("mouseMoved", point, "none", 0, cancellationToken);
        await MouseAsync("mousePressed", point, "left", 1, cancellationToken);
        await MouseAsync("mouseReleased", point, "left", 1, cancellationToken);
    }

    private async Task ChooseAsync(int element, string option, CancellationToken cancellationToken)
    {
        await AimAsync(element, cancellationToken);
        await ShowAsync("wave()", cancellationToken);
        await RunAsync<ScriptResult>($"choose({element}, {JsonSerializer.Serialize(option)})", cancellationToken);
    }

    /// <summary>Brings the pointer to an element and waits until it is there.</summary>
    private async Task AimAsync(int element, CancellationToken cancellationToken)
    {
        if (await ShowAsync($"aim({element})", cancellationToken) is { Ms: > 0 } moving)
        {
            await Task.Delay(moving.Ms, cancellationToken);
        }
    }

    /// <summary>Draws something for the user who watches; nothing when that is off.</summary>
    private async Task<ScriptResult?> ShowAsync(string call, CancellationToken cancellationToken)
    {
        if (!_animate)
        {
            return null;
        }

        try
        {
            return await RunAsync<ScriptResult>(call, cancellationToken);
        }
        catch (CommandException)
        {
            // Only decoration: a page that cannot show it, or is loading, still does its work
            return null;
        }
    }

    private Task MouseAsync(string type, ScriptResult point, string button, int clicks, CancellationToken cancellationToken)
    {
        return ProtocolAsync("Input.dispatchMouseEvent", new { type, x = point.X, y = point.Y, button, clickCount = clicks }, cancellationToken);
    }

    private async Task TypeAsync(int element, string text, CancellationToken cancellationToken)
    {
        await AimAsync(element, cancellationToken);
        var focused = await RunAsync<ScriptResult>($"focus({element}, true, {JsonSerializer.Serialize(text)})", cancellationToken);
        if (focused.Done)
        {
            return;
        }

        // The old text is selected: what comes replaces it
        if (text.Length == 0)
        {
            await KeyAsync("Delete", cancellationToken);
        }
        else
        {
            foreach (var part in _animate ? Parts(text) : [text])
            {
                await ProtocolAsync("Input.insertText", new { text = part }, cancellationToken);
                if (_animate)
                {
                    await Task.Delay(35, cancellationToken);
                }
            }
        }
    }

    /// <summary>Letter by letter; a long text in 40 parts, so that it takes no longer. Never through the middle of a character.</summary>
    internal static IEnumerable<string> Parts(string text)
    {
        var letters = System.Globalization.StringInfo.ParseCombiningCharacters(text);
        var size = (letters.Length + 39) / 40;
        for (var index = 0; index < letters.Length; index += size)
        {
            yield return text[letters[index]..(index + size < letters.Length ? letters[index + size] : text.Length)];
        }
    }

    private async Task PressAsync(PageAction action, CancellationToken cancellationToken)
    {
        if (action.Text is not { } key || !Keys.ContainsKey(key))
        {
            throw new CommandException(CommandErrorCodes.BadRequest, $"Press takes one of these keys: {string.Join(", ", Keys.Keys)}.");
        }

        if (action.Element is { } element)
        {
            await AimAsync(element, cancellationToken);
            await RunAsync<ScriptResult>($"focus({element}, false)", cancellationToken);
        }

        await KeyAsync(key, cancellationToken);
    }

    private async Task KeyAsync(string name, CancellationToken cancellationToken)
    {
        var (code, keyCode, text) = Keys[name];
        var key = code == "Space" ? " " : code;
        await ProtocolAsync("Input.dispatchKeyEvent", text is null
            ? new { type = "rawKeyDown", key, code, windowsVirtualKeyCode = keyCode }
            : new { type = "keyDown", key, code, windowsVirtualKeyCode = keyCode, text }, cancellationToken);
        await ProtocolAsync("Input.dispatchKeyEvent", new { type = "keyUp", key, code, windowsVirtualKeyCode = keyCode }, cancellationToken);
    }

    /// <summary>Waits until the page is loaded and none of its commands runs. <see langword="false" /> when it still works after a while.</summary>
    private async Task<bool> SettleAsync(CancellationToken cancellationToken)
    {
        var end = DateTime.UtcNow + CallTimeout;
        var quiet = 0;
        // Quiet for a while, not once: a page often calls the next command with the answer of the last, and after typing it
        // waits for the user to pause (300 to 500 ms) before it does anything
        var enough = _typed ? 7 : 3;
        _typed = false;
        while (quiet < enough)
        {
            if (_question is not null)
            {
                await QuestionAsync(cancellationToken);
                end = DateTime.UtcNow + CallTimeout;
            }

            if (DateTime.UtcNow > end)
            {
                return false;
            }

            await Task.Delay(100, cancellationToken);
            quiet = _loading || _busy() ? 0 : quiet + 1;
        }

        return true;
    }

    private async Task<T> RunAsync<T>(string call, CancellationToken cancellationToken) where T : ScriptResult
    {
        var script = $"(function () {{ try {{ ({PageScript.Library})({_next}); return window.__atPage.{call}; }} catch (e) {{ return {{ error: 'The page could not be read: ' + e.message }}; }} }})()";
        var json = await AnswerAsync(_core.ExecuteScriptAsync(script), cancellationToken);
        var result = JsonSerializer.Deserialize<T>(json, Json) ?? throw new CommandException(PageErrorCodes.PageFailed, "The page gave no answer. It may be loading: read it again.");
        return result.Error is null ? result : throw new CommandException(PageErrorCodes.PageActionRefused, result.Error);
    }

    private async Task ProtocolAsync(string method, object parameters, CancellationToken cancellationToken)
    {
        await AnswerAsync(_core.CallDevToolsProtocolMethodAsync(method, JsonSerializer.Serialize(parameters)), cancellationToken);
    }

    /// <summary>Waits for an answer of the page; a question to the user stops its scripts for as long as they need.</summary>
    private async Task<string> AnswerAsync(Task<string> answer, CancellationToken cancellationToken)
    {
        try
        {
            try
            {
                return await answer.WaitAsync(CallTimeout, cancellationToken);
            }
            catch (TimeoutException) when (_question is not null)
            {
                await QuestionAsync(cancellationToken);
                return await answer.WaitAsync(CallTimeout, cancellationToken);
            }
        }
        catch (TimeoutException)
        {
            throw new CommandException(PageErrorCodes.PageFailed, "The page does not answer: a script of it may run without end. Open the button again.");
        }
    }

    /// <summary>Waits while the page asks the user something.</summary>
    private async Task QuestionAsync(CancellationToken cancellationToken)
    {
        while (_question is { } question)
        {
            try
            {
                await question.Task.WaitAsync(QuestionTimeout, cancellationToken);
            }
            catch (TimeoutException)
            {
                throw new CommandException(PageErrorCodes.PageWaitsForUser,
                    "The page asks the user a question in Revit, and only they can answer it. Tell them, and read the page after their answer: what they confirm runs then. Do not repeat the action.");
            }
        }
    }

    private async void OnScriptDialog(object? sender, CoreWebView2ScriptDialogOpeningEventArgs args)
    {
        if (args.Kind == CoreWebView2ScriptDialogKind.Beforeunload)
        {
            args.Accept();
            return;
        }

        // Whoever clicked: a page asks before it changes something, and that is for the user to say
        var question = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _question = question;
        try
        {
            using var deferral = args.GetDeferral();
            var message = args.Message;
            var accepted = await _askUser(args.Kind, message);
            if (accepted)
            {
                args.Accept();
            }

            _notes.Add(args.Kind == CoreWebView2ScriptDialogKind.Alert
                ? $"The page told the user: «{message}»"
                : $"The page asked the user: «{message}» — they answered {(accepted ? "OK" : "Cancel")}.");
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            // The window was closed with the question open: nobody waits for the answer
        }
        finally
        {
            _question = null;
            question.SetResult();
        }
    }

    private record ScriptResult
    {
        public string? Error { get; init; }

        public double X { get; init; }

        public double Y { get; init; }

        public bool Done { get; init; }

        public int Ms { get; init; }
    }

    private sealed record ReadResult : ScriptResult
    {
        public string? Title { get; init; }

        public string? Content { get; init; }

        public bool Truncated { get; init; }

        public IReadOnlyList<string>? Errors { get; init; }

        [JsonPropertyName("next")]
        public int Next { get; init; }
    }
}
