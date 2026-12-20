// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth;
using Klacks.Common.Api.Auth.Endpoints;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Llm;
using Klacks.Common.Api.McpClient.Endpoints;
using Klacks.Common.Api.Preferences;
using Klacks.Common.Api.Speech;

namespace Klacks.Regista.Api.Presentation.Security;

/// <summary>
/// Maps the routes of the Klacks.Common areas Regista uses: the owner sign-in (setup, sign-in, sign-out, password, authenticator, sign-in
/// log), the preferences, the speech settings (recognition, transcription, glossary), the LLM settings and the connections to other apps
/// (McpClient). Every preference, speech and LLM route, reads included,
/// is pinned to the owner's cookie scheme of the Auth area; the Auth and McpClient routes pin themselves. Writes are in addition covered
/// by the request guard header (<c>RequestGuardMiddleware</c>) and the library's Origin rule.
/// </summary>
public static class CommonEndpointSetup
{
    /// <param name="app">The application whose routes receive the endpoints</param>
    public static IEndpointRouteBuilder MapRegistaCommon(this IEndpointRouteBuilder app)
    {
        app.MapKlacksCommonAuth();
        app.MapKlacksCommonPreferences(RequireOwner);
        app.MapKlacksCommonSpeech(RequireOwner);
        app.MapKlacksCommonLlm(RequireOwner);
        app.MapKlacksCommonMcpClient();
        return app;
    }

    private static void RequireOwner(IEndpointConventionBuilder endpoint, KcEndpointKind kind) =>
        endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName);
}
