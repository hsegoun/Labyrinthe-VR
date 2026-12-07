using UnityEngine;

// ============================================================================
// LABYRINTHE D'ÉCHO - Fond sonore global (boucle 2D jouée dans tout le niveau)
//
// Volume 0,25 dans les couloirs, 0,12 dans les salles (l'ambiance de la salle prend le relais),
// avec un fondu. Active la réverbération « Hallway » des couloirs hors des salles.
// ============================================================================
[RequireComponent(typeof(AudioSource))]
public class GlobalAmbience : MonoBehaviour
{
    [Range(0f, 1f)] public float corridorVolume = 0.25f;
    [Range(0f, 1f)] public float roomVolume = 0.12f;
    public float fadeSeconds = 1.75f;
    public AudioReverbZone corridorReverb;
    [Tooltip("Salle où le fond global se tait (0 = aucune) : utilisé quand le fond global est remplacé par la boucle de cette salle.")]
    public int silentRoom = 0;

    private LabyrinthAudioMap _map;
    private AudioSource _source;

    private void Awake()
    {
        _map = GetComponentInParent<LabyrinthAudioMap>();
        _source = GetComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.loop = true;
        _source.volume = 0f;
    }

    private void Start()
    {
        if (_source.clip == null) { Debug.LogWarning("[Audio] Aucun fond sonore global."); return; }
        _source.time = Random.Range(0f, _source.clip.length * 0.5f);
        _source.Play();
    }

    private void Update()
    {
        bool inRoom = _map != null && _map.CurrentRoom > 0;
        float target = !inRoom ? corridorVolume : _map.CurrentRoom == silentRoom ? 0f : roomVolume;
        _source.volume = Mathf.MoveTowards(_source.volume, target, corridorVolume * Time.deltaTime / Mathf.Max(0.1f, fadeSeconds));

        bool hallway = _map != null && LabyrinthAudioMap.IsCorridor(_map.Current);
        if (corridorReverb != null && corridorReverb.enabled != hallway) corridorReverb.enabled = hallway;
    }
}
