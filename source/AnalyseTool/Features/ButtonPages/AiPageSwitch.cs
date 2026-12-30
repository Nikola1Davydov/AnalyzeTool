using AnalyseTool.Hosting.Commands;
using AnalyseTool.Hosting.Policy;
using Microsoft.Extensions.Configuration;

namespace AnalyseTool.Features.ButtonPages;

/// <summary>The <c>AiPages</c> configuration section.</summary>
public sealed class AiPageOptions
{
    /// <summary>The configuration section name.</summary>
    public const string SectionName = "AiPages";

    /// <summary>Gets or sets whether AI clients may use the pages of the user's buttons. Off by default, in Debug builds too.</summary>
    public bool? Enabled { get; set; }
}

/// <summary>Whether AI clients may open and operate the pages of the user's buttons: only the user turns it on.</summary>
public sealed class AiPageSwitch(IConfiguration configuration, OrganizationPolicy policy)
{
    private volatile bool _enabled = configuration.GetValue<bool?>($"{AiPageOptions.SectionName}:{nameof(AiPageOptions.Enabled)}") ?? false;

    /// <summary>Gets whether they may.</summary>
    public bool Enabled => _enabled && policy.AiPagesAllowed;

    /// <summary>Turns it on or off in this Revit; the setting itself is the caller's to save.</summary>
    public void SetEnabled(bool enabled)
    {
        OrganizationPolicy.Require(!enabled || policy.AiPagesAllowed, "AI clients to use the pages of buttons");
        _enabled = enabled;
    }

    /// <summary>Stops a call of an AI client while it is off.</summary>
    public void Require()
    {
        OrganizationPolicy.Require(policy.AiPagesAllowed, "AI clients to use the pages of buttons");
        if (!_enabled)
        {
            throw new CommandException(ButtonPageErrorCodes.AiPagesOff,
                "The user has not allowed AI clients to use the pages of buttons. Only the user can: AnalyseTool pane › profile › AI clients › «Let AI clients use the pages of my buttons». Ask them.");
        }
    }
}

/// <summary>The error codes of the button page commands.</summary>
public static class ButtonPageErrorCodes
{
    /// <summary>The user has not turned it on.</summary>
    public const string AiPagesOff = "ai_pages_off";

    /// <summary>The page of this button is not for AI clients: it is not the user's own, or the button has no page.</summary>
    public const string PageNotAllowed = "page_not_allowed";
}
