using UnityEngine;

/// <summary>
/// Assombrit l'écran quand la tête du joueur entre dans un mur
/// ou passe de l'autre côté. L'écran reste noir jusqu'à ce que
/// le joueur revienne du bon côté.
/// À mettre sur la Main Camera du XR Origin (XR Rig).
/// </summary>
[RequireComponent(typeof(Camera))]
public class HeadCollisionFade : MonoBehaviour
{
    [Tooltip("Layers considérés comme des murs (walls).")]
    [SerializeField] private LayerMask wallLayers;

    [Tooltip("Rayon approximatif de la tête, en mètres.")]
    [SerializeField] private float headRadius = 0.15f;

    [Tooltip("CanvasGroup de l'écran noir placé devant la caméra.")]
    [SerializeField] private CanvasGroup fadeCanvas;

    [Tooltip("Vitesse du fondu.")]
    [SerializeField] private float fadeSpeed = 6f;

    [Tooltip("Au-delà de cette distance en une image, on considère que c'est une téléportation ou un respawn.")]
    [SerializeField] private float teleportThreshold = 1f;

    [Header("Debug (lecture seule, pendant le Play)")]
    [SerializeField] private bool dbgTeteDansMur;
    [SerializeField] private bool dbgMurTraverse;
    [SerializeField] private string dbgObjetLePlusProche;

    private Vector3 lastValidHeadPosition;
    private bool initialized;

    private void Start()
    {
        if (fadeCanvas != null)
        {
            fadeCanvas.alpha = 0f;
            fadeCanvas.blocksRaycasts = false;
            fadeCanvas.interactable = false;
        }
    }

    private void Update()
    {
        if (fadeCanvas == null) return;

        Vector3 head = transform.position;

        if (!initialized)
        {
            lastValidHeadPosition = head;
            initialized = true;
        }

        bool overlapping = Physics.CheckSphere(
            head, headRadius, wallLayers, QueryTriggerInteraction.Ignore);

        bool crossedWall = Physics.Linecast(
            lastValidHeadPosition, head, wallLayers, QueryTriggerInteraction.Ignore);

        if (!overlapping && Vector3.Distance(lastValidHeadPosition, head) > teleportThreshold)
        {
            crossedWall = false;
        }

        bool headBlocked = overlapping || crossedWall;

        if (!headBlocked)
        {
            lastValidHeadPosition = head;
        }

        float target = headBlocked ? 1f : 0f;
        fadeCanvas.alpha = Mathf.MoveTowards(fadeCanvas.alpha, target, fadeSpeed * Time.deltaTime);

        UpdateDebug(head, overlapping, crossedWall);
    }

    // Affiche dans l'Inspector ce que le script détecte autour de la tête (tous layers confondus)
    private void UpdateDebug(Vector3 head, bool overlapping, bool crossedWall)
    {
        dbgTeteDansMur = overlapping;
        dbgMurTraverse = crossedWall;

        Collider[] nearby = Physics.OverlapSphere(head, 0.5f, ~0, QueryTriggerInteraction.Ignore);
        dbgObjetLePlusProche = "aucun objet à moins de 50 cm";
        foreach (Collider c in nearby)
        {
            if (c.transform.IsChildOf(transform.root)) continue; // ignorer le joueur lui-même
            dbgObjetLePlusProche = c.name + "  (layer : " + LayerMask.LayerToName(c.gameObject.layer) + ")";
            break;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, headRadius);

        if (initialized)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(lastValidHeadPosition, headRadius);
        }
    }
}