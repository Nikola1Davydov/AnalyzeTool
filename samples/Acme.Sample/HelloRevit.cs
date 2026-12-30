using AnalyseTool.Sdk;

namespace Acme.Sample
{
    /// <summary>
    /// Minimal sample extension command. Registered as "acme.sample.Hello" (extension id from
    /// plugin.json + the [RevitCommand] name) and callable from JS via AT.invoke("acme.sample.Hello").
    /// Demonstrates: command metadata via [RevitCommand] (Description/ReadOnly), a typed request and
    /// result (their JSON schemas go to MCP), and the one rule: touch the Revit model only inside
    /// RunInRevitAsync.
    /// </summary>
    [RevitCommand("Hello",
        Description = "Greets the caller and reports the active view name and current selection count. " +
                      "Optionally include a name to personalize the greeting.",
        ReadOnly = true)]
    public sealed class HelloRevit : RevitTask<HelloRevit.Input, HelloRevit.Greeting>
    {
        protected override Task<Greeting> ExecuteAsync(Input input, IRevitContext revitContext, CancellationToken cancellationToken)
        {
            return revitContext.RunInRevitAsync(app =>
            {
                Autodesk.Revit.UI.UIDocument uiDoc = app.ActiveUIDocument;
                int selectedCount = uiDoc.Selection.GetElementIds().Count;
                string activeView = uiDoc.Document.ActiveView.Name;
                string who = string.IsNullOrWhiteSpace(input.Name) ? "world" : input.Name;

                return new Greeting($"Hello, {who}, from Acme.Sample!", selectedCount, activeView);
            });
        }

        /// <summary>The page reads these names as written: result.Message.</summary>
        public sealed record Greeting(string Message, int SelectedCount, string ActiveView);

        public sealed record Input
        {
            [System.ComponentModel.Description("Optional name to greet; defaults to \"world\".")]
            public string? Name { get; set; }
        }
    }
}
