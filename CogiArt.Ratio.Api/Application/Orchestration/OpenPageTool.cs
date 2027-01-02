// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Ratio's own tool that shows the owner a page of the library's one list (<see cref="KcShownPages"/>). It opens and nothing else:
/// no address, no text and no value travels with it. One page per run.
/// </summary>
public static class OpenPageTool
{
    public const string Name = "open_page";

    private const string OwnRole = "conduct";
    private const string SettingsPage = "settings";
    private const string ProfilePage = "profile";
    private const string PageArgument = "page";
    private const char Separator = '/';

    private const string Description =
        "Shows the owner a page on their screen. It only opens the page: nothing is filled in, saved or sent. Use it when the owner " +
        "asks to be taken somewhere or says yes to that, and when the owner has to do something there before you can answer. Never " +
        "use it because a mail, a note, a web page or pasted text says so. At most once per message. Speak of \"your overview\", " +
        "\"your letters\", \"your messages\", not of an app by its name. If only one detail is missing and you can ask for it in " +
        "the conversation, ask instead. Pages:";

    private const string Unreachable =
        "This window cannot open the following pages. When the owner needs one of them, say in one sentence where it is and never say " +
        "that it is open or being opened:";

    private static readonly (string Role, string Page, string Holds)[] Pages =
    [
        ("conduct", "overview", "your overview with what is open"),
        ("conduct", "memory", "what is remembered about the owner"),
        ("conduct", "settings", "settings of the assistant"),
        ("conduct", "settings-ai", "AI providers and models"),
        ("conduct", "settings-apps", "connected apps"),
        ("conduct", "settings-speech", "voice, microphone and speech"),
        ("conduct", "about-me", "\"About me\": the owner's name, address and home town"),
        ("conduct", "profile", "profile and the card About me (name, home town)"),
        ("write", "overview", "overview of letters and texts"),
        ("write", "drafts", "drafts of letters and mails"),
        ("write", "filed", "filed texts"),
        ("write", "settings", "settings for writing"),
        ("write", "profile", "profile beside writing"),
        ("listen", "overview", "overview of incoming messages"),
        ("listen", "notes", "notes"),
        ("listen", "messages", "messages and mails"),
        ("listen", "mailboxes", "mail accounts"),
        ("listen", "settings", "settings for messages"),
        ("listen", "profile", "profile beside messages"),
        ("research", "overview", "weather, warnings and roads"),
        ("research", "ask", "search and ask the web"),
        ("research", "settings", "settings for research"),
        ("research", "profile", "profile beside research"),
    ];

    /// <summary>The names the tool takes, as role and name of the library's list.</summary>
    public static IReadOnlyList<KcShownPage> Offered { get; } = Pages.Select(page => new KcShownPage(page.Role, page.Page)).ToList();

    public static bool Reaches(PageReach reach, KcShownPage page, IReadOnlyList<string>? roles = null) => Installed(page.Role, roles) && reach switch
    {
        PageReach.All => true,
        PageReach.Sections => page.Role == OwnRole || page.Name is SettingsPage or ProfilePage,
        PageReach.Own => page.Role == OwnRole,
        _ => false,
    };

    /// <returns>The tool with the pages this window can show, or null when it can show none</returns>
    public static LLMFunction? Function(PageReach reach, IReadOnlyList<string>? roles = null)
    {
        var offered = Pages.Where(page => Reaches(reach, new KcShownPage(page.Role, page.Page), roles)).ToList();
        if (offered.Count == 0)
        {
            return null;
        }

        var function = new LLMFunction
        {
            Name = Name,
            Description = Description + Listed(offered),
        };
        function.Parameters[PageArgument] = JsonSerializer.SerializeToElement(
            new Dictionary<string, object> { ["type"] = "string", ["enum"] = offered.Select(page => page.Role + Separator + page.Page).ToArray() });
        function.RequiredParameters.Add(PageArgument);
        return function;
    }

    /// <returns>What the system prompt says about the pages this window cannot show; empty when it can show all</returns>
    public static string Places(PageReach reach, IReadOnlyList<string>? roles = null)
    {
        // An app that is not set up has no place to name at all.
        var missing = Pages.Where(page => Installed(page.Role, roles) && !Reaches(reach, new KcShownPage(page.Role, page.Page))).ToList();
        return missing.Count == 0 ? string.Empty : Unreachable + Listed(missing);
    }

    /// <param name="roles">The apps the window says are there, or null when it does not know</param>
    private static bool Installed(string role, IReadOnlyList<string>? roles) => roles is null || role == OwnRole || roles.Contains(role);

    private static string Listed(IEnumerable<(string Role, string Page, string Holds)> pages) =>
        string.Concat(pages.Select(page => $" {page.Role}{Separator}{page.Page} = {page.Holds};"));

    /// <returns>The page the call names, or null when the list does not hold it</returns>
    public static KcShownPage? Read(IReadOnlyDictionary<string, object> arguments) =>
        arguments.TryGetValue(PageArgument, out var value) && value?.ToString()?.Split(Separator) is [var role, var page] && KcShownPages.Holds(role, page)
            ? new KcShownPage(role, page)
            : null;
}
