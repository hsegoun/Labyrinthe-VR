using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// LABYRINTHE D'ÉCHO - Bruits de pas selon le sol (VR et mode PC)
//
// Suit la position horizontale de la tête du joueur (LabyrinthAudioMap) et joue un pas
// tous les 0,55 à 0,65 m parcourus. Rien à l'arrêt, en tournant sur place (vitesse trop faible)
// ni pendant une téléportation (saut de plus de 1,5 m en une image).
// Le son dépend de la case : couloir, parquet, carrelage, béton, moquette, terre, passerelle.
// Une seule AudioSource 2D ; chaque pas est un extrait différent du précédent, pitch et volume variés.
// ============================================================================
[RequireComponent(typeof(AudioSource))]
public class FootstepAudio : MonoBehaviour
{
    [System.Serializable]
    public class Surface
    {
        public string name;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.8f;
        public float pitch = 1f;
    }

    // 0 couloir, 1 parquet, 2 carrelage, 3 béton, 4 moquette, 5 terre, 6 passerelle
    public Surface[] surfaces = new Surface[0];
    public float minStride = 0.55f, maxStride = 0.65f;
    [Tooltip("En dessous de cette vitesse (m/s), on considère le joueur immobile.")]
    public float minSpeed = 0.35f;
    public float teleportDistance = 1.5f;

    private LabyrinthAudioMap _map;
    private AudioSource _source;
    private Vector3 _last;
    private bool _hasLast;
    private float _walked, _speed, _stride;
    private Surface _lastSurface;
    private int _lastSegment = -1;

    private void Awake()
    {
        _map = GetComponentInParent<LabyrinthAudioMap>();
        _source = GetComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.loop = false;
        _source.spatialBlend = 0f;
        _stride = Random.Range(minStride, maxStride);
        foreach (Surface s in surfaces)
            if (s != null && s.clip != null) LabyrinthAudioMap.Segments(s.clip); // analyse au chargement, pas au premier pas
    }

    private void Update()
    {
        if (_map == null || _map.Head == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // pause

        Vector3 p = _map.Head.position;
        transform.position = p; // la source suit le joueur (zones de réverbération)
        p.y = 0f;
        if (!_hasLast) { _last = p; _hasLast = true; return; }

        float d = Vector3.Distance(p, _last);
        _last = p;
        if (d > teleportDistance) { _walked = 0f; _speed = 0f; return; } // téléportation, chute, respawn

        _speed = Mathf.Lerp(_speed, d / dt, 1f - Mathf.Exp(-dt * 8f));
        if (_speed < minSpeed) { _walked = 0f; return; } // immobile ou tête qui tourne sur place

        _walked += d;
        if (_walked < _stride) return;
        _walked -= _stride;
        _stride = Random.Range(minStride, maxStride);
        PlayStep(SurfaceAt(_map.Current));
    }

    private Surface SurfaceAt(char ch)
    {
        int i;
        switch (ch)
        {
            case '1': i = 1; break;
            case 't': i = 2; break;
            case '2': case '4': i = 3; break;
            case '3': i = 4; break;
            case '5': i = 5; break;
            case 'b': i = 6; break;
            default: i = 0; break;
        }
        if (i < surfaces.Length && surfaces[i] != null && surfaces[i].clip != null) return surfaces[i];
        return surfaces.Length > 0 && surfaces[0] != null && surfaces[0].clip != null ? surfaces[0] : null;
    }

    private void PlayStep(Surface s)
    {
        if (s == null) return;
        List<Vector2> segs = LabyrinthAudioMap.Segments(s.clip);
        int k = Random.Range(0, segs.Count);
        if (segs.Count > 1 && s == _lastSurface && k == _lastSegment) k = (k + 1 + Random.Range(0, segs.Count - 1)) % segs.Count;
        _lastSurface = s;
        _lastSegment = k;

        float pitch = s.pitch * Random.Range(0.9f, 1.1f);
        _source.Stop();
        _source.clip = s.clip;
        _source.pitch = pitch;
        _source.volume = s.volume * Random.Range(0.8f, 1f);
        _source.time = Mathf.Min(segs[k].x, Mathf.Max(0f, s.clip.length - 0.05f));
        _source.Play();
        _source.SetScheduledEndTime(AudioSettings.dspTime + segs[k].y / Mathf.Max(0.1f, pitch));
    }
}
