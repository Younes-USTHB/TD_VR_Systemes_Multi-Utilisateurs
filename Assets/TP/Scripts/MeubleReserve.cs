using System.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using XRMultiplayer;

// TP1 - B4. Meuble mobile (palette, table) que seul le chef d'atelier peut déplacer.
// À poser sur Palette_Mobile et Table_Mobile : en l'ajoutant dans l'éditeur, il règle tout seul
// le Rigidbody, l'XR Grab Interactable, un collider et le Network Transform (voir Reset).
//  - Côté client (confort) : l'XR Grab Interactable n'est actif que pour le chef.
//  - Côté serveur (règle) : à la saisie, le client DEMANDE la propriété ; le serveur ne la donne
//    (ChangeOwnership) qu'au chef. Au lâcher, le meuble revient au serveur.
// Le Network Transform est en autorité Owner : c'est le propriétaire (le serveur, ou le chef
// pendant qu'il porte le meuble) qui envoie la position aux autres.
[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(XRGrabInteractable))]
public class MeubleReserve : NetworkBehaviour
{
    [SerializeField, Tooltip("Délai (s) avant de rendre le meuble au serveur après le lâcher.")]
    float delaiRetourServeur = 0.3f;

    XRGrabInteractable saisie;
    float hauteurSol;

    // Appelé par Unity quand on ajoute le composant dans l'éditeur : configuration automatique
    void Reset()
    {
        var rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;     // un meuble ne tombe pas et ne se fait pas pousser
        rb.useGravity = false;

        var grab = GetComponent<XRGrabInteractable>();
        grab.movementType = XRBaseInteractable.MovementType.Kinematic;
        grab.throwOnDetach = false;

        // Le pack n'a pas de collider sur ses meubles : une boîte autour des maillages
        if (GetComponentInChildren<Collider>() == null) AjouterBoite();

        // Le propriétaire (serveur, ou chef pendant la saisie) envoie la position
        var nt = GetComponent<NetworkTransform>();
        if (nt != null) nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;

        // Si le chef se déconnecte en portant le meuble, le meuble ne doit pas disparaître
        GetComponent<NetworkObject>().DontDestroyWithOwner = true;
    }

    void AjouterBoite()
    {
        var rendus = GetComponentsInChildren<Renderer>();
        if (rendus.Length == 0) return;
        Bounds b = rendus[0].bounds;
        foreach (var r in rendus) b.Encapsulate(r.bounds);
        var boite = gameObject.AddComponent<BoxCollider>();
        boite.center = transform.InverseTransformPoint(b.center);
        Vector3 s = transform.lossyScale;
        boite.size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);
    }

    void Awake() => saisie = GetComponent<XRGrabInteractable>();

    void OnEnable()
    {
        saisie.selectEntered.AddListener(Saisi);
        saisie.selectExited.AddListener(Lache);
    }

    void OnDisable()
    {
        saisie.selectEntered.RemoveListener(Saisi);
        saisie.selectExited.RemoveListener(Lache);
    }

    public override void OnNetworkSpawn() => hauteurSol = transform.position.y;

    void Update()
    {
        // Confort : un opérateur ne peut même pas commencer à saisir le meuble
        bool chef = IsSpawned && ProfilJoueur.LocalEstChef;
        if (!saisie.isSelected && saisie.enabled != chef) saisie.enabled = chef;
    }

    void Saisi(SelectEnterEventArgs args) => DemanderSaisieRpc();

    void Lache(SelectExitEventArgs args)
    {
        if (IsOwner)
        {
            // Le meuble reste posé au sol et droit
            Vector3 p = transform.position;
            p.y = hauteurSol;
            transform.SetPositionAndRotation(p, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        }
        RelacherRpc();
    }

    // ---- Serveur : c'est lui qui donne (ou non) la propriété
    [Rpc(SendTo.Server)]
    void DemanderSaisieRpc(RpcParams p = default)
    {
        ulong id = p.Receive.SenderClientId;
        if (ProfilJoueur.EstChef(id))
        {
            if (OwnerClientId != id) NetworkObject.ChangeOwnership(id);
            Debug.Log($"[Meuble] {name} : propriété donnée au chef (client {id}).");
        }
        else
        {
            Debug.Log($"[Meuble] {name} : refus, le client {id} n'est pas chef d'atelier.");
            RefusRpc(RpcTarget.Single(id, RpcTargetUse.Temp));
        }
    }

    [Rpc(SendTo.Server)]
    void RelacherRpc(RpcParams p = default)
    {
        if (OwnerClientId == p.Receive.SenderClientId) StartCoroutine(RendreAuServeur());
    }

    IEnumerator RendreAuServeur()
    {
        yield return new WaitForSeconds(delaiRetourServeur);   // laisse arriver la dernière position
        if (!saisie.isSelected && !IsOwnedByServer) NetworkObject.RemoveOwnership();
    }

    // ---- Client refusé : on le prévient et on annule sa saisie
    [Rpc(SendTo.SpecifiedInParams)]
    void RefusRpc(RpcParams p = default)
    {
        PlayerHudNotification.Instance?.ShowText("Seul le chef d'atelier peut déplacer ce meuble", 3f);
        if (saisie.isSelected)
            saisie.interactionManager.CancelInteractableSelection((IXRSelectInteractable)saisie);
    }
}
