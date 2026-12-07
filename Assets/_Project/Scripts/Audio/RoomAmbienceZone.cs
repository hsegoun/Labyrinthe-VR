using UnityEngine;

// ============================================================================
// LABYRINTHE D'ÉCHO - Ambiance d'une salle (une zone par salle, créée par le générateur)
//
// La zone suit les bornes de la salle sur la carte (LabyrinthAudioMap) : simple test de case,
// sans collider. Quand le joueur entre, la boucle de la salle monte en fondu (1,75 s) ;
// quand il sort, elle redescend puis se met en pause : une seule ambiance de salle joue à la fois.
// La réverbération de la salle (AudioReverbZone) n'est active que lorsque le joueur est dedans.
// ============================================================================
[RequireComponent(typeof(AudioSource))]
public class RoomAmbienceZone : MonoBehaviour
{
    [Range(1, 5)] public int room = 1;
    [Range(0f, 1f)] public float volume = 0.45f;
    public float fadeSeconds = 1.75f;
    public AudioReverbZone reverb;

    private LabyrinthAudioMap _map;
    private AudioSource _source;
    private bool _started;

    private void Awake()
    {
        _map = GetComponentInParent<LabyrinthAudioMap>();
        _source = GetComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.loop = true;
        _source.volume = 0f;
        if (reverb != null) reverb.enabled = false;
    }

    private void Update()
    {
        if (_map == null || _source.clip == null) return;
        bool inside = _map.CurrentRoom == room;
        if (reverb != null && reverb.enabled != inside) reverb.enabled = inside;

        float target = inside ? volume : 0f;
        _source.volume = Mathf.MoveTowards(_source.volume, target, volume * Time.deltaTime / Mathf.Max(0.1f, fadeSeconds));

        if (_source.volume > 0f && !_source.isPlaying)
        {
            if (_started) _source.UnPause();
            else
            {
                _source.time = Random.Range(0f, _source.clip.length * 0.5f); // deux visites ne commencent pas pareil
                _source.Play();
                _started = true;
            }
        }
        else if (_source.volume <= 0f && _source.isPlaying && !inside)
        {
            _source.Pause(); // garde peu de voix actives
        }
    }
}
