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
/// <param name="SearchTitle">The question for a search</param>
/// <param name="SearchSends">Where the words of a search go</param>
/// <param name="WrittenByRatio">Who wrote the words</param>
/// <param name="EarlierSearch">An earlier search of this request may have run</param>
/// <param name="Sources">The sentence naming what was read before; <c>{0}</c> is the list</param>
/// <param name="SourceDated">A source with the date its answer carried</param>
/// <param name="SourcePasted">Pasted text as a source</param>
/// <param name="SourceRemembered">Remembered pasted text as a source</param>
/// <param name="WarningsTitle">The question for the official warnings</param>
/// <param name="WarningsShown">Who shows the official text and where it does not go</param>
/// <param name="WarningsHint">Where the owner allows the reading for good</param>
/// <param name="Culture">The .NET culture dates are written in</param>
/// <param name="DayFormat">How a calendar day is written in that culture: day, month name and year, in German in digits</param>
public sealed record WaitingCallTexts(
    string Title, string Writes, string Reads, string EarlierCallMayHaveRun, string ForeignContent, string App, string Tool, string Text, string Arguments,
    string SearchTitle, string SearchSends, string WrittenByRatio, string EarlierSearch, string Sources, string SourceDated, string SourcePasted,
    string SourceRemembered, string WarningsTitle, string WarningsShown, string WarningsHint,
    string Culture, string DayFormat)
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
        "Everything that is passed on",
        "May I search the internet for this?",
        "Ratio searches the internet. These words go to your search service.",
        "Ratio wrote this text. It can contain words from other messages. Read it before you allow it.",
        "An earlier search in this request may already have run.",
        "May contain content from {0}.",
        "{0} (dated {1})",
        "pasted text",
        "remembered pasted text",
        "May I read the severe-weather warnings for your place in Visus?",
        "Ratio shows you the official text itself. It does not go to your AI provider. Nothing is changed.",
        "If Ratio should not ask each time, set “Read severe-weather warnings” to “Allowed” on Ratio’s own page under Settings, Connected apps.",
        UiLanguages.En,
        "MMM d, yyyy");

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
            "Alles, was weitergegeben wird",
            "Darf ich im Internet danach suchen?",
            "Ratio sucht im Internet. Diese Wörter gehen an deinen Suchdienst.",
            "Diesen Text hat Ratio geschrieben. Er kann Wörter aus anderen Nachrichten enthalten. Lies ihn, bevor du erlaubst.",
            "Eine frühere Suche in dieser Anfrage ist vielleicht schon gelaufen.",
            "Kann Inhalte aus {0} enthalten.",
            "{0} (vom {1})",
            "eingefügtem Text",
            "gemerktem eingefügtem Text",
            "Darf ich in Visus die Unwetterwarnungen für deinen Ort lesen?",
            "Den amtlichen Text zeigt dir Ratio selbst. Er geht nicht an deinen KI-Anbieter. Geändert wird nichts.",
            "Wenn Ratio nicht jedes Mal fragen soll, stell «Unwetterwarnungen lesen» auf Ratios eigener Seite unter Einstellungen, Verbundene Apps auf «Erlaubt».",
            UiLanguages.De,
            "dd.MM.yyyy"),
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
            "Tout ce qui est transmis",
            "Puis-je chercher cela sur Internet ?",
            "Ratio cherche sur Internet. Ces mots sont envoyés à votre service de recherche.",
            "Ratio a écrit ce texte. Il peut contenir des mots venant d’autres messages. Lisez-le avant de donner votre accord.",
            "Une recherche précédente de cette demande a peut-être déjà été effectuée.",
            "Peut reprendre des contenus venant de : {0}.",
            "{0} (du {1})",
            "texte collé",
            "texte collé mémorisé",
            "Puis-je lire dans Visus les avertissements d’intempéries pour votre lieu ?",
            "Ratio vous montre lui-même le texte officiel. Il n’est pas envoyé à votre fournisseur d’IA. Rien n’est modifié.",
            "Si Ratio ne doit pas demander à chaque fois, réglez « Lire les avertissements d’intempéries » sur « Autorisé » sur la page de Ratio, sous Paramètres, Applications connectées.",
            UiLanguages.Fr,
            "d MMM yyyy"),
        [UiLanguages.It] = new(
            "Consentire questa chiamata?",
            "Con il tuo sì, Ratio passa una sola volta esattamente il contenuto qui sotto a questa app. L’app può scrivere con esso.",
            "Con il tuo sì, Ratio passa una sola volta esattamente il contenuto qui sotto a questa app. Lo strumento legge soltanto.",
            "Una chiamata precedente di questo strumento potrebbe essere già stata eseguita. Controlla prima nell’app.",
            "Ratio ha letto contenuti provenienti da altrove prima di questa chiamata. Verifica di voler davvero passare il contenuto qui sotto.",
            "App",
            "Strumento",
            "Testo",
            "Tutto ciò che viene passato",
            "Posso cercarlo su Internet?",
            "Ratio cerca in Internet. Queste parole vanno al tuo servizio di ricerca.",
            "Questo testo l’ha scritto Ratio. Può contenere parole di altri messaggi. Leggilo prima di permettere.",
            "Una ricerca precedente di questa richiesta potrebbe essere già stata eseguita.",
            "Può contenere contenuti provenienti da: {0}.",
            "{0} (del {1})",
            "testo incollato",
            "testo incollato memorizzato",
            "Posso leggere in Visus le allerte meteo per il tuo luogo?",
            "Il testo ufficiale te lo mostra Ratio stesso. Non va al tuo fornitore di IA. Non viene modificato nulla.",
            "Se Ratio non deve chiedere ogni volta, imposta «Leggere le allerte meteo» su «Consentito» nella pagina di Ratio, in Impostazioni, App collegate.",
            UiLanguages.It,
            "d MMM yyyy"),
    };

    /// <param name="language">The UI language of the owner; null or unknown gives English</param>
    public static WaitingCallTexts Of(string? language) =>
        language is not null && ByLanguage.TryGetValue(language, out var texts) ? texts : English;
}
