using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Events;

// ============================================================================
// LABYRINTHE D'ÉCHO - Conditions de complétion (v1.0)
// Emplacement : Assets/_Project/Scripts/Runtime/LabyrinthProgress.cs
//
// La sortie ne se déverrouille QUE lorsque tous les objectifs sont remplis :
//  - chaque salle a été traversée (volumes "RoomVolume"),
//  - chaque interaction a été réalisée au moins une fois
//    (serrure, levier, plaque, cylindre, lanterne sur l'autel).
// Chaque objectif a une lampe sur l'arche de sortie : rouge = à faire, vert = fait.
// ============================================================================
public class LabyrinthProgress : MonoBehaviour
{
    [System.Serializable]
    public class Objective
    {
        public string label;
        public LabyrinthInteractable source;
        public Renderer lamp;
        [HideInInspector] public bool done;
    }

    public List<Objective> objectives = new List<Objective>();
    [Tooltip("Zone de sortie déverrouillée quand tout est fait.")]
    public LabyrinthInteractable exitZone;

    [Header("Événements (interface du rôle 3, audio...)")]
    public UnityEvent onAllObjectivesDone;
    [Tooltip("Paramètres : objectifs faits, objectifs au total.")]
    public UnityEvent<int, int> onProgressChanged;

    private MaterialPropertyBlock _mpb;

    private void Start()
    {
        _mpb = new MaterialPropertyBlock();
        foreach (Objective o in objectives)
        {
            SetLamp(o);
            if (o.source == null) continue;
            Objective captured = o;
            o.source.onActivated.AddListener(() => Complete(captured));
            if (o.source.isActivated) Complete(o); // ex. : salle de départ, déjà occupée au lancement
        }
        Debug.Log($"[Progression] {CountDone()}/{objectives.Count} objectifs. Restants : {DescribeMissing()}");
    }

    private void Complete(Objective o)
    {
        if (o.done) return;
        o.done = true;
        SetLamp(o);

        int n = CountDone();
        Debug.Log($"[Progression] OK : {o.label} ({n}/{objectives.Count})");
        onProgressChanged?.Invoke(n, objectives.Count);

        if (n == objectives.Count)
        {
            if (exitZone != null) exitZone.SetState(true);
            onAllObjectivesDone?.Invoke();
            Debug.Log("<color=green>[Progression] Tous les objectifs sont remplis : la sortie est ouverte.</color>");
        }
    }

    public int CountDone()
    {
        int n = 0;
        foreach (Objective o in objectives) if (o.done) n++;
        return n;
    }

    public string DescribeMissing()
    {
        StringBuilder sb = new StringBuilder();
        foreach (Objective o in objectives)
        {
            if (o.done) continue;
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(o.label);
        }
        return sb.Length == 0 ? "aucun" : sb.ToString();
    }

    private void SetLamp(Objective o)
    {
        if (o.lamp == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        Color c = o.done ? new Color(0.1f, 0.9f, 0.2f) : new Color(0.95f, 0.15f, 0.1f);
        o.lamp.GetPropertyBlock(_mpb);
        _mpb.SetColor("_BaseColor", c);
        _mpb.SetColor("_EmissionColor", c * 2f);
        o.lamp.SetPropertyBlock(_mpb);
    }
}
