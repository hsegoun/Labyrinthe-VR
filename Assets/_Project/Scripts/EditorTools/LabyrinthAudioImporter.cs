#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

// ============================================================================
// LABYRINTHE D'ÉCHO - Import des sons (menu Labyrinthe > 0b. Importer les sons)
//
// Copie les sons de %USERPROFILE%\Downloads\sound vers Assets/_Project/ThirdParty/Audio/
// <Ambiance|Portes|Pas|Cris>/ avec des noms sans espaces ni accents. Aucune conversion :
// un fichier de plus de 50 Mo n'entre jamais dans Assets/ (avertissement, à convertir à la main).
// Les réglages d'import (Streaming / ADPCM / mono...) sont posés par ThirdPartyImportRules.
// Crée aussi le mixer Assets/_Project/Audio/LabyrinthMixer.mixer (groupes Ambiance, SFX, Pas).
// ============================================================================
public static class LabyrinthAudioImporter
{
    public const string AUDIO_DIR = "Assets/_Project/ThirdParty/Audio";
    public const string MIXER_PATH = "Assets/_Project/Audio/LabyrinthMixer.mixer";
    private const long MAX_BYTES = 50L * 1024 * 1024;

    // source (relative au dossier sound) -> dossier / nom (l'extension d'origine est conservée)
    private static readonly string[,] Files =
    {
        { "bruit-de-fond/bruit de fond a jouer en boucle dans tous le jeu", "Ambiance/ambiance_globale" },
        { "bruit-de-fond/ambiance_globale", "Ambiance/ambiance_globale" }, // version convertie (Audacity) si elle existe
        { "bruit-de-fond/salle-1", "Ambiance/amb_salle1" },
        { "bruit-de-fond/salle-2", "Ambiance/amb_salle2" },
        { "bruit-de-fond/salle-3", "Ambiance/amb_salle3" },
        { "bruit-de-fond/salle-4", "Ambiance/amb_salle4" },
        { "bruit-de-fond/salle-5", "Ambiance/amb_salle5" },
        { "door/door-bang", "Portes/porte_claquement" },
        { "door/door-open-medium-distance", "Portes/porte_ouverture_lointaine" },
        { "door/door-open-mediun", "Portes/porte_ouverture_medium" },
        { "door/door-open-medium", "Portes/porte_ouverture_medium" },
        { "door/door-with-reverb", "Portes/porte_reverb" },
        { "door/super_creaky_door", "Portes/porte_grincante" },
        { "steps/concrete_step", "Pas/pas_beton" },
        { "steps/footstep_tile", "Pas/pas_carrelage" },
        { "steps/normal steps", "Pas/pas_normal" },
        { "steps/steps-dirt", "Pas/pas_terre" },
        { "steps/wood-creak-steps", "Pas/pas_bois" },
        { "random-scream/scream-1", "Cris/cri_1" },
        { "random-scream/scream-woman", "Cris/cri_femme" },
        { "random-scream/whisper", "Cris/murmure" },
    };

    private static readonly string[] Extensions = { ".ogg", ".wav", ".mp3" }; // .ogg d'abord : la version convertie gagne

    public static string SourceDir
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "sound"); }
    }

    [MenuItem("Labyrinthe/0b. Importer les sons", false, 1)]
    public static void ImportMenu() { Import(); }

    public static string Import()
    {
        StringBuilder log = new StringBuilder("[Audio] Import des sons :\n");
        if (!Directory.Exists(SourceDir))
        {
            Debug.LogWarning($"[Audio] Dossier introuvable : {SourceDir}. Sons déjà importés conservés.");
            EnsureMixer(log);
            return log.ToString();
        }

        string projectRoot = Path.GetDirectoryName(Application.dataPath);
        for (int i = 0; i < Files.GetLength(0); i++)
        {
            string src = Extensions.Select(e => Path.Combine(SourceDir, Files[i, 0] + e)).FirstOrDefault(File.Exists);
            if (src == null) continue;
            long size = new FileInfo(src).Length;
            string dest = Path.Combine(projectRoot, AUDIO_DIR, Files[i, 1] + Path.GetExtension(src).ToLowerInvariant());
            string rel = AUDIO_DIR + "/" + Files[i, 1] + Path.GetExtension(src).ToLowerInvariant();
            if (size > MAX_BYTES)
            {
                log.AppendLine($"  IGNORÉ (> 50 Mo, {size / 1048576f:F0} Mo) : {Files[i, 0]}{Path.GetExtension(src)} -> à convertir en .ogg mono (voir CREDITS.md)");
                continue;
            }
            // Un seul fichier par son : une autre extension déjà importée (ex. .wav remplacé par .ogg) est retirée
            foreach (string e in Extensions)
            {
                string other = AUDIO_DIR + "/" + Files[i, 1] + e;
                if (other != rel && File.Exists(Path.Combine(projectRoot, other))) AssetDatabase.DeleteAsset(other);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            if (File.Exists(dest) && new FileInfo(dest).Length == size) { log.AppendLine($"  déjà là : {rel}"); continue; }
            File.Copy(src, dest, true);
            log.AppendLine($"  copié : {rel} ({size / 1048576f:F1} Mo)");
        }
        AssetDatabase.Refresh();
        EnsureMixer(log);
        Debug.Log(log.ToString());
        return log.ToString();
    }

    // ------------------------------------------------------------------------
    // Mixer : Unity n'offre pas d'API publique pour créer un AudioMixer ; on passe par la classe
    // d'éditeur interne (celle du menu Create > Audio Mixer). En cas d'échec : avertissement,
    // les sources sortent alors directement sur la sortie principale.
    // ------------------------------------------------------------------------
    public static void EnsureMixer(StringBuilder log)
    {
        AudioMixer existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MIXER_PATH);
        if (existing != null && existing.FindMatchingGroups("Pas").Length > 0) return;
        try
        {
            if (existing != null) AssetDatabase.DeleteAsset(MIXER_PATH);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Path.GetDirectoryName(Application.dataPath), MIXER_PATH)));
            AssetDatabase.Refresh();

            Type t = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEditor.Audio.AudioMixerController")).FirstOrDefault(x => x != null);
            if (t == null) throw new Exception("AudioMixerController introuvable");
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic;
            object mixer = t.GetMethod("CreateMixerControllerAtPath", F | BindingFlags.Static).Invoke(null, new object[] { MIXER_PATH });
            object master = t.GetProperty("masterGroup", F | BindingFlags.Instance).GetValue(mixer);
            MethodInfo create = t.GetMethod("CreateNewGroup", F | BindingFlags.Instance);
            MethodInfo addChild = t.GetMethod("AddChildToParent", F | BindingFlags.Instance);
            foreach (string name in new[] { "Ambiance", "SFX", "Pas" })
            {
                object g = create.Invoke(mixer, new object[] { name, false });
                addChild.Invoke(mixer, new[] { g, master });
            }
            EditorUtility.SetDirty((UnityEngine.Object)mixer);
            AssetDatabase.SaveAssets();
            log.AppendLine($"  mixer créé : {MIXER_PATH} (Ambiance, SFX, Pas)");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Audio] Création du mixer impossible ({e.GetBaseException().Message}) : les sons sortiront sans mixer.");
        }
    }
}
#endif
