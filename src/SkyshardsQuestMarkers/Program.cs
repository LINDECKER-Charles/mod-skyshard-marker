using System.CommandLine;
using SkyshardsQuestMarkers.Cli;
using SkyshardsQuestMarkers.Patching;

var mo2Ini = new Option<string?>("--mo2-ini")
{
    Description = "Chemin de ModOrganizer.ini (défaut : instance globale MO2 gérant Skyrim SE avec Skyshards).",
    Recursive = true,
};
var profile = new Option<string?>("--profile")
{
    Description = "Profil MO2 à lire (défaut : selected_profile de l'instance).",
    Recursive = true,
};
var basePlugin = new Option<string?>("--base")
{
    Description = "Skyshards.esp à patcher à la place de ceux fournis par MO2 (release absente de MO2, traduction, autre "
        + "ESL-ification). Un fichier différent des releases Nexus produit ses sorties dans work/custom/.",
    Recursive = true,
};
var header = new Option<string?>("--header")
{
    Description = "Version HEDR du plugin : 1.70 (défaut, lue par tous les runtimes), 1.71, ou auto (1.71 à partir de SkyrimSE.exe 1.6.1130).",
    Recursive = true,
};

var recompile = new Option<bool>("--recompile")
{
    Description = "Recompile les scripts Papyrus même si dist/ contient déjà des scripts compilés depuis les sources actuelles "
        + "(le compilateur ne produit jamais deux fois les mêmes octets).",
};

var fromDist = new Option<bool>("--from-dist")
{
    Description = "Archive les dossiers dist/ commités dans artifacts/, sans MO2 ni le jeu (CI) : fichiers exacts du mod, "
        + "octets du rapport de vérification commité, version courante ; pas de nouvelle vérification contre les masters.",
};

var root = new RootCommand("Génère SkyshardsQuestMarkers.esp : marqueurs de quête sur les objectifs des quêtes de hold de Skyshards.");
root.Options.Add(mo2Ini);
root.Options.Add(profile);
root.Options.Add(basePlugin);
root.Options.Add(header);

void Verb(string name, string description, Func<Commands, ParseResult, int> verb, params Option[] options)
{
    var command = new Command(name, description);
    foreach (var option in options)
    {
        command.Options.Add(option);
    }

    command.SetAction(parse => Commands.Run(
        new CliArguments(parse.GetValue(mo2Ini), parse.GetValue(profile), parse.GetValue(basePlugin), parse.GetValue(header)),
        commands => verb(commands, parse)));
    root.Subcommands.Add(command);
}

Verb("env", "Étape 0 : détecte MO2, le profil, le jeu et copie chaque Skyshards.esp fourni par MO2 dans work/plugins/.", (c, _) => c.Env());
Verb("dump", "Étape 2 : exporte les quêtes et les refs Skyshard de chaque base dans work/dump/.", (c, _) => c.Dump());
Verb("map", "Étape 3 : associe chaque objectif de quête de hold à sa ref Skyshard (docs/<variante>/mapping.csv).", (c, _) => c.Map());
Verb(
    "build",
    "Étapes 4 et 5 : génère le patch de chaque variante, le vérifie, puis le publie dans dist/<variante>/ avec docs/<variante>/verification.md.",
    (c, parse) => c.Build(parse.GetValue(recompile)),
    recompile);
Verb("verify", "Étape 5 seule : revérifie les patchs publiés contre l'environnement courant, sans rien écrire.", (c, _) => c.Verify());
Verb("deploy", "Étape 6 : revérifie le patch du Skyshards.esp chargé par MO2 puis le dépose dans le dossier de mod « Skyshards Quest Markers », sans l'activer.", (c, _) => c.Deploy());
Verb(
    "package",
    "Release : revérifie le patch de chaque release Nexus puis l'archive dans work/release/ (zip reproductible + SHA256SUMS.txt).",
    (c, parse) => c.Package(parse.GetValue(fromDist)),
    fromDist);

var version = new Command("version", "Affiche la version du mod, source unique du nom des archives, du tag et de la version Nexus.");
version.SetAction(_ => Console.WriteLine(PatchSettings.Version));
root.Subcommands.Add(version);

return root.Parse(args).Invoke();
