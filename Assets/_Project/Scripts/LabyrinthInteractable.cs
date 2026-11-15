using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// ============================================================================
// LABYRINTHE D'ÉCHO - Composant runtime des éléments interactifs (v1.0)
// Emplacement : Assets/_Project/Scripts/Runtime/LabyrinthInteractable.cs
// (le nom du fichier DOIT être identique au nom de la classe pour qu'Unity
//  sauvegarde correctement le composant dans la scène et les prefabs)
// ============================================================================
public enum InteractableRole
{
    SlidingDoor,
    PivotingDoor,
    LeverSwitch,
    PressurePlate,
    KeyReceptacle,
    ExitGoalZone,
    SpawnPointZone,
    FlickeringLight,
    KillZone,   // Fosse : renvoie le joueur (ou l'objet tombé) au checkpoint
    RoomVolume  // Volume d'une salle : s'active (une fois) quand le joueur y entre -> objectif "salle traversée"
}

[DisallowMultipleComponent]
public class LabyrinthInteractable : MonoBehaviour
{
    [Header("Configuration du Rôle")]
    public InteractableRole role = InteractableRole.SlidingDoor;
    public string zoneIdentifier = "Zone_1";

    [Header("Cibles et Liaisons")]
    public LabyrinthInteractable linkedTarget;
    public Transform movingPart;
    public Renderer statusIndicatorRenderer;
    public Light associatedLight;
    public AudioSource spatialAudioSource;
    [Tooltip("KillZone : point de réapparition après une chute.")]
    public Transform respawnPoint;

    [Header("Conditions d'activation")]
    [Tooltip("KeyReceptacle : seul un objet dont le nom contient ce mot l'active (ex. 'Key', 'Lanterne'). Vide = le joueur.")]
    public string requiredItemKeyword = "";
    [Tooltip("PressurePlate : masse minimale (kg) d'un Rigidbody pour enfoncer la plaque. Le joueur l'enfonce toujours.")]
    public float minimumMass = 5f;
    [Tooltip("LeverSwitch : s'active quand le joueur entre dans la zone (en attendant l'interaction XRI du rôle 2).")]
    public bool autoTriggerOnPlayerEnter = true;

    [Header("Animation (Lerp / Slerp)")]
    public float transitionDuration = 1.4f;
    public Vector3 closedLocalPosition;
    public Vector3 openLocalPosition;
    public Vector3 closedLocalEuler;
    public Vector3 openLocalEuler;

    [Header("Événements (interface, audio, gestionnaire d'états...)")]
    public UnityEvent onActivated;
    public UnityEvent onDeactivated;
    [Tooltip("ExitGoalZone : déclenché quand le joueur franchit la sortie déverrouillée.")]
    public UnityEvent onExitReached;

    [Header("État Runtime")]
    public bool isActivated = false;
    public bool exitReached = false;

    private float _animProgress;
    private float _baseLightIntensity = 1.5f;
    private float _noiseOffset;
    private MaterialPropertyBlock _propBlock;
    private readonly HashSet<Collider> _plateContacts = new HashSet<Collider>();

    private void Awake()
    {
        if (movingPart == null) movingPart = transform;
        _propBlock = new MaterialPropertyBlock();
        _noiseOffset = Random.Range(0f, 100f);
        _animProgress = isActivated ? 1f : 0f;

        if (associatedLight != null)
            _baseLightIntensity = associatedLight.intensity;

        UpdateVisualIndicator(isActivated);
    }

    private void Update()
    {
        // 1. Néon défectueux (culs-de-sac) : bruit de Perlin
        if (role == InteractableRole.FlickeringLight)
        {
            if (associatedLight == null) return;
            float noise = Mathf.PerlinNoise(Time.time * 6.5f, _noiseOffset);
            float targetIntensity = (noise > 0.35f) ? _baseLightIntensity : _baseLightIntensity * 0.15f;
            associatedLight.intensity = Mathf.Lerp(associatedLight.intensity, targetIntensity, Time.deltaTime * 18f);
            return;
        }

        if (role == InteractableRole.SpawnPointZone || role == InteractableRole.ExitGoalZone ||
            role == InteractableRole.KillZone || role == InteractableRole.RoomVolume)
            return;

        // 2. Interpolation fluide (SmoothStep) pour portes, grilles, leviers, plaques
        float target = isActivated ? 1f : 0f;
        if (Mathf.Approximately(_animProgress, target)) return;

        float step = Time.deltaTime / Mathf.Max(0.01f, transitionDuration);
        _animProgress = Mathf.MoveTowards(_animProgress, target, step);
        float t = Mathf.SmoothStep(0f, 1f, _animProgress);

        switch (role)
        {
            case InteractableRole.SlidingDoor:
            case InteractableRole.PressurePlate:
            case InteractableRole.KeyReceptacle:
                movingPart.localPosition = Vector3.Lerp(closedLocalPosition, openLocalPosition, t);
                break;
            case InteractableRole.PivotingDoor:
            case InteractableRole.LeverSwitch:
                movingPart.localRotation = Quaternion.Slerp(Quaternion.Euler(closedLocalEuler), Quaternion.Euler(openLocalEuler), t);
                break;
        }
    }

    private void FixedUpdate()
    {
        // Un objet détruit/désactivé ne déclenche pas OnTriggerExit : on nettoie la liste de la plaque
        if (role != InteractableRole.PressurePlate || _plateContacts.Count == 0) return;
        int removed = _plateContacts.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
        if (removed > 0) SetState(_plateContacts.Count > 0);
    }

    [ContextMenu("Tester Activation / Désactivation")]
    public void ToggleActivation()
    {
        SetState(!isActivated);
    }

    public void SetState(bool activeState)
    {
        if (isActivated == activeState) return;
        isActivated = activeState;

        UpdateVisualIndicator(isActivated);

        if (spatialAudioSource != null && spatialAudioSource.clip != null)
        {
            spatialAudioSource.pitch = isActivated ? 1.05f : 0.85f;
            spatialAudioSource.Play();
        }

        if (isActivated) onActivated?.Invoke();
        else onDeactivated?.Invoke();

        // Propagation à la porte / grille / sortie liée
        if (linkedTarget != null)
            linkedTarget.SetState(isActivated);

        Debug.Log($"[Labyrinthe - {zoneIdentifier}] '{gameObject.name}' -> {(isActivated ? "ACTIVÉ / OUVERT" : "FERMÉ")}");
    }

    private void OnTriggerEnter(Collider other)
    {
        switch (role)
        {
            case InteractableRole.KillZone:
                HandleFall(other);
                break;

            case InteractableRole.ExitGoalZone:
                if (!IsPlayer(other) || exitReached) break;
                if (!isActivated)
                {
                    LabyrinthProgress progress = FindAnyObjectByType<LabyrinthProgress>();
                    string missing = progress != null ? progress.DescribeMissing() : "déposez la lanterne sur l'autel";
                    Debug.Log($"[Labyrinthe - {zoneIdentifier}] Sortie verrouillée. Il manque : {missing}");
                    break;
                }
                exitReached = true;
                onExitReached?.Invoke();
                Debug.Log($"<color=green>[Labyrinthe] SORTIE ATTEINTE ! Temps : {Time.timeSinceLevelLoad:F1}s</color>");
                break;

            case InteractableRole.PressurePlate:
                if (CountsOnPlate(other))
                {
                    _plateContacts.Add(other);
                    SetState(true);
                }
                break;

            case InteractableRole.KeyReceptacle:
                if (MatchesRequiredItem(other)) SetState(true);
                break;

            case InteractableRole.LeverSwitch:
                if (autoTriggerOnPlayerEnter && IsPlayer(other)) SetState(true);
                break;

            case InteractableRole.RoomVolume:
                if (IsPlayer(other)) SetState(true); // reste activé : la salle compte comme traversée
                break;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (role != InteractableRole.PressurePlate) return;
        if (_plateContacts.Remove(other))
            SetState(_plateContacts.Count > 0); // grille D3 à maintien de charge : se referme si la plaque est libérée
    }

    // ------------------------------------------------------------------------
    private static bool IsPlayer(Collider other)
    {
        return other.GetComponentInParent<CharacterController>() != null || other.CompareTag("Player");
    }

    private bool CountsOnPlate(Collider other)
    {
        if (IsPlayer(other)) return true;
        Rigidbody rb = other.attachedRigidbody;
        return rb != null && rb.mass >= minimumMass;
    }

    private bool MatchesRequiredItem(Collider other)
    {
        if (string.IsNullOrEmpty(requiredItemKeyword)) return IsPlayer(other);
        Transform item = other.attachedRigidbody != null ? other.attachedRigidbody.transform : other.transform;
        return item.name.IndexOf(requiredItemKeyword, System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // Chute dans la fosse : le joueur revient au checkpoint, un objet physique (lanterne, pierre...) aussi
    private void HandleFall(Collider other)
    {
        Vector3 targetPos = respawnPoint != null ? respawnPoint.position : transform.position + Vector3.up * 6f;

        CharacterController cc = other.GetComponentInParent<CharacterController>();
        if (cc != null)
        {
            Transform playerRoot = cc.transform;
            Quaternion targetRot = respawnPoint != null ? respawnPoint.rotation : playerRoot.rotation;
            // Pose le bas de la capsule sur le sol, que le pivot soit au sol (XR Origin) ou au centre (contrôleur PC)
            float lift = cc.height * 0.5f - cc.center.y + cc.skinWidth;
            cc.enabled = false; // obligatoire pour téléporter un CharacterController
            playerRoot.SetPositionAndRotation(targetPos + Vector3.up * lift, targetRot);
            cc.enabled = true;
            Debug.Log($"[Labyrinthe - {zoneIdentifier}] Chute du joueur -> retour au checkpoint.");
            return;
        }

        Rigidbody rb = other.attachedRigidbody;
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = targetPos + Vector3.up * 1.0f;
            rb.transform.position = rb.position;
            Debug.Log($"[Labyrinthe - {zoneIdentifier}] Objet '{rb.name}' tombé -> replacé au checkpoint.");
        }
    }

    private void UpdateVisualIndicator(bool active)
    {
        Color stateColor = active ? new Color(0.1f, 0.9f, 0.2f) : new Color(0.95f, 0.15f, 0.1f);

        if (statusIndicatorRenderer != null)
        {
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
            statusIndicatorRenderer.GetPropertyBlock(_propBlock);
            _propBlock.SetColor("_BaseColor", stateColor);
            _propBlock.SetColor("_EmissionColor", stateColor * 2.0f);
            statusIndicatorRenderer.SetPropertyBlock(_propBlock);
        }

        if (associatedLight == null || role == InteractableRole.FlickeringLight) return;

        if (role == InteractableRole.ExitGoalZone)
            associatedLight.enabled = active; // balise verte allumée seulement une fois la sortie déverrouillée
        else
            associatedLight.color = stateColor;
    }

    private void OnDrawGizmos()
    {
        switch (role)
        {
            case InteractableRole.SpawnPointZone:
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.5f);
                Gizmos.DrawRay(transform.position + Vector3.up * 0.5f, transform.forward * 1.5f);
                break;
            case InteractableRole.ExitGoalZone:
                Gizmos.color = Color.green;
                Gizmos.DrawWireCube(transform.position + Vector3.up * 1.1f, new Vector3(1.8f, 2.2f, 1.8f));
                break;
            case InteractableRole.RoomVolume:
                BoxCollider box = GetComponent<BoxCollider>();
                if (box == null) break;
                Gizmos.color = isActivated ? new Color(0.2f, 1f, 0.3f, 0.6f) : new Color(1f, 0.6f, 0.1f, 0.6f);
                Gizmos.DrawWireCube(transform.TransformPoint(box.center), box.size);
                break;
            case InteractableRole.KillZone:
                Gizmos.color = Color.red;
                Gizmos.DrawWireCube(transform.position, new Vector3(2.4f, 1.5f, 2.4f));
                if (respawnPoint != null) Gizmos.DrawLine(transform.position, respawnPoint.position);
                break;
            default:
                if (linkedTarget != null)
                {
                    Gizmos.color = isActivated ? Color.green : Color.yellow;
                    Gizmos.DrawLine(transform.position, linkedTarget.transform.position);
                }
                break;
        }
    }
}
