using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Onglet "Préparer le projet" : ce qu'il faut régler une fois dans un nouveau projet (et dans chaque nouvelle scène)
// pour que les shaders de l'outil s'affichent comme prévu. Chaque étape dit si elle est faite ; "Tout préparer"
// fait celles qui manquent. Sans cet onglet, ces oublis ne se voient qu'après coup dans "Vérifier la scène".
public static class ToonProjectSetup
{
    private class Step
    {
        public string title;
        public string explanation;
        public Func<bool> isDone;
        public Action apply;
        public bool optional;   // pas compris dans "Tout préparer"
        public bool done;       // dernier etat calcule
        public Action<Step> drawExtra; // reglages propres a l'etape, avec leur propre bouton "Appliquer"
    }

    private const string PostProcessName = "Post-process";
    private static string RootPrefKey => "ShaderTools_ProjectRoot_" + Application.dataPath;
    private static string Root
    {
        get => EditorPrefs.GetString(RootPrefKey, "Assets/_Projet");
        set => EditorPrefs.SetString(RootPrefKey, value);
    }

    // ---- Dossiers du jeu : liste modifiable avant de les creer (nom + regle d'import) ----

    public enum FolderKind { None, Decor, Objects, Characters, Effects, Interface }
    private static readonly string[] KindLabels =
        { "Aucune règle", "Décor (2048, LOD)", "Objets (1024, LOD)", "Personnages (2048, normales lissées)", "Effets (512)", "Interface (sprites)" };

    [Serializable]
    public class PlannedFolder
    {
        public string path;
        public FolderKind kind;
        public string origin;          // nom dans la liste de depart (vide pour un dossier ajoute) : "Réinitialiser" le retrouve
        // Etat au dernier "Appliquer" : un nom ou une regle change ensuite renomme le dossier / remplace sa regle
        public bool applied;
        public string appliedPath;     // chemin complet (Assets/...)
        public FolderKind appliedKind;
    }

    [Serializable]
    private class FolderPlanData
    {
        public List<PlannedFolder> folders = new List<PlannedFolder>();
        public List<string> removed = new List<string>();   // dossiers crees puis retires de la liste : supprimes a "Appliquer" s'ils sont vides
    }

    private static string PlanPrefKey => "ShaderTools_FolderPlan_" + Application.dataPath;
    private static FolderPlanData planData;
    private static string lastApplyMessage;

    private static FolderPlanData Data
    {
        get
        {
            if (planData == null)
            {
                string json = EditorPrefs.GetString(PlanPrefKey, "");
                planData = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<FolderPlanData>(json);
                if (planData == null || planData.folders == null) planData = new FolderPlanData { folders = DefaultPlan() };
                if (planData.removed == null) planData.removed = new List<string>();
                // Liste enregistree par une version precedente : les dossiers au nom de depart retrouvent leur origine
                var defaults = DefaultPlan().Select(f => f.origin).ToList();
                foreach (var folder in planData.folders)
                    if (string.IsNullOrEmpty(folder.origin) && defaults.Contains(folder.path)) folder.origin = folder.path;
            }
            return planData;
        }
    }

    public static List<PlannedFolder> FolderPlan => Data.folders;

    private static void SavePlan() => EditorPrefs.SetString(PlanPrefKey, JsonUtility.ToJson(Data));

    // Retire une ligne : si son dossier a ete cree, il sera supprime au prochain "Appliquer" (seulement s'il est vide)
    public static void Remove(PlannedFolder folder)
    {
        FolderPlan.Remove(folder);
        if (folder.applied && !string.IsNullOrEmpty(folder.appliedPath)) Data.removed.Add(folder.appliedPath);
    }

    // Liste de depart, en gardant le lien avec les dossiers deja crees : "Appliquer" leur rend leur nom de depart
    // au lieu d'en creer de nouveaux, et supprime (s'ils sont vides) ceux qui avaient ete ajoutes
    public static void ResetPlan()
    {
        var current = FolderPlan.ToList();
        var fresh = DefaultPlan();
        foreach (var folder in fresh)
        {
            var match = current.FirstOrDefault(c => c.origin == folder.origin);
            if (match == null) continue;
            current.Remove(match);
            folder.applied = match.applied;
            folder.appliedPath = match.appliedPath;
            folder.appliedKind = match.appliedKind;
        }
        foreach (var added in current.Where(c => c.applied && !string.IsNullOrEmpty(c.appliedPath)))
            Data.removed.Add(added.appliedPath);
        Data.folders = fresh;
        SavePlan();
    }

    private static List<PlannedFolder> DefaultPlan()
    {
        var list = new List<PlannedFolder>
        {
            new PlannedFolder { path = "Art/Decor", kind = FolderKind.Decor },
            new PlannedFolder { path = "Art/Objets", kind = FolderKind.Objects },
            new PlannedFolder { path = "Art/Personnages", kind = FolderKind.Characters },
            new PlannedFolder { path = "Art/VFX", kind = FolderKind.Effects },
            new PlannedFolder { path = "Audio", kind = FolderKind.None },
            new PlannedFolder { path = "Prefabs", kind = FolderKind.None },
            new PlannedFolder { path = "Scenes", kind = FolderKind.None },
            new PlannedFolder { path = "Scripts", kind = FolderKind.None },
            new PlannedFolder { path = "UI", kind = FolderKind.Interface },
        };
        foreach (var folder in list) folder.origin = folder.path;
        return list;
    }

    // Plus aucun fichier ni sous-dossier
    private static bool IsEmptyFolder(string folder) =>
        AssetDatabase.IsValidFolder(folder) && AssetDatabase.GetSubFolders(folder).Length == 0
            && AssetDatabase.FindAssets("", new[] { folder }).Length == 0;

    // Dossiers intermediaires laisses vides par un renommage ou une suppression (jamais le dossier du jeu lui-meme)
    private static void DeleteEmptyParents(string folder)
    {
        string parent = Path.GetDirectoryName(folder.TrimEnd('/')).Replace('\\', '/');
        while (parent.StartsWith(Root + "/", StringComparison.OrdinalIgnoreCase) && IsEmptyFolder(parent)
            && !ValidPlan().Any(f => SamePath(FullPath(f), parent) || FullPath(f).StartsWith(parent + "/", StringComparison.OrdinalIgnoreCase)))
        {
            AssetDatabase.DeleteAsset(parent);
            parent = Path.GetDirectoryName(parent).Replace('\\', '/');
        }
    }

    private static List<string> PendingRemovals() =>
        Data.removed.Where(p => p.StartsWith(Root + "/", StringComparison.OrdinalIgnoreCase) && AssetDatabase.IsValidFolder(p)
            && !ValidPlan().Any(f => SamePath(FullPath(f), p))).Distinct().ToList();

    private static string rootEdit;

    // Dossier du jeu, toujours sous Assets (sinon Unity ne voit pas les dossiers) ; null si le nom est impossible
    public static string NormalizeRoot(string root)
    {
        string inner = CleanPath(root);
        if (inner != null && inner.StartsWith("Assets", StringComparison.OrdinalIgnoreCase) && (inner.Length == 6 || inner[6] == '/'))
            inner = inner.Length == 6 ? null : inner.Substring(7);
        return inner == null ? null : "Assets/" + inner;
    }

    // Noms reserves par Windows : impossibles pour un dossier, meme avec une extension
    private static readonly HashSet<string> ReservedNames = new HashSet<string>(
        new[] { "con", "prn", "aux", "nul" }.Concat(Enumerable.Range(1, 9).SelectMany(i => new[] { "com" + i, "lpt" + i })));

    // Chemin relatif au dossier du jeu, nettoye ; null si le nom ne peut pas etre un dossier
    private static string CleanPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var parts = path.Replace('\\', '/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).ToList();
        if (parts.Count == 0 || parts.Any(p => p.Length == 0 || p.EndsWith(".") || p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || ReservedNames.Contains(p.Split('.')[0].ToLowerInvariant()))) return null;
        return string.Join("/", parts);
    }

    // Dossier de la liste : sa regle d'import ne se renomme pas a la main (le lien serait perdu)
    public static bool IsPlanFolder(string folder) => ValidPlan().Any(f => SamePath(FullPath(f), folder));

    // Regle retiree a la main pour un dossier de la liste : il passe en "Aucune règle" (sinon "Appliquer" la remettrait)
    public static void ForgetRule(string folder)
    {
        foreach (var entry in ValidPlan().Where(f => SamePath(FullPath(f), folder) && f.kind != FolderKind.None).ToList())
        {
            entry.kind = FolderKind.None;
            if (Linked(entry)) entry.appliedKind = FolderKind.None;
        }
        SavePlan();
        lastCheck = 0;
    }

    private static IEnumerable<PlannedFolder> ValidPlan() =>
        FolderPlan.Where(f => CleanPath(f.path) != null).GroupBy(f => CleanPath(f.path).ToLowerInvariant()).Select(g => g.First());

    private static string FullPath(PlannedFolder folder) => Root + "/" + CleanPath(folder.path);

    private static readonly string[] KindSuffixes = { "", " (décor)", " (objets)", " (personnages)", " (effets)", " (interface)" };

    private static ToonImportRules.Rule RuleFor(string path, FolderKind kind)
    {
        string label = Path.GetFileName(path) + KindSuffixes[(int)kind];
        switch (kind)
        {
            case FolderKind.Decor: return new ToonImportRules.Rule { label = label, folder = path, maxTextureSize = 2048, meshLods = true };
            case FolderKind.Objects: return new ToonImportRules.Rule { label = label, folder = path, maxTextureSize = 1024, meshLods = true };
            case FolderKind.Characters: return new ToonImportRules.Rule { label = label, folder = path, maxTextureSize = 2048, outlineNormals = true };
            case FolderKind.Effects: return new ToonImportRules.Rule { label = label, folder = path, maxTextureSize = 512 };
            case FolderKind.Interface: return new ToonImportRules.Rule { label = label, folder = path, maxTextureSize = 2048, sprites = true };
            default: return null;
        }
    }

    private static bool SamePath(string a, string b) => string.Equals(a?.TrimEnd('/'), b?.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

    // Le lien avec un dossier deja cree ne vaut que dans le dossier du jeu actuel : changer de dossier du jeu
    // cree les dossiers dans le nouveau, sans jamais deplacer ni supprimer ceux de l'ancien
    private static bool Linked(PlannedFolder folder) =>
        folder.applied && folder.appliedPath != null && folder.appliedPath.StartsWith(Root + "/", StringComparison.OrdinalIgnoreCase);

    // A jour : le dossier existe, pas de renommage ni de changement de regle en attente, et sa regle est la
    private static bool IsApplied(PlannedFolder folder)
    {
        string path = FullPath(folder);
        if (!AssetDatabase.IsValidFolder(path)) return false;
        // Comparaison exacte : changer seulement les majuscules ("objets" -> "Objets") est aussi un renommage
        if (Linked(folder) && (!string.Equals(folder.appliedPath, path, StringComparison.Ordinal) || folder.appliedKind != folder.kind)) return false;
        return folder.kind == FolderKind.None || ToonImportRules.HasRule(path);
    }

    private static bool FoldersDone() => ValidPlan().All(IsApplied) && PendingRemovals().Count == 0;

    // Deplace un dossier (son contenu et les liens vers ses fichiers suivent). Changer seulement les majuscules
    // passe par un nom temporaire (Windows ne distingue pas "objets" et "Objets"). Renvoie l'erreur, null si tout va bien.
    private static string MoveFolder(string from, string to)
    {
        EnsureFolder(Path.GetDirectoryName(to).Replace('\\', '/'));
        if (SamePath(from, to))
        {
            string temp = to + "_renommage";
            string first = AssetDatabase.MoveAsset(from, temp);
            if (!string.IsNullOrEmpty(first)) return first;
            string second = AssetDatabase.MoveAsset(temp, to);
            return string.IsNullOrEmpty(second) ? null : second;
        }
        string error = AssetDatabase.MoveAsset(from, to);
        return string.IsNullOrEmpty(error) ? null : error;
    }

    // Apres un deplacement : les regles, les liens de la liste et les dossiers a supprimer qui etaient dedans suivent
    // (sous-dossiers compris : renommer "Art" garde les regles de "Art/Decor")
    private static void RewritePaths(string from, string to, FolderKind kind)
    {
        string Rewrite(string p)
        {
            if (p == null) return null;
            string trimmed = p.TrimEnd('/');
            if (SamePath(trimmed, from)) return to;
            return trimmed.StartsWith(from + "/", StringComparison.OrdinalIgnoreCase) ? to + trimmed.Substring(from.Length) : p;
        }
        foreach (var rule in ToonImportRules.Rules)
        {
            // Nom donne par l'outil : il suit le nouveau nom ; un nom ecrit a la main est garde
            if (SamePath(rule.folder, from) && rule.label == Path.GetFileName(from) + KindSuffixes[(int)kind])
                rule.label = Path.GetFileName(to) + KindSuffixes[(int)kind];
            rule.folder = Rewrite(rule.folder);
        }
        foreach (var entry in FolderPlan) entry.appliedPath = Rewrite(entry.appliedPath);
        Data.removed = Data.removed.Select(Rewrite).ToList();
    }

    private static void ApplyFolders()
    {
        var notes = new List<string>();
        foreach (var folder in ValidPlan())
        {
            string path = FullPath(folder);
            // Renomme : le dossier deja cree est deplace avec son contenu et sa regle
            if (Linked(folder) && !string.Equals(folder.appliedPath, path, StringComparison.Ordinal) && AssetDatabase.IsValidFolder(folder.appliedPath))
            {
                string from = folder.appliedPath;
                if (!SamePath(from, path) && AssetDatabase.IsValidFolder(path))
                    notes.Add("« " + path + " » existe déjà : « " + from + " » n'a pas été renommé.");
                else
                {
                    string error = MoveFolder(from, path);
                    if (error != null) notes.Add("« " + from + " » n'a pas pu être renommé (" + error + ").");
                    else
                    {
                        RewritePaths(from, path, folder.appliedKind);
                        DeleteEmptyParents(from);
                    }
                }
            }
            EnsureFolder(path);
            // Autre regle choisie : l'ancienne est remplacee
            if (Linked(folder) && folder.appliedKind != folder.kind)
                ToonImportRules.Rules.RemoveAll(r => SamePath(r.folder, path));
            var rule = RuleFor(path, folder.kind);
            if (rule != null) ToonImportRules.AddRule(rule);
            folder.applied = true;
            folder.appliedPath = path;
            folder.appliedKind = folder.kind;
        }

        // Dossiers retires de la liste : supprimes s'ils sont vides, gardes (et signales) s'ils contiennent des fichiers
        var kept = new List<string>();
        foreach (string path in PendingRemovals())
        {
            if (!IsEmptyFolder(path)) { kept.Add(path); continue; }
            AssetDatabase.DeleteAsset(path);
            ToonImportRules.Rules.RemoveAll(r => SamePath(r.folder, path));
            DeleteEmptyParents(path);
        }
        Data.removed.Clear();
        if (kept.Count > 0)
            notes.Add("Gardé" + (kept.Count > 1 ? "s" : "") + " car " + (kept.Count > 1 ? "ils contiennent" : "il contient") +
                " des fichiers (à supprimer à la main si besoin) : " + string.Join(", ", kept));
        lastApplyMessage = notes.Count == 0 ? null : string.Join("\n", notes);
        foreach (string note in notes) Debug.LogWarning("Préparer le projet : " + note);
        ToonImportRules.Save();
        SavePlan();
    }

    // Changement de nom ou de regle dans la liste (applique au prochain "Appliquer")
    public static void Edit(PlannedFolder folder, string path, FolderKind kind)
    {
        if (path == folder.path && kind == folder.kind) return;
        // Dossier deja la (cree a la main, ou par une version precedente de l'outil) : au premier changement,
        // on retient son nom et sa regle actuels pour le renommer au lieu d'en creer un autre
        if (!Linked(folder) && CleanPath(folder.path) != null && AssetDatabase.IsValidFolder(FullPath(folder)))
        {
            folder.applied = true;
            folder.appliedPath = FullPath(folder);
            folder.appliedKind = folder.kind;
        }
        folder.path = path;
        folder.kind = kind;
    }

    private static void DrawFolderPlan(Step step)
    {
        EditorGUILayout.LabelField("Dossiers dans « " + Root + " » : renomme, ajoute ou retire, puis « Appliquer ». " +
            "« Art/Decor » crée Decor dans Art. Un dossier déjà créé est renommé avec son contenu. La règle d'import se choisit à droite.",
            EditorStyles.wordWrappedMiniLabel);
        PlannedFolder remove = null;
        var seen = new HashSet<string>();
        var allPaths = ValidPlan().Select(f => CleanPath(f.path).ToLowerInvariant()).ToList();
        EditorGUI.BeginChangeCheck();
        foreach (var folder in FolderPlan)
        {
            string clean = CleanPath(folder.path);
            bool valid = clean != null;
            bool duplicate = valid && !seen.Add(clean.ToLowerInvariant());
            EditorGUILayout.BeginHorizontal();
            // Toujours un libelle a cet endroit (meme vide) : la mise en page ne bouge pas pendant la frappe
            GUILayout.Label(valid && !duplicate && IsApplied(folder) ? "✔" : " ", GUILayout.Width(14));
            string newPath = EditorGUILayout.TextField(folder.path);
            var newKind = (FolderKind)EditorGUILayout.Popup((int)folder.kind, KindLabels, GUILayout.Width(170));
            Edit(folder, newPath, newKind);
            if (GUILayout.Button(new GUIContent("✕", "Retirer de la liste. Un dossier déjà créé est supprimé à « Appliquer » s'il est vide (gardé s'il contient des fichiers)."), EditorStyles.miniButton, GUILayout.Width(22)))
                remove = folder;
            EditorGUILayout.EndHorizontal();
            if (!valid)
                EditorGUILayout.LabelField("    Nom impossible pour un dossier (vide, caractères comme * ? \" < > |, ou nom réservé comme CON) : ignoré.", EditorStyles.miniLabel);
            else if (duplicate)
                EditorGUILayout.LabelField("    Déjà dans la liste au-dessus : ignoré.", EditorStyles.miniLabel);
            else if (allPaths.Any(p => p.StartsWith(clean.ToLowerInvariant() + "/")))
                EditorGUILayout.LabelField("    Contient d'autres dossiers de la liste : en le renommant, renomme-les aussi.", EditorStyles.miniLabel);
        }
        EditorGUILayout.BeginHorizontal();
        bool add = GUILayout.Button("Ajouter un dossier", EditorStyles.miniButton);
        bool reset = GUILayout.Button(new GUIContent("Réinitialiser", "Remet la liste de départ. À « Appliquer », les dossiers renommés reprennent leur nom de départ " +
            "et ceux qui avaient été ajoutés sont supprimés s'ils sont vides."), EditorStyles.miniButton);
        bool apply;
        using (new EditorGUI.DisabledScope(step.done))
            apply = GUILayout.Button(new GUIContent("Appliquer", "Crée les nouveaux dossiers, renomme ceux qui ont changé de nom, supprime ceux retirés de la liste s'ils sont vides, et met les règles à jour"), EditorStyles.miniButton);
        EditorGUILayout.EndHorizontal();
        if (lastApplyMessage != null) EditorGUILayout.HelpBox(lastApplyMessage, MessageType.Info);
        bool edited = EditorGUI.EndChangeCheck();

        if (remove != null) Remove(remove);
        if (add) FolderPlan.Add(new PlannedFolder { path = "NouveauDossier", kind = FolderKind.None });
        if (reset) ResetPlan();
        else if (edited) SavePlan();
        if (edited)
        {
            lastCheck = 0; // la coche de l'etape suit la liste
            if (!apply) lastApplyMessage = null;
        }
        if (apply) Run(new[] { step }, "Préparer le projet : " + step.title);
        // Lignes ajoutees ou retirees : la mise en page de cette image ne correspond plus, on la recommence
        if (add || reset || remove != null) GUIUtility.ExitGUI();
    }

    private static List<Step> projectSteps, sceneSteps;
    private static double lastCheck;
    private static Vector2 scroll;
    private static bool showRules = true;

    public static void DrawTab(string profileFolder, bool showHelp)
    {
        if (showHelp)
            EditorGUILayout.HelpBox(
                "À faire une fois dans un nouveau projet, puis pour chaque nouvelle scène.\n" +
                "1. « Tout préparer » dans chaque partie (ou une étape à la fois).\n" +
                "2. Range les fichiers dans les dossiers créés : leurs réglages d'import se font tout seuls.\n" +
                "Une coche verte = déjà bon. Rien n'est modifié tant que tu ne cliques pas.",
                MessageType.Info);

        if (projectSteps == null) CreateSteps(profileFolder);
        // Etat recalcule pendant la passe Layout, au plus deux fois par seconde (la fenetre se redessine au moindre mouvement)
        if (Event.current.type == EventType.Layout && EditorApplication.timeSinceStartup - lastCheck > 0.5)
        {
            lastCheck = EditorApplication.timeSinceStartup;
            foreach (var step in projectSteps.Concat(sceneSteps)) step.done = step.isDone();
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("Projet (une seule fois)", EditorStyles.boldLabel);
        // Texte tape garde a part : un nom en cours de saisie (vide, incomplet) ne remplace pas le dossier
        if (rootEdit == null) rootEdit = Root;
        EditorGUI.BeginChangeCheck();
        rootEdit = EditorGUILayout.TextField(new GUIContent("Dossier du jeu", "Les dossiers du projet sont créés dedans"), rootEdit);
        string normalized = NormalizeRoot(rootEdit);
        if (EditorGUI.EndChangeCheck())
        {
            if (normalized != null) Root = normalized;
            lastCheck = 0;
        }
        if (normalized == null)
            EditorGUILayout.LabelField("Nom impossible pour un dossier : les dossiers restent dans « " + Root + " ».", EditorStyles.miniLabel);
        else if (normalized != rootEdit)
            EditorGUILayout.LabelField("Créé dans « " + normalized + " ».", EditorStyles.miniLabel);
        DrawSteps(projectSteps, "Tout préparer dans le projet", "Préparer le projet");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Scène ouverte : " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, EditorStyles.boldLabel);
        DrawSteps(sceneSteps, "Tout préparer dans la scène", "Préparer la scène");
        EditorGUILayout.LabelField("Ensuite : l'ambiance de la scène dans l'onglet « 3 Atmosphère ».", EditorStyles.miniLabel);

        EditorGUILayout.Space();
        showRules = EditorGUILayout.Foldout(showRules, "Règles d'import par dossier", true, EditorStyles.foldoutHeader);
        if (showRules) ToonImportRules.DrawRules();
        EditorGUILayout.EndScrollView();
    }

    private static void DrawSteps(List<Step> steps, string allLabel, string undoName)
    {
        foreach (var step in steps)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.BeginHorizontal();
                var previous = GUI.contentColor;
                GUI.contentColor = step.done ? new Color(0.4f, 0.85f, 0.4f) : previous;
                EditorGUILayout.LabelField((step.done ? "✔  " : "○  ") + step.title + (step.optional ? " (au choix)" : ""), EditorStyles.boldLabel);
                GUI.contentColor = previous;
                // Etape avec ses propres reglages : son bouton "Appliquer" est sous la liste (la mise en page au-dessus
                // des champs ne doit pas changer quand l'etape se coche ou se decoche pendant la frappe)
                if (step.drawExtra == null && !step.done && step.apply != null && GUILayout.Button("Appliquer", GUILayout.Width(75)))
                    Run(new[] { step }, undoName + " : " + step.title);
                EditorGUILayout.EndHorizontal();
                if (!step.done || step.drawExtra != null) EditorGUILayout.LabelField(step.explanation, EditorStyles.wordWrappedMiniLabel);
                step.drawExtra?.Invoke(step);
            }
        }
        var todo = steps.Where(s => !s.done && !s.optional && s.apply != null).ToList();
        using (new EditorGUI.DisabledScope(todo.Count == 0))
            if (GUILayout.Button(todo.Count == 0 ? "Tout est prêt" : allLabel + " (" + todo.Count + ")", GUILayout.Height(28)))
                Run(todo, undoName);
    }

    private static void Run(IEnumerable<Step> steps, string undoName)
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName(undoName);
        foreach (var step in steps) step.apply();
        Undo.CollapseUndoOperations(Undo.GetCurrentGroup());
        AssetDatabase.SaveAssets();
        SceneView.RepaintAll();
        lastCheck = 0;
        GUIUtility.ExitGUI();
    }

    // Utilisable par script (tests) : applique les etapes manquantes, renvoie leurs titres
    public static List<string> PrepareAll(string profileFolder, bool scene)
    {
        CreateSteps(profileFolder);
        var todo = (scene ? sceneSteps : projectSteps).Where(s => !s.optional && s.apply != null && !s.isDone()).ToList();
        foreach (var step in todo) step.apply();
        AssetDatabase.SaveAssets();
        return todo.Select(s => s.title).ToList();
    }

    public static IEnumerable<string> Report(string profileFolder)
    {
        CreateSteps(profileFolder);
        return projectSteps.Concat(sceneSteps).Select(s => (s.isDone() ? "OK   " : "A FAIRE ") + s.title);
    }

    // =====================================================================
    // Etapes
    // =====================================================================

    private static void CreateSteps(string profileFolder)
    {
        projectSteps = new List<Step>
        {
            new Step
            {
                title = "Rendu URP",
                explanation = "Le projet n'utilise pas URP : crée-le avec le modèle « Universal 3D » dans Unity Hub (les shaders de l'outil sont faits pour URP).",
                isDone = () => GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset,
            },
            new Step
            {
                title = "Couleurs en espace linéaire",
                explanation = "Lumières, bloom et dégradés justes (l'espace « Gamma » délave les ombres). Réimporte les textures : quelques minutes sur un gros projet.",
                isDone = () => PlayerSettings.colorSpace == ColorSpace.Linear,
                apply = () => PlayerSettings.colorSpace = ColorSpace.Linear,
            },
            new Step
            {
                title = "Profondeur et HDR dans les réglages URP",
                explanation = "Profondeur : nécessaire au liseré « Depth », au contour et à l'atmosphère. HDR : nécessaire au bloom des émissifs.",
                isDone = () => PipelineAssets().All(a => a.supportsCameraDepthTexture && a.supportsHDR),
                apply = () =>
                {
                    foreach (var asset in PipelineAssets())
                    {
                        Undo.RecordObject(asset, "Profondeur et HDR");
                        asset.supportsCameraDepthTexture = true;
                        asset.supportsHDR = true;
                        EditorUtility.SetDirty(asset);
                    }
                },
            },
            new Step
            {
                title = "Effet d'atmosphère installé",
                explanation = "Ajoute l'effet d'atmosphère (voile coloré, brume, teinte de nuit) au rendu URP du projet.",
                isDone = ToonAtmosphereTools.IsInstalled,
                apply = ToonAtmosphereTools.Install,
            },
            new Step
            {
                title = "Dossiers du projet et règles d'import",
                explanation = "Chaque dossier peut avoir une règle d'import : taille des textures, LOD du décor, normales lissées des personnages, " +
                    "sprites de l'interface (détail plus bas, dans « Règles d'import par dossier »).",
                isDone = FoldersDone,
                apply = ApplyFolders,
                drawExtra = DrawFolderPlan,
            },
            new Step
            {
                title = "Fichier .gitignore",
                explanation = "Si vous partagez le projet avec Git : évite d'envoyer les dossiers que Unity recrée tout seul (Library, Temp, Logs...), lourds et sources de conflits.",
                optional = true,
                isDone = () => File.Exists(".gitignore"),
                apply = () => File.WriteAllText(".gitignore", GitIgnore),
            },
        };

        sceneSteps = new List<Step>
        {
            new Step
            {
                title = "Post-process toon",
                explanation = "Volume global avec le rendu de l'outil : tons « ACES », bloom sur les émissifs, contraste et couleurs un peu relevés. " +
                    "Un seul réglage partagé par toutes les scènes (" + profileFolder + "/PostProcess_Toon.asset).",
                isDone = HasToonPostProcess,
                apply = () => AddPostProcess(profileFolder),
            },
            new Step
            {
                title = "Caméra : post-process et anti-aliasing",
                explanation = "Sans post-process, la caméra n'affiche ni bloom ni atmosphère ; sans anti-aliasing, les bords et les contours crénelent.",
                isDone = () => BaseCameras().All(c => c.TryGetComponent<UniversalAdditionalCameraData>(out var d)
                    && d.renderPostProcessing && d.antialiasing != AntialiasingMode.None),
                apply = () =>
                {
                    foreach (var camera in BaseCameras())
                    {
                        // Camera sans reglages URP (creee par script...) : ses valeurs par defaut sont sans post-process
                        if (!camera.TryGetComponent<UniversalAdditionalCameraData>(out var data))
                            data = Undo.AddComponent<UniversalAdditionalCameraData>(camera.gameObject);
                        Undo.RecordObject(data, "Caméra");
                        data.renderPostProcessing = true;
                        if (data.antialiasing == AntialiasingMode.None)
                        {
                            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                            data.antialiasingQuality = AntialiasingQuality.High;
                        }
                        EditorUtility.SetDirty(data);
                    }
                },
            },
            new Step
            {
                title = "Soleil avec ombres douces",
                explanation = "La lumière principale de la scène (soleil, ou lumière de la pièce) projette des ombres : sans elles, les objets « flottent ».",
                isDone = () => Sun() != null && Sun().shadows != LightShadows.None,
                apply = () =>
                {
                    var sun = Sun();
                    if (sun == null)
                    {
                        var go = new GameObject("Soleil");
                        Undo.RegisterCreatedObjectUndo(go, "Soleil");
                        go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                        sun = go.AddComponent<Light>();
                        sun.type = LightType.Directional;
                        RenderSettings.sun = sun;
                    }
                    Undo.RecordObject(sun, "Soleil");
                    sun.shadows = LightShadows.Soft;
                    EditorUtility.SetDirty(sun);
                },
            },
        };
    }

    private static List<UniversalRenderPipelineAsset> PipelineAssets()
    {
        var assets = new List<UniversalRenderPipelineAsset>();
        if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset main) assets.Add(main);
        for (int i = 0; i < QualitySettings.count; i++)
            if (QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset q && !assets.Contains(q)) assets.Add(q);
        return assets;
    }

    // Plusieurs scenes ouvertes : seule la scene active compte (c'est la que les objets sont crees)
    private static bool InActiveScene(Component c) => c.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene();

    // Cameras du jeu dans la scene. Les cameras superposees (interface...) suivent leur camera de base.
    private static List<Camera> BaseCameras() =>
        Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(c => c.cameraType == CameraType.Game && InActiveScene(c)
                && !(c.TryGetComponent<UniversalAdditionalCameraData>(out var d) && d.renderType == CameraRenderType.Overlay)).ToList();

    internal static Light Sun() =>
        RenderSettings.sun != null && InActiveScene(RenderSettings.sun) ? RenderSettings.sun
            : Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional && InActiveScene(l));

    private static bool HasToonPostProcess() =>
        Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).Any(v => v.isGlobal && InActiveScene(v) && v.sharedProfile != null
            && v.sharedProfile.TryGet(out Tonemapping t) && t.active && t.mode.overrideState && t.mode.value != TonemappingMode.None);

    private static void AddPostProcess(string profileFolder)
    {
        string path = profileFolder + "/PostProcess_Toon.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            EnsureFolder(profileFolder);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            // Le rendu regle sur la scene de test : ACES, bloom reserve aux emissifs (seuil au-dessus du blanc),
            // un peu plus de contraste et de couleur pour compenser le tassement des tons ACES
            var tonemapping = Add<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.ACES);
            var bloom = Add<Bloom>(profile);
            bloom.threshold.Override(2.1f);
            bloom.intensity.Override(0.7f);
            bloom.scatter.Override(0.5f);
            var color = Add<ColorAdjustments>(profile);
            color.postExposure.Override(0.3f);
            color.contrast.Override(6f);
            color.saturation.Override(12f);
            AssetDatabase.SaveAssets();
        }
        var go = new GameObject(PostProcessName);
        Undo.RegisterCreatedObjectUndo(go, "Post-process toon");
        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 0; // l'atmosphere (priorite 10) et ses zones passent par-dessus
        volume.sharedProfile = profile;
        Selection.activeGameObject = go;
    }

    private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
    {
        var component = profile.Add<T>(false);
        component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }

    private static void EnsureFolder(string path)
    {
        path = path.TrimEnd('/');
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // Modele GitHub pour Unity, raccourci
    private const string GitIgnore =
        "# Recrees par Unity : ne pas partager\n" +
        "/[Ll]ibrary/\n/[Tt]emp/\n/[Oo]bj/\n/[Bb]uild/\n/[Bb]uilds/\n/[Ll]ogs/\n/[Uu]ser[Ss]ettings/\n/[Mm]emoryCaptures/\n/[Rr]ecordings/\n\n" +
        "# Fichiers des editeurs de code\n" +
        ".vs/\n.vscode/\n.idea/\n*.csproj\n*.sln\n*.suo\n*.user\n*.pidb\n*.pdb\n*.mdb\n*.opendb\n*.VC.db\n\n" +
        "# Builds et paquets\n" +
        "*.apk\n*.aab\n*.unitypackage\ncrashlytics-build.properties\n\n" +
        "# Systeme\n.DS_Store\nThumbs.db\n";
}
