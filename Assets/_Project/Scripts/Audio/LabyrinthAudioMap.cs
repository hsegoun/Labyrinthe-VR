using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

// ============================================================================
// LABYRINTHE D'ÉCHO - Carte audio (créée par LabyrinthGenerator sous [Labyrinth_Root]/AudioSystem)
//
// Trouve la tête du joueur à l'exécution (caméra du XR Origin si un casque est actif,
// sinon la caméra principale du mode PC) et dit dans quelle case de la carte elle se trouve.
// Les autres scripts audio (pas, ambiances, frayeurs, portes) lisent ces informations ici.
//
// Une case = un caractère de « cells » (rangée par rangée) :
//  '#' mur   'm' couloir principal   's' couloir secondaire   'x' cul-de-sac
//  '1'..'5' salle   't' carrelage de la salle 1   'b' passerelle de la fosse
// ============================================================================
[DefaultExecutionOrder(-50)]
public class LabyrinthAudioMap : MonoBehaviour
{
    [HideInInspector] public int rows, cols;
    [HideInInspector] public float tile = 2.4f, xOrigin, zOrigin;
    [HideInInspector] public string cells = "";

    /// <summary>Tête du joueur (là où se trouve l'AudioListener). Null tant qu'aucune caméra n'est trouvée.</summary>
    public Transform Head { get; private set; }
    /// <summary>Case où se trouve la tête du joueur (voir la légende en haut du fichier).</summary>
    public char Current { get; private set; } = '#';
    /// <summary>Numéro de la salle où se trouve le joueur (1 à 5), 0 hors des salles.</summary>
    public int CurrentRoom { get; private set; }

    private float _nextSearch;

    private void Update()
    {
        if (Head == null || !Head.gameObject.activeInHierarchy)
        {
            if (Time.unscaledTime < _nextSearch) return;
            _nextSearch = Time.unscaledTime + 1f;
            Head = FindHead();
            if (Head == null) return;
        }
        Current = CellAt(Head.position);
        CurrentRoom = RoomOf(Current);
    }

    public char CellAt(Vector3 p)
    {
        if (string.IsNullOrEmpty(cells) || tile <= 0f) return '#';
        int c = Mathf.RoundToInt((p.x - xOrigin) / tile);
        int r = Mathf.RoundToInt((zOrigin - p.z) / tile);
        if (r < 0 || r >= rows || c < 0 || c >= cols) return '#';
        int i = r * cols + c;
        return i < cells.Length ? cells[i] : '#';
    }

    public static int RoomOf(char ch)
    {
        if (ch >= '1' && ch <= '5') return ch - '0';
        if (ch == 't') return 1;
        if (ch == 'b') return 5;
        return 0;
    }

    public static bool IsCorridor(char ch) { return ch == 'm' || ch == 's' || ch == 'x'; }

    // Caméra réellement utilisée : XR Origin si un casque est actif, sinon la caméra principale (mode PC)
    public static Transform FindHead()
    {
        if (XRSettings.isDeviceActive)
        {
            Unity.XR.CoreUtils.XROrigin origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin != null && origin.Camera != null && origin.Camera.isActiveAndEnabled) return origin.Camera.transform;
        }
        Camera main = Camera.main;
        if (main != null && main.isActiveAndEnabled) return main.transform;
        AudioListener listener = FindAnyObjectByType<AudioListener>();
        return listener != null ? listener.transform : null;
    }

    // ------------------------------------------------------------------------
    // Découpe d'un fichier en sons distincts (un fichier de pas contient souvent plusieurs pas) :
    // repère les attaques sur l'enveloppe du signal. x = début (s), y = durée (s).
    // En cas d'échec (clip compressé non lisible...), renvoie le fichier entier.
    // ------------------------------------------------------------------------
    private static readonly Dictionary<AudioClip, List<Vector2>> _segments = new Dictionary<AudioClip, List<Vector2>>();

    public static List<Vector2> Segments(AudioClip clip, float maxLength = 0.6f)
    {
        if (clip == null) return new List<Vector2>();
        if (_segments.TryGetValue(clip, out List<Vector2> cached)) return cached;

        List<Vector2> list = new List<Vector2>();
        try
        {
            if (clip.loadType == AudioClipLoadType.DecompressOnLoad && clip.length < 30f)
            {
                if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
                int ch = Mathf.Max(1, clip.channels);
                float[] data = new float[clip.samples * ch];
                if (clip.loadState == AudioDataLoadState.Loaded && clip.GetData(data, 0))
                {
                    int win = Mathf.Max(1, clip.frequency / 100); // fenêtres de 10 ms
                    int n = clip.samples / win;
                    float[] env = new float[n];
                    float max = 0f;
                    for (int w = 0; w < n; w++)
                    {
                        float peak = 0f;
                        for (int s = w * win * ch, e = (w + 1) * win * ch; s < e; s++) peak = Mathf.Max(peak, Mathf.Abs(data[s]));
                        env[w] = peak;
                        max = Mathf.Max(max, peak);
                    }
                    if (max > 0.001f)
                    {
                        float thr = max * 0.35f;
                        List<int> onsets = new List<int>();
                        for (int w = 0; w < n; w++)
                            if (env[w] >= thr && (w == 0 || env[w - 1] < thr) && (onsets.Count == 0 || w - onsets[onsets.Count - 1] >= 22))
                                onsets.Add(w);
                        for (int i = 0; i < onsets.Count; i++)
                        {
                            float start = Mathf.Max(0, onsets[i] - 2) * 0.01f;
                            float end = i + 1 < onsets.Count ? Mathf.Max(0, onsets[i + 1] - 2) * 0.01f : clip.length;
                            list.Add(new Vector2(start, Mathf.Clamp(end - start, 0.08f, maxLength)));
                        }
                    }
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Audio] Analyse de '{clip.name}' impossible ({e.Message}) : fichier joué en entier.");
            list.Clear();
        }
        if (list.Count == 0) list.Add(new Vector2(0f, Mathf.Min(clip.length, maxLength)));
        _segments[clip] = list;
        return list;
    }
}
