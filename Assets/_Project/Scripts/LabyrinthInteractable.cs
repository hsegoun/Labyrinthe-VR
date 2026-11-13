using UnityEngine;

// ============================================================================
// LABYRINTHE D'ÉCHO - Composant runtime de l'environnement (v0.1)
// Emplacement : Assets/_Project/Scripts/Runtime/LabyrinthInteractable.cs
// (le nom du fichier DOIT être identique au nom de la classe)
//
// v0.1 : rôles d'environnement seulement (spawn, néon défectueux, fosse).
// Les rôles de mécanisme (portes, levier, plaque, réceptacles, sortie) arrivent en v0.2.
// Les valeurs de l'enum sont fixées dès maintenant pour rester compatibles avec la v0.2.
// ============================================================================
public enum InteractableRole
{
    SpawnPointZone = 6,
    FlickeringLight = 7,
    KillZone = 8 // Fosse : renvoie le joueur (ou l'objet tombé) au checkpoint
}

[DisallowMultipleComponent]
public class LabyrinthInteractable : MonoBehaviour
{
    [Header("Configuration du Rôle")]
    public InteractableRole role = InteractableRole.SpawnPointZone;
    public string zoneIdentifier = "Zone_1";

    [Header("Liaisons")]
    public Light associatedLight;
    [Tooltip("KillZone : point de réapparition après une chute.")]
    public Transform respawnPoint;

    private float _baseLightIntensity = 1.5f;
    private float _noiseOffset;

    private void Awake()
    {
        _noiseOffset = Random.Range(0f, 100f);
        if (associatedLight != null) _baseLightIntensity = associatedLight.intensity;
    }

    private void Update()
    {
        // Néon défectueux (culs-de-sac) : bruit de Perlin
        if (role != InteractableRole.FlickeringLight || associatedLight == null) return;
        float noise = Mathf.PerlinNoise(Time.time * 6.5f, _noiseOffset);
        float target = noise > 0.35f ? _baseLightIntensity : _baseLightIntensity * 0.15f;
        associatedLight.intensity = Mathf.Lerp(associatedLight.intensity, target, Time.deltaTime * 18f);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (role == InteractableRole.KillZone) HandleFall(other);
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
            float lift = cc.height * 0.5f - cc.center.y + cc.skinWidth; // bas de la capsule posé sur le sol
            cc.enabled = false;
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

    private void OnDrawGizmos()
    {
        if (role == InteractableRole.SpawnPointZone)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.5f);
            Gizmos.DrawRay(transform.position + Vector3.up * 0.5f, transform.forward * 1.5f);
        }
        else if (role == InteractableRole.KillZone)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(transform.position, new Vector3(2.4f, 1.5f, 2.4f));
            if (respawnPoint != null) Gizmos.DrawLine(transform.position, respawnPoint.position);
        }
    }
}
