using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// LABYRINTHE D'ÉCHO - Frayeurs sonores aléatoires (légères)
//
// Toutes les 45 à 120 s (jamais pendant les 30 premières secondes, jamais dans la salle 1) :
//  - murmure : couloirs secondaires et culs-de-sac, 4 à 8 m derrière ou à côté du joueur ;
//  - porte qui claque au loin : dans les couloirs ;
//  - cri : très rare, lointain (15 à 25 m), très atténué.
// Jamais deux fois le même son de suite. Une seule source 3D, déplacée à chaque frayeur.
// ============================================================================
public class RandomScareAudio : MonoBehaviour
{
    public AudioSource source;
    public AudioClip whisper;
    public AudioClip doorBang;
    public AudioClip[] screams = new AudioClip[0];
    public float minDelay = 45f, maxDelay = 120f, quietStart = 30f;
    [Range(0f, 1f)] public float screamChance = 0.2f;
    [Tooltip("Durée max d'un extrait de murmure (le fichier est long).")]
    public float whisperExtract = 6f;

    private LabyrinthAudioMap _map;
    private float _timer;
    private AudioClip _last;
    private float _fadeOutAt = -1f, _fadeVolume;

    private void Awake()
    {
        _map = GetComponentInParent<LabyrinthAudioMap>();
        _timer = Mathf.Max(quietStart, Random.Range(minDelay, maxDelay));
        if (source != null) { source.playOnAwake = false; source.loop = false; }
    }

    private void Update()
    {
        if (source == null || _map == null || _map.Head == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // pause

        // Fin en fondu d'un extrait de murmure
        if (_fadeOutAt >= 0f && source.isPlaying && Time.time >= _fadeOutAt)
        {
            source.volume = Mathf.MoveTowards(source.volume, 0f, _fadeVolume * dt);
            if (source.volume <= 0f) { source.Stop(); _fadeOutAt = -1f; }
        }

        _timer -= dt;
        if (_timer > 0f) return;
        if (Time.timeSinceLevelLoad < quietStart || _map.CurrentRoom == 1 || source.isPlaying) { _timer = 10f; return; }
        _timer = TryScare() ? Random.Range(minDelay, maxDelay) : 10f;
    }

    private bool TryScare()
    {
        char cell = _map.Current;
        List<AudioClip> pool = new List<AudioClip>();
        if (whisper != null && (cell == 's' || cell == 'x')) pool.Add(whisper);
        if (doorBang != null && LabyrinthAudioMap.IsCorridor(cell)) pool.Add(doorBang);
        if (Random.value < screamChance)
            foreach (AudioClip s in screams) if (s != null) pool.Add(s);
        if (pool.Count > 1) pool.Remove(_last);
        if (pool.Count == 0) return false;

        AudioClip clip = pool[Random.Range(0, pool.Count)];
        _last = clip;
        Transform head = _map.Head;
        Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();

        float dist, vol, minD, maxD, pitch = Random.Range(0.92f, 1.05f), start = 0f;
        Vector3 dir;
        _fadeOutAt = -1f;
        if (clip == whisper)
        {
            dir = Quaternion.Euler(0f, Random.Range(-110f, 110f), 0f) * -fwd; // derrière ou sur le côté
            dist = Random.Range(4f, 8f); vol = 0.55f; minD = 1.5f; maxD = 12f;
            if (clip.length > whisperExtract + 2f)
            {
                start = Random.Range(0f, clip.length - whisperExtract - 1f);
                _fadeOutAt = Time.time + whisperExtract - 1f;
                _fadeVolume = vol;
            }
        }
        else if (clip == doorBang)
        {
            dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * fwd;
            dist = Random.Range(12f, 20f); vol = 0.6f; minD = 2f; maxD = 30f; pitch *= 0.92f;
        }
        else
        {
            dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * fwd;
            dist = Random.Range(15f, 25f); vol = 0.45f; minD = 1.5f; maxD = 35f;
        }

        source.transform.position = head.position + dir * dist;
        source.clip = clip;
        source.volume = vol;
        source.pitch = pitch;
        source.minDistance = minD;
        source.maxDistance = maxD;
        source.time = start;
        source.Play();
        return true;
    }
}
