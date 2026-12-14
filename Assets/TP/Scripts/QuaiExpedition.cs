using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using XRMultiplayer;

// TP1 - B4. Quai d'expédition : on pose des colis sur le plateau, le chef valide l'expédition.
// À poser sur un objet vide « Quai_Expedition » : en l'ajoutant dans l'éditeur, il crée tout seul
// le plateau, le bouton « Valider » et l'afficheur du compteur (voir Reset).
//  - Le bouton envoie une demande au serveur (RPC). Le SERVEUR vérifie que le demandeur est chef :
//    sinon il refuse et prévient ce joueur seul.
//  - Si c'est le chef, le serveur fait disparaître (Despawn) les colis posés sur le plateau et
//    incrémente le compteur, une NetworkVariable<int> que tous les PC affichent.
[RequireComponent(typeof(NetworkObject))]
public class QuaiExpedition : NetworkBehaviour
{
    [SerializeField] Transform plateau;
    [SerializeField] XRSimpleInteractable boutonValider;
    [SerializeField] TextMeshPro afficheur;
    [SerializeField, Tooltip("Hauteur (m) du volume contrôlé au-dessus du plateau.")]
    float hauteurZone = 1.2f;
    [SerializeField, Tooltip("Écrit dans la Console chaque objet trouvé sur le plateau (pour le débogage).")]
    bool afficherDetail = true;

    // Écriture serveur seul, lecture par tous ; un retardataire reçoit la valeur courante
    public NetworkVariable<int> ColisExpedies = new(0);

    // Appelé par Unity quand on ajoute le composant dans l'éditeur : crée plateau, bouton, afficheur
    void Reset()
    {
        var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
        p.name = "Plateau";
        p.transform.SetParent(transform, false);
        p.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        p.transform.localScale = new Vector3(2f, 0.1f, 2f);
        plateau = p.transform;

        var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        b.name = "Bouton_Valider";
        b.transform.SetParent(transform, false);
        b.transform.localPosition = new Vector3(1.4f, 1f, 0f);
        b.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f);
        boutonValider = b.AddComponent<XRSimpleInteractable>();

        var t = new GameObject("Compteur");
        t.transform.SetParent(transform, false);
        t.transform.localPosition = new Vector3(0f, 1.8f, 0f);
        afficheur = t.AddComponent<TextMeshPro>();
        afficheur.fontSize = 3f;
        afficheur.alignment = TextAlignmentOptions.Center;
        afficheur.rectTransform.sizeDelta = new Vector2(4f, 0.6f);
        afficheur.text = "Colis expédiés : 0";
    }

    void OnEnable()
    {
        if (boutonValider != null) boutonValider.selectEntered.AddListener(Appui);
    }

    void OnDisable()
    {
        if (boutonValider != null) boutonValider.selectEntered.RemoveListener(Appui);
    }

    public override void OnNetworkSpawn()
    {
        ColisExpedies.OnValueChanged += (_, n) => Afficher(n);
        Afficher(ColisExpedies.Value);
    }

    void Afficher(int n)
    {
        if (afficheur != null) afficheur.text = $"Colis expédiés : {n}";
    }

    void LateUpdate()
    {
        // L'afficheur fait face au joueur de ce PC
        var cam = Camera.main;
        if (cam != null && afficheur != null)
            afficheur.transform.rotation =
                Quaternion.LookRotation(afficheur.transform.position - cam.transform.position);
    }

    // Raccourci de test : en Play, clic droit sur ce composant > « Tester la validation »
    [ContextMenu("Tester la validation")]
    void TesterValidation() => Appui(null);

    // Client : on ne fait que demander
    void Appui(SelectEnterEventArgs args)
    {
        if (IsSpawned) ValiderRpc();
    }

    // Serveur : c'est lui qui vérifie le profil et agit
    [Rpc(SendTo.Server)]
    void ValiderRpc(RpcParams p = default)
    {
        ulong id = p.Receive.SenderClientId;
        if (!ProfilJoueur.EstChef(id))
        {
            Debug.Log($"[Expédition] Refus : le client {id} n'est pas chef d'atelier.");
            RefusRpc(RpcTarget.Single(id, RpcTargetUse.Temp));
            return;
        }

        // Les colis posés sur le plateau : objets réseau dans le volume au-dessus de lui
        Vector3 centre = plateau.position + Vector3.up * (plateau.lossyScale.y / 2f + hauteurZone / 2f);
        Vector3 demiTaille = new(plateau.lossyScale.x / 2f, hauteurZone / 2f, plateau.lossyScale.z / 2f);
        Physics.SyncTransforms();   // prend en compte un objet déplacé à la main dans l'éditeur
        var colis = new HashSet<NetworkObject>();
        var trouves = Physics.OverlapBox(centre, demiTaille, plateau.rotation, ~0, QueryTriggerInteraction.Collide);
        foreach (var c in trouves)
        {
            var no = c.GetComponentInParent<NetworkObject>();
            string raison =
                no == null ? "pas d'objet réseau" :
                !no.IsSpawned ? "pas spawné" :
                no == NetworkObject ? "le quai lui-même" :
                no.IsPlayerObject ? "un joueur" :
                no.GetComponent<MeubleReserve>() != null ? "un meuble" :                       // on n'expédie pas les meubles
                no.GetComponentInChildren<XRBaseInteractable>() == null ? "décor réseau" :    // ni la porte…
                null;
            if (afficherDetail) Debug.Log($"[Expédition]   {c.name} ({no?.name}) : {raison ?? "colis"}");
            if (raison == null) colis.Add(no);
        }
        if (afficherDetail)
            Debug.Log($"[Expédition] Zone {centre} ± {demiTaille} : {trouves.Length} collider(s) trouvé(s).");

        foreach (var no in colis) no.Despawn(true);
        ColisExpedies.Value += colis.Count;
        Debug.Log($"[Expédition] Le chef (client {id}) valide : {colis.Count} colis expédié(s), " +
                  $"total {ColisExpedies.Value}.");
        ConfirmationRpc(colis.Count, RpcTarget.Single(id, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams)]
    void RefusRpc(RpcParams p = default) =>
        PlayerHudNotification.Instance?.ShowText("Seul le chef d'atelier peut valider une expédition", 3f);

    [Rpc(SendTo.SpecifiedInParams)]
    void ConfirmationRpc(int nombre, RpcParams p = default) =>
        PlayerHudNotification.Instance?.ShowText(
            nombre == 0 ? "Aucun colis sur le quai d'expédition" : $"{nombre} colis expédié(s)", 3f);

    void OnDrawGizmosSelected()
    {
        if (plateau == null) return;
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.3f);
        Vector3 centre = plateau.position + Vector3.up * (plateau.lossyScale.y / 2f + hauteurZone / 2f);
        Gizmos.DrawCube(centre, new Vector3(plateau.lossyScale.x, hauteurZone, plateau.lossyScale.z));
    }
}
