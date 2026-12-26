// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Preferences;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The fixed texts of the confirmation of a waiting tool call in one UI language.
/// </summary>
/// <param name="Title">The question</param>
/// <param name="Writes">What a yes does with a tool that writes</param>
/// <param name="Reads">What a yes does with a tool that only reads</param>
/// <param name="EarlierCallMayHaveRun">An earlier call of the same tool may have run</param>
/// <param name="ForeignContent">The call was asked for after content from elsewhere was read</param>
/// <param name="App">Label of the app the call goes to</param>
/// <param name="Tool">Label of the tool</param>
/// <param name="Text">Label above the text that is passed on</param>
/// <param name="Arguments">Label above all arguments</param>
public sealed record WaitingCallTexts(
    string Title, string Writes, string Reads, string EarlierCallMayHaveRun, string ForeignContent, string App, string Tool, string Text, string Arguments)
{
    private static readonly WaitingCallTexts English = new(
        "Allow this call?",
        "With your yes Ratio passes exactly the content below to this app, once. The app can write with it.",
        "With your yes Ratio passes exactly the content below to this app, once. The tool only reads.",
        "An earlier call of this tool may already have run. Check in the app first.",
        "Ratio read content from elsewhere before it asked for this call. Check that the content below is what you want to pass on.",
        "App",
        "Tool",
        "Text",
        "Everything that is passed on");

    private static readonly Dictionary<string, WaitingCallTexts> ByLanguage = new(StringComparer.Ordinal)
    {
        [UiLanguages.De] = new(
            "Diesen Aufruf erlauben?",
            "Mit deinem Ja gibt Ratio genau den Inhalt unten einmal an diese App weiter. Die App kann damit schreiben.",
            "Mit deinem Ja gibt Ratio genau den Inhalt unten einmal an diese App weiter. Das Werkzeug liest nur.",
            "Ein früherer Aufruf dieses Werkzeugs wurde vielleicht schon ausgeführt. Schau zuerst in der App nach.",
            "Ratio hat vor diesem Aufruf fremde Inhalte gelesen. Prüfe, ob du den Inhalt unten wirklich weitergeben willst.",
            "App",
            "Werkzeug",
            "Text",
            "Alles, was weitergegeben wird"),
        [UiLanguages.En] = English,
        [UiLanguages.Fr] = new(
            "Autoriser cet appel ?",
            "Avec votre oui, Ratio transmet une seule fois exactement le contenu ci-dessous à cette app. L’app peut écrire avec.",
            "Avec votre oui, Ratio transmet une seule fois exactement le contenu ci-dessous à cette app. L’outil ne fait que lire.",
            "Un appel précédent de cet outil a peut-être déjà été exécuté. Vérifiez d’abord dans l’app.",
            "Ratio a lu des contenus venus d’ailleurs avant cet appel. Vérifiez que vous voulez vraiment transmettre le contenu ci-dessous.",
            "App",
            "Outil",
            "Texte",
            "Tout ce qui est transmis"),
        [UiLanguages.It] = new(
            "Consentire questa chiamata?",
            "Con il tuo sì, Ratio passa una sola volta esattamente il contenuto qui sotto a questa app. L’app può scrivere con esso.",
            "Con il tuo sì, Ratio passa una sola volta esattamente il contenuto qui sotto a questa app. Lo strumento legge soltanto.",
            "Una chiamata precedente di questo strumento potrebbe essere già stata eseguita. Controlla prima nell’app.",
            "Ratio ha letto contenuti provenienti da altrove prima di questa chiamata. Verifica di voler davvero passare il contenuto qui sotto.",
            "App",
            "Strumento",
            "Testo",
            "Tutto ciò che viene passato"),
    };

    /// <param name="language">The UI language of the owner; null or unknown gives English</param>
    public static WaitingCallTexts Of(string? language) =>
        language is not null && ByLanguage.TryGetValue(language, out var texts) ? texts : English;
}
