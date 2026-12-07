using UnityEngine;

// ============================================================================
// LABYRINTHE D'ÉCHO - Son d'une porte, d'une grille ou d'un objet interactif
//
// Se branche sur les événements existants de LabyrinthInteractable (onActivated / onDeactivated)
// sans modifier ce script : abonnement à l'exécution.
//  - Ouverture : « openClip », ou « farClip » si le joueur est à plus de « farDistance ».
//  - Fermeture (grille D3 quand la plaque se libère) : même son, plus grave et plus faible.
//  - Porte verrouillée : si le joueur arrive tout contre la porte encore fermée, un court coup
//    grave (« lockedClip ») à faible volume, au plus une fois toutes les 6 s.
// Source 3D de priorité basse, désactivée quand le joueur est loin.
// ============================================================================
[RequireComponent(typeof(AudioSource))]
public class DoorAudio : MonoBehaviour
{
    public LabyrinthInteractable target;
    public AudioClip openClip;
    [Range(0f, 1f)] public float openVolume = 0.9f;
    public float openPitch = 1f;
    [Tooltip("0 = fichier entier ; sinon durée max de l'extrait (s).")]
    public float maxDuration = 0f;
    public bool playOnClose = true;

    [Header("Ouverture lointaine")]
    public AudioClip farClip;
    public float farDistance = 10f;

    [Header("Porte verrouillée")]
    public AudioClip lockedClip;
    [Range(0f, 1f)] public float lockedVolume = 0.3f;
    public float lockedDistance = 0.95f;

    [Header("Performance")]
    public float activeDistance = 25f;

    private AudioSource _source;
    private LabyrinthAudioMap _map;
    private float _nextCheck, _nextBump;
    private bool _bumpArmed = true;

    private void Awake()
    {
        _source = GetComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.loop = false;
        _map = FindAnyObjectByType<LabyrinthAudioMap>();
    }

    private void OnEnable()
    {
        if (target == null) return;
        target.onActivated.AddListener(OnOpened);
        target.onDeactivated.AddListener(OnClosed);
    }

    private void OnDisable()
    {
        if (target == null) return;
        target.onActivated.RemoveListener(OnOpened);
        target.onDeactivated.RemoveListener(OnClosed);
    }

    private Transform Head { get { return _map != null ? _map.Head : null; } }

    private float HeadDistance()
    {
        Transform h = Head;
        if (h == null) return 0f;
        Vector3 d = h.position - transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    private void OnOpened()
    {
        bool far = farClip != null && HeadDistance() > farDistance;
        Play(far ? farClip : openClip, openVolume, openPitch * Random.Range(0.96f, 1.04f), far ? 0f : maxDuration, 0f);
    }

    private void OnClosed()
    {
        if (playOnClose) Play(openClip, openVolume * 0.6f, openPitch * 0.85f, maxDuration, 0f);
    }

    private void Play(AudioClip clip, float volume, float pitch, float duration, float start)
    {
        if (clip == null) return;
        _source.enabled = true;
        _source.Stop();
        _source.clip = clip;
        _source.volume = volume;
        _source.pitch = pitch;
        _source.time = Mathf.Clamp(start, 0f, Mathf.Max(0f, clip.length - 0.05f));
        _source.Play();
        if (duration > 0f) _source.SetScheduledEndTime(AudioSettings.dspTime + duration / Mathf.Max(0.1f, pitch));
    }

    private void Update()
    {
        if (Time.unscaledTime < _nextCheck) return;
        _nextCheck = Time.unscaledTime + 0.15f;
        if (Head == null) return;

        float dist = HeadDistance();
        bool near = dist < activeDistance;
        if (_source.enabled != near && !_source.isPlaying) _source.enabled = near;

        if (lockedClip == null || target == null || target.isActivated || Time.timeScale <= 0f) return;
        if (dist > lockedDistance * 1.8f) _bumpArmed = true;
        if (_bumpArmed && dist < lockedDistance && Time.time >= _nextBump)
        {
            _bumpArmed = false;
            _nextBump = Time.time + 6f;
            float start = LabyrinthAudioMap.Segments(lockedClip, 0.45f)[0].x;
            Play(lockedClip, lockedVolume, 0.7f, 0.45f, start);
        }
    }
}
