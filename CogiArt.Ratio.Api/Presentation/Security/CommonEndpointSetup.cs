// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Confirm;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.McpClient.Endpoints;
using CogiArt.Common.Api.OwnerNotices;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.Speech;
using CogiArt.Ratio.Api.Infrastructure.Storage;

namespace CogiArt.Ratio.Api.Presentation.Security;

/// <summary>
/// Maps the routes of the CogiArt.Common areas Ratio uses: the owner sign-in (setup, sign-in, sign-out, password, authenticator, sign-in
/// log), the preferences, the speech settings (recognition, transcription, glossary), the LLM settings, the connections to other apps
/// (McpClient) and the linked side of AppLink (the link to the app that manages the AI providers). Every preference, speech, LLM and
/// AppLink route and the security notices, reads included, is pinned to the owner's cookie scheme of the Auth area; the Auth and McpClient routes pin themselves.
/// Connecting, applying and adopting a link, and adding an AI provider or sending a new address or key, need a fresh sign-in (<see cref="KcAppLinkFreshSignIn.LibraryAuth"/>): the library adds that demand
/// after <c>RequireOwner</c>, which ignores the endpoint kind. Writes are in addition covered by the request guard header
/// (<c>RequestGuardMiddleware</c>) and the library's Origin rule. Besides the session routes of the Auth area, these answer without a session: the
/// routes of the shared sign-in at the house (they open the session, so there is none yet; the request guard covers their writes) and the library's
/// identity ping of the desktop shell (<c>GET api/instance/ping</c>, this computer only, never in the server mode); its secret is the
/// file <c>instance-secret</c> below the data root (<see cref="RatioDataRoot"/>), new at every start.
/// </summary>
public static class CommonEndpointSetup
{
    /// <param name="app">The application whose routes receive the endpoints</param>
    public static IEndpointRouteBuilder MapRatioCommon(this IEndpointRouteBuilder app)
    {
        var configuration = app.ServiceProvider.GetRequiredService<IConfiguration>();
        app.MapCogiArtCommonInstanceProof(RatioDataRoot.Resolve(configuration[RatioDataRoot.Key]));
        app.MapCogiArtCommonAuth();
        app.MapCogiArtCommonPreferences(RequireOwner);
        app.MapCogiArtCommonSpeech(RequireOwner);
        app.MapCogiArtCommonLlm(RequireOwner);
        app.MapCogiArtCommonMcpClient(FramedCheckGuard.Attach);
        app.MapCogiArtCommonAppLinkLinked(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, RequireOwner);
        app.MapCogiArtCommonSignInLinked((_, _) => { });
        app.MapCogiArtCommonOwnerNotices(RequireOwner);
        app.MapCogiArtCommonConfirm(RequireOwner);
        return app;
    }

    private static void RequireOwner(IEndpointConventionBuilder endpoint, KcEndpointKind kind) =>
        endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName);
}
