// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// Common given names of the four languages. One in the second place leaves open whether two words are first and last name: «Anna Maria»
/// and «Muster Mira» look the same. A name that is also a family name stands here on purpose; rather empty than wrong.
/// </summary>
internal static class AboutMeGivenNames
{
    private static readonly HashSet<string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        "Adelheid", "Adrian", "Agnes", "Albert", "Alessandra", "Alessandro", "Alex", "Alexander", "Alexandra", "Alfred", "Alice",
        "Alina", "Aline", "Alois", "Amélie", "Ana", "Andrea", "Andreas", "Andrew", "André", "Angela", "Angelika", "Anita", "Anja", "Ann",
        "Anna", "Anne", "Annemarie", "Annette", "Anni", "Anton", "Antonia", "Antonio", "Ariane", "Armin", "Arno", "Arnold", "Arthur",
        "Astrid", "Aurélie", "Axel",
        "Barbara", "Beat", "Beate", "Beatrice", "Beatrix", "Benedikt", "Benjamin", "Benno", "Bernadette", "Bernard", "Bernd", "Bernhard",
        "Bertha", "Bettina", "Bianca", "Birgit", "Brigitte", "Britta", "Bruno",
        "Camille", "Carina", "Carl", "Carla", "Carlo", "Carmen", "Carole", "Caroline", "Catherine", "Chantal", "Charles", "Charlotte",
        "Chiara", "Chloé", "Christa", "Christian", "Christiane", "Christina", "Christine", "Christoph", "Christophe", "Christopher",
        "Claire", "Clara", "Claude", "Claudia", "Claudio", "Clemens", "Corinne", "Cornelia", "Cécile", "Céline",
        "Dagmar", "Daniel", "Daniela", "Daniele", "Danielle", "David", "Davide", "Denis", "Denise", "Detlef", "Diana", "Diego", "Dieter",
        "Dirk", "Dominik", "Dominique", "Dora", "Doris", "Dorothea",
        "Eberhard", "Eckhard", "Edgar", "Edith", "Eduard", "Edward", "Elena", "Eleonora", "Elfriede", "Elias", "Elisa", "Elisabeth",
        "Elizabeth", "Elke", "Ella", "Elsa", "Elsbeth", "Emil", "Emilia", "Emily", "Emma", "Emmanuel", "Enrico", "Erich", "Erik",
        "Erika", "Erna", "Ernst", "Erwin", "Esther", "Eugen", "Eva", "Evelyn", "Evelyne",
        "Fabian", "Fabienne", "Fabio", "Federico", "Felix", "Ferdinand", "Florence", "Florian", "Francesca", "Francesco", "Franco",
        "Frank", "Franz", "Franziska", "François", "Françoise", "Frieda", "Friedrich", "Fritz", "Frédéric",
        "Gabriel", "Gabriela", "Gabriele", "Gabrielle", "Georg", "George", "Georges", "Gerda", "Gerhard", "Gertrud", "Giacomo", "Gian",
        "Gianni", "Giorgio", "Giovanna", "Giovanni", "Gisela", "Giulia", "Giuseppe", "Gottfried", "Greta", "Guido", "Gustav", "Gérard",
        "Günter", "Günther",
        "Hanna", "Hannah", "Hannelore", "Hannes", "Hans", "Harald", "Harry", "Hartmut", "Hedwig", "Heidi", "Heike", "Heiko", "Heiner",
        "Heinrich", "Heinz", "Helen", "Helena", "Helene", "Helga", "Helmut", "Henri", "Henry", "Herbert", "Heribert", "Hermann",
        "Hildegard", "Holger", "Horst", "Hubert", "Hugo",
        "Ida", "Ignaz", "Ilse", "Ines", "Inga", "Inge", "Ingeborg", "Ingo", "Ingrid", "Irene", "Irma", "Isabel", "Isabella", "Isabelle",
        "Ivan",
        "Jack", "Jacqueline", "Jacques", "Jakob", "James", "Jan", "Jana", "Jane", "Janine", "Jean", "Jeanne", "Jeannette", "Jennifer",
        "Jens", "Jessica", "Joachim", "Joanna", "Jochen", "Johann", "Johanna", "Johannes", "John", "Jonas", "Jonathan", "Josef",
        "Joseph", "Josephine", "Joël", "Juan", "Judith", "Julia", "Julian", "Juliane", "Julie", "Julien", "Justin", "Jutta", "Jörg",
        "Jürg", "Jürgen",
        "Kai", "Karen", "Karin", "Karl", "Karla", "Karolin", "Karoline", "Kaspar", "Katharina", "Kathrin", "Katja", "Katrin", "Kevin",
        "Kim", "Klara", "Klaus", "Konrad", "Konstantin", "Kristina", "Kurt", "Käthe",
        "Lara", "Lars", "Laura", "Laure", "Laurent", "Lea", "Lena", "Leo", "Leon", "Leonardo", "Leonie", "Lia", "Lina", "Linda", "Lisa",
        "Lise", "Livia", "Lorenz", "Lorenzo", "Lotte", "Lotti", "Louis", "Louise", "Luc", "Luca", "Lucas", "Lucia", "Lucie", "Ludwig",
        "Luigi", "Luis", "Luisa", "Luise", "Lukas", "Lydia", "Léa", "Léon",
        "Madeleine", "Magdalena", "Maja", "Manfred", "Manuel", "Manuela", "Marc", "Marcel", "Marco", "Margaret", "Margarete",
        "Margaretha", "Margrit", "Maria", "Marianne", "Marie", "Mariella", "Marina", "Mario", "Marion", "Maritta", "Mark", "Marko",
        "Markus", "Marlene", "Marlies", "Marta", "Martha", "Martin", "Martina", "Martine", "Mary", "Massimo", "Mathias", "Mathieu",
        "Mathilde", "Matteo", "Matthias", "Maurice", "Max", "Maximilian", "Melanie", "Mia", "Michael", "Michel", "Michela", "Michele",
        "Michelle", "Michèle", "Mira", "Miriam", "Mirjam", "Monica", "Monika", "Monique", "Moritz",
        "Nadia", "Nadine", "Natalie", "Nathalie", "Nicola", "Nicolas", "Nicole", "Niklas", "Niklaus", "Nina", "Noah", "Noemi", "Nora",
        "Norbert",
        "Olaf", "Oliver", "Olivia", "Olivier", "Oskar", "Othmar", "Otto",
        "Paola", "Paolo", "Pascal", "Patricia", "Patrick", "Paul", "Paula", "Paulina", "Pauline", "Peter", "Petra", "Philipp",
        "Philippe", "Pia", "Pierre", "Pietro", "Pius",
        "Rahel", "Rainer", "Ralf", "Ralph", "Raphael", "Rebecca", "Regina", "Regula", "Reinhard", "Reinhold", "Renata", "Renate", "René",
        "Renée", "Reto", "Riccardo", "Richard", "Rita", "Robert", "Roberta", "Roberto", "Roger", "Roland", "Rolf", "Roman", "Romy",
        "Rosa", "Rosemarie", "Rosmarie", "Roswitha", "Ruben", "Rudolf", "Rupert", "Ruth",
        "Sabine", "Sabrina", "Samuel", "Sandra", "Sandro", "Sara", "Sarah", "Sebastian", "Severin", "Sibylle", "Siegfried", "Sigrid",
        "Silke", "Silvan", "Silvia", "Simon", "Simona", "Simone", "Sofia", "Sonja", "Sophia", "Sophie", "Stefan", "Stefanie", "Stefano",
        "Steffen", "Stephan", "Stephen", "Stéphane", "Stéphanie", "Susan", "Susanna", "Susanne", "Suzanne", "Sven", "Sylvia", "Sylvie",
        "Tamara", "Tanja", "Tatjana", "Teresa", "Theo", "Theodor", "Theres", "Therese", "Thierry", "Thomas", "Tim", "Timo", "Tina",
        "Tobias", "Tom", "Toni", "Torsten",
        "Udo", "Ueli", "Ulf", "Uli", "Ulrich", "Ulrike", "Urs", "Ursula", "Ute", "Uwe",
        "Valentin", "Valentina", "Valeria", "Valérie", "Vanessa", "Vera", "Verena", "Veronika", "Viktor", "Viktoria", "Vincent",
        "Vincenzo", "Virginie", "Vittorio", "Vreni",
        "Walter", "Waltraud", "Wendelin", "Werner", "Wilhelm", "Willi", "William", "Wolf", "Wolfgang",
        "Xaver", "Yannick", "Yves", "Yvette", "Yvonne", "Zoé",
    };

    /// <param name="word">One word of a name</param>
    public static bool Contains(string word) => Known.Contains(word);
}
