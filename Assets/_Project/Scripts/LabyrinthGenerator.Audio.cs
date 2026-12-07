#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

// ============================================================================
// LABYRINTHE D'ÉCHO - Audio du niveau (créé par le générateur sous [Labyrinth_Root])
//
// [Labyrinth_Root]/AudioSystem : carte audio, pas, frayeurs, fond global, ambiance + réverb par salle.
// Sous chaque porte / objet interactif : un enfant « Son » (AudioSource 3D + DoorAudio) branché
// sur les événements de LabyrinthInteractable, sans modifier ce script.
// Menu « Labyrinthe/5. Régénérer l'audio » : refait uniquement l'audio dans la scène ouverte
// (aucun rendu touché : pas besoin de refaire l'éclairage baké).
// Un son introuvable donne un avertissement et un son de remplacement ; jamais d'exception.
// ============================================================================
public static partial class LabyrinthGenerator
{
    private const string AUDIO_ROOT = "AudioSystem";
    private const string SOUND_CHILD = "Son";
    private static readonly HashSet<string> _missingSounds = new HashSet<string>();

    [MenuItem("Labyrinthe/5. Régénérer l'audio (sans toucher au reste)", false, 22)]
    public static void RebuildAudioMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Audio] Arrête le mode Play d'abord."); return; }
        GameObject root = FindRootIncludingInactive();
        if (root == null) { Debug.LogWarning("[Audio] Aucun [Labyrinth_Root] dans la scène : génère d'abord le labyrinthe."); return; }
        BuildAudio(root.transform);
        EditorSceneManager.MarkSceneDirty(root.scene);
    }

    private static void BuildAudio(Transform root)
    {
        _missingSounds.Clear();
        _xOrigin = -(Cols * TILE) * 0.5f + TILE * 0.5f;
        _zOrigin = (Rows * TILE) * 0.5f - TILE * 0.5f;
        _mainPath.Clear();
        foreach (Vector2Int p in ShortestPath(FindCell('I'), FindCell('E'))) _mainPath.Add(p);

        Transform old = root.Find(AUDIO_ROOT);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == SOUND_CHILD && t.GetComponent<DoorAudio>() != null).ToList())
            Undo.DestroyObjectImmediate(t.gameObject);

        AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(LabyrinthAudioImporter.MIXER_PATH);
        if (mixer == null) Debug.LogWarning("[Audio] Mixer introuvable (menu Labyrinthe > 0b) : sons sans mixer.");
        AudioMixerGroup gAmb = MixerGroup(mixer, "Ambiance"), gSfx = MixerGroup(mixer, "SFX"), gPas = MixerGroup(mixer, "Pas");

        GameObject sys = new GameObject(AUDIO_ROOT);
        Undo.RegisterCreatedObjectUndo(sys, "Audio du labyrinthe");
        sys.transform.SetParent(root, false);

        // --- Carte audio ---
        LabyrinthAudioMap map = sys.AddComponent<LabyrinthAudioMap>();
        map.rows = Rows; map.cols = Cols; map.tile = TILE; map.xOrigin = _xOrigin; map.zOrigin = _zOrigin;
        map.cells = AudioCells();

        // --- Pas ---
        AudioClip pasNormal = Sound("pas_normal");
        AudioSource stepSrc = NewSource(sys, null, false, 0f, gPas, 64, 1f);
        stepSrc.reverbZoneMix = 1f;
        FootstepAudio steps = sys.AddComponent<FootstepAudio>();
        steps.surfaces = new[]
        {
            Surf("Couloirs", pasNormal, 0.75f, 1f),
            Surf("Salle 1 - parquet", Sound("pas_bois") ?? pasNormal, 0.8f, 1f),
            Surf("Salle 1 - carrelage", Sound("pas_carrelage") ?? pasNormal, 0.8f, 1f),
            Surf("Béton (salles 2 et 4)", Sound("pas_beton") ?? pasNormal, 0.85f, 1f),
            Surf("Salle 3 - moquette", pasNormal, 0.45f, 0.85f),          // même fichier, plus bas et plus grave
            Surf("Salle 5 - terre", Sound("pas_terre") ?? pasNormal, 0.9f, 1f),
            Surf("Passerelle", Sound("pas_beton") ?? pasNormal, 0.85f, 0.78f), // béton grave : plaque métallique
        };

        // --- Fond global ---
        AudioClip globalClip = Sound("ambiance_globale", false);
        string[] roomClipNames = { "amb_salle1", "amb_salle2", "amb_salle3", "amb_salle4", "amb_salle5" };
        AudioClip[] roomClips = roomClipNames.Select(n => Sound(n)).ToArray();
        if (globalClip == null)
        {
            // Fichier de 118 Mo non importé (> 50 Mo) : boucle de salle la plus longue en attendant (hors salle 1)
            globalClip = roomClips.Skip(1).Where(c => c != null).OrderByDescending(c => c.length).FirstOrDefault()
                         ?? roomClips.FirstOrDefault(c => c != null);
            Debug.LogWarning("[Audio] 'ambiance_globale' introuvable (fichier > 50 Mo à convertir) : fond global remplacé par " +
                             (globalClip != null ? globalClip.name : "rien") + ".");
        }
        GameObject gGo = Child(sys.transform, "Ambiance_Globale", Vector3.zero);
        NewSource(gGo, globalClip, true, 0f, gAmb, 16, 0f);
        GlobalAmbience global = gGo.AddComponent<GlobalAmbience>();
        GameObject hall = Child(sys.transform, "Reverb_Couloirs", Vector3.zero);
        global.corridorReverb = Reverb(hall, AudioReverbPreset.Hallway, 150f, 160f);
        global.silentRoom = System.Array.IndexOf(roomClips, globalClip) + 1; // remplacement : pas deux fois la même boucle

        // --- Ambiance et réverbération de chaque salle ---
        AudioReverbPreset[] presets = { AudioReverbPreset.Livingroom, AudioReverbPreset.ParkingLot, AudioReverbPreset.Room, AudioReverbPreset.Stoneroom, AudioReverbPreset.Cave };
        for (int i = 0; i < Rooms.Length && i < 5; i++)
        {
            Room room = Rooms[i];
            Vector3 center = (CellCenter(room.rMin, room.cMin) + CellCenter(room.rMax, room.cMax)) * 0.5f + Vector3.up * 1.6f;
            GameObject zGo = Child(sys.transform, $"Ambiance_Salle{i + 1}", center);
            AudioClip clip = roomClips[i];
            if (clip == null) Debug.LogWarning($"[Audio] Ambiance de la salle {i + 1} manquante : fond global utilisé à la place.");
            NewSource(zGo, clip ?? globalClip, true, 0f, gAmb, 24, 0f);
            RoomAmbienceZone zone = zGo.AddComponent<RoomAmbienceZone>();
            zone.room = i + 1;
            zone.volume = i == 0 ? 0.4f : 0.5f;
            float half = 0.5f * TILE * Mathf.Sqrt(Mathf.Pow(room.rMax - room.rMin + 1, 2) + Mathf.Pow(room.cMax - room.cMin + 1, 2));
            zone.reverb = Reverb(zGo, presets[i], half, half + 2f);
        }

        // --- Frayeurs ---
        GameObject scareGo = Child(sys.transform, "Frayeurs_Source", Vector3.zero);
        AudioSource scareSrc = NewSource(scareGo, null, false, 1f, gSfx, 200, 0.5f);
        RandomScareAudio scares = sys.AddComponent<RandomScareAudio>();
        scares.source = scareSrc;
        scares.whisper = Sound("murmure");
        scares.doorBang = Sound("porte_claquement");
        scares.screams = new[] { Sound("cri_1"), Sound("cri_femme") }.Where(c => c != null).ToArray();

        // --- Portes, sortie et objets interactifs ---
        AudioClip creaky = Sound("porte_grincante"), metal = Sound("porte_ouverture_medium"), reverbDoor = Sound("porte_reverb");
        AudioClip far = Sound("porte_ouverture_lointaine"), bang = scares.doorBang;
        AudioClip anyDoor = creaky ?? metal ?? reverbDoor ?? far;
        int doors = 0, others = 0;
        foreach (LabyrinthInteractable li in root.GetComponentsInChildren<LabyrinthInteractable>(true))
        {
            string n = li.gameObject.name;
            switch (li.role)
            {
                case InteractableRole.SlidingDoor:
                case InteractableRole.PivotingDoor:
                    AudioClip open = n.StartsWith("Porte_D4") ? reverbDoor : n.StartsWith("Grille_") ? metal : creaky;
                    DoorSound(li, open ?? anyDoor, 0.9f, 1f, 0f, far, bang, gSfx);
                    doors++;
                    break;
                case InteractableRole.ExitGoalZone:
                    DoorSound(li, reverbDoor ?? anyDoor, 1f, 1f, 0f, far, null, gSfx).playOnClose = false;
                    doors++;
                    break;
                // Pas de son dédié : extraits courts des sons existants, autre pitch / volume
                case InteractableRole.KeyReceptacle when n.Contains("Serrure"):
                    DoorSound(li, metal ?? anyDoor, 0.55f, 1.6f, 0.45f, null, null, gSfx).playOnClose = false; others++; break;
                case InteractableRole.KeyReceptacle:   // autel : la lanterne posée
                    DoorSound(li, bang ?? anyDoor, 0.3f, 0.6f, 0.7f, null, null, gSfx).playOnClose = false; others++; break;
                case InteractableRole.LeverSwitch when n.Contains("Cylindre"):
                    DoorSound(li, metal ?? anyDoor, 0.6f, 0.8f, 0.8f, null, null, gSfx).playOnClose = false; others++; break;
                case InteractableRole.LeverSwitch:
                    DoorSound(li, bang ?? anyDoor, 0.35f, 1.3f, 0.4f, null, null, gSfx).playOnClose = false; others++; break;
                case InteractableRole.PressurePlate:
                    DoorSound(li, Sound("pas_beton") ?? pasNormal, 0.8f, 0.6f, 0.4f, null, null, gSfx).playOnClose = true; others++; break;
            }
        }

        Debug.Log($"<color=cyan>[Audio] Audio créé : {doors} portes, {others} objets, 5 ambiances de salle" +
                  (_missingSounds.Count > 0 ? $" ; sons manquants : {string.Join(", ", _missingSounds)}" : " ; aucun son manquant") + ".</color>");
    }

    // Une case = un caractère : voir la légende de LabyrinthAudioMap
    private static string AudioCells()
    {
        StringBuilder sb = new StringBuilder(Rows * Cols);
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                char ch = Map[r][c];
                Room room = RoomAt(r, c);
                if (!IsWalkable(r, c)) sb.Append('#');
                else if (ch == '=') sb.Append('b');
                else if (room != null && room == Rooms[0] && r == 4 && c >= 15 && c <= 17) sb.Append('t'); // carrelage de l'entrée
                else if (room != null) sb.Append((char)('1' + System.Array.IndexOf(Rooms, room)));
                else if (DEAD_END_CHARS.IndexOf(ch) >= 0) sb.Append('x');
                else sb.Append(_mainPath.Contains(new Vector2Int(r, c)) ? 'm' : 's');
            }
        return sb.ToString();
    }

    private static DoorAudio DoorSound(LabyrinthInteractable li, AudioClip open, float volume, float pitch, float maxDuration,
        AudioClip far, AudioClip locked, AudioMixerGroup group)
    {
        Vector3 pos = li.movingPart != null && li.movingPart != li.transform ? li.movingPart.position : li.transform.position + Vector3.up * 1.2f;
        GameObject go = Child(li.transform, SOUND_CHILD, pos);
        AudioSource src = NewSource(go, null, false, 1f, group, 160, volume);
        src.minDistance = 1f;
        src.maxDistance = 18f;
        DoorAudio da = go.AddComponent<DoorAudio>();
        da.target = li;
        da.openClip = open;
        da.openVolume = volume;
        da.openPitch = pitch;
        da.maxDuration = maxDuration;
        da.farClip = far;
        da.lockedClip = locked;
        return da;
    }

    private static FootstepAudio.Surface Surf(string name, AudioClip clip, float volume, float pitch)
    {
        return new FootstepAudio.Surface { name = name, clip = clip, volume = volume, pitch = pitch };
    }

    private static AudioSource NewSource(GameObject go, AudioClip clip, bool loop, float spatial, AudioMixerGroup group, int priority, float volume)
    {
        AudioSource s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = loop;
        s.playOnAwake = false;
        s.spatialBlend = spatial;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.dopplerLevel = 0f;
        s.priority = priority;
        s.volume = volume;
        s.outputAudioMixerGroup = group;
        s.reverbZoneMix = loop ? 0f : 1f; // les ambiances ont déjà leur propre espace
        return s;
    }

    private static AudioReverbZone Reverb(GameObject go, AudioReverbPreset preset, float min, float max)
    {
        AudioReverbZone z = go.AddComponent<AudioReverbZone>();
        z.reverbPreset = preset;
        z.minDistance = min;
        z.maxDistance = max;
        z.enabled = false; // activée par script uniquement quand le joueur est dans la zone
        return z;
    }

    private static GameObject Child(Transform parent, string name, Vector3 worldPos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        return go;
    }

    private static AudioMixerGroup MixerGroup(AudioMixer mixer, string name)
    {
        if (mixer == null) return null;
        AudioMixerGroup[] g = mixer.FindMatchingGroups(name);
        return g.Length > 0 ? g[0] : null;
    }

    private static AudioClip Sound(string name, bool warn = true)
    {
        foreach (string ext in new[] { ".ogg", ".wav", ".mp3" })
            foreach (string sub in new[] { "Ambiance", "Portes", "Pas", "Cris" })
            {
                AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{LabyrinthAudioImporter.AUDIO_DIR}/{sub}/{name}{ext}");
                if (c != null) return c;
            }
        if (_missingSounds.Add(name) && warn) Debug.LogWarning($"[Audio] Son introuvable : {name} (remplacé par un son voisin ou ignoré).");
        return null;
    }
}
#endif
