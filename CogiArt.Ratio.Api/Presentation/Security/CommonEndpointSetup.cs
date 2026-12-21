// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.McpClient.Endpoints;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.Speech;

namespace CogiArt.Ratio.Api.Presentation.Security;

/// <summary>
/// Maps the routes of the CogiArt.Common areas Ratio uses: the owner sign-in (setup, sign-in, sign-out, password, authenticator, sign-in
/// log), the preferences, the speech settings (recognition, transcription, glossary), the LLM settings and the connections to other apps
/// (McpClient). Every preference, speech and LLM route, reads included,
/// is pinned to the owner's cookie scheme of the Auth area; the Auth and McpClient routes pin themselves. Writes are in addition covered
/// by the request guard header (<c>RequestGuardMiddleware</c>) and the library's Origin rule.
/// </summary>
public static class CommonEndpointSetup
{
    /// <param name="app">The application whose routes receive the endpoints</param>
    public static IEndpointRouteBuilder MapRatioCommon(this IEndpointRouteBuilder app)
    {
        app.MapCogiArtCommonAuth();
        app.MapCogiArtCommonPreferences(RequireOwner);
        app.MapCogiArtCommonSpeech(RequireOwner);
        app.MapCogiArtCommonLlm(RequireOwner);
        app.MapCogiArtCommonMcpClient();
        return app;
    }

    private static void RequireOwner(IEndpointConventionBuilder endpoint, KcEndpointKind kind) =>
        endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName);
}
