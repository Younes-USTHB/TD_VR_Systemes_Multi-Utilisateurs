using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using XRMultiplayer;

// TP1 - B1. Profil du joueur : chef d'atelier ou opérateur.
// Script posé sur le prefab XRI_Network_Player_Avatar (un exemplaire par joueur connecté).
// - L'état est une NetworkVariable<Profil> : tout le monde la lit, seul le serveur l'écrit.
// - Le client DEMANDE un profil par RPC ; le SERVEUR décide (il refuse un second chef).
public enum Profil : byte
{
    Aucun,
    ChefAtelier,
    Operateur
}

public class ProfilJoueur : NetworkBehaviour
{
    // Écriture serveur seul (valeur par défaut des NetworkVariable)
    public NetworkVariable<Profil> ProfilActuel = new(Profil.Aucun);

    // Le ProfilJoueur du joueur de CE PC (pratique pour les boutons)
    public static ProfilJoueur Local { get; private set; }

    [Header("B2 - Signe distinctif")]
    [SerializeField, Tooltip("Tête de l'avatar : le casque de chantier y est accroché.")]
    Transform tete;
    [SerializeField] Color couleurChef = new(0.85f, 0.1f, 0.1f);       // casque rouge
    [SerializeField] Color couleurOperateur = new(1f, 0.8f, 0.05f);    // casque jaune

    Renderer casque;
    PlayerNameTag etiquetteNom;

    public override void OnNetworkSpawn()
    {
        if (IsOwner) Local = this;
        ProfilActuel.OnValueChanged += ProfilChange;
        AppliquerVisuel(ProfilActuel.Value);   // retardataire : on affiche tout de suite le profil courant
    }

    public override void OnNetworkDespawn()
    {
        ProfilActuel.OnValueChanged -= ProfilChange;
        if (Local == this) Local = null;
    }

    // Appelé côté client (par BoutonProfil) : on ne fait que demander.
    public void Demander(Profil profil)
    {
        if (IsOwner) DemanderProfilRpc(profil);
    }

    [Rpc(SendTo.Server)]
    void DemanderProfilRpc(Profil demande, RpcParams p = default)
    {
        // Un joueur ne peut choisir que SON profil
        if (p.Receive.SenderClientId != OwnerClientId) return;

        if (demande == Profil.ChefAtelier && ChefDejaPris())
        {
            Debug.Log($"[Profil] Refus : le client {OwnerClientId} demande chef, mais il y en a déjà un.");
            RefusRpc();
            return;
        }

        ProfilActuel.Value = demande;
        Debug.Log($"[Profil] Le client {OwnerClientId} est maintenant {demande}.");
    }

    // Serveur : un AUTRE joueur connecté est-il déjà chef d'atelier ?
    // (un chef qui se déconnecte disparaît de la liste : le rôle redevient libre)
    bool ChefDejaPris()
    {
        foreach (var client in NetworkManager.ConnectedClientsList)
        {
            if (client.PlayerObject == null || client.ClientId == OwnerClientId) continue;
            var autre = client.PlayerObject.GetComponent<ProfilJoueur>();
            if (autre != null && autre.ProfilActuel.Value == Profil.ChefAtelier) return true;
        }
        return false;
    }

    // Le serveur prévient seulement le joueur qui a demandé
    [Rpc(SendTo.Owner)]
    void RefusRpc()
    {
        PlayerHudNotification.Instance?.ShowText("Il y a déjà un chef d'atelier", 3f);
    }

    // Appelé sur TOUS les PC quand la NetworkVariable change
    void ProfilChange(Profil ancien, Profil nouveau)
    {
        if (IsOwner)
            PlayerHudNotification.Instance?.ShowText($"Profil : {Nom(nouveau)}", 3f);
        AppliquerVisuel(nouveau);
    }

    // B2 : casque de chantier coloré + profil dans l'étiquette de nom.
    // Purement local : chaque PC le calcule à partir de la NetworkVariable reçue.
    void AppliquerVisuel(Profil profil)
    {
        // Casque (pas sur son propre avatar : il gênerait la vue)
        if (!IsOwner && tete != null)
        {
            if (casque == null) casque = CreerCasque();
            casque.gameObject.SetActive(profil != Profil.Aucun);
            casque.material.color = profil == Profil.ChefAtelier ? couleurChef : couleurOperateur;
        }

        // Étiquette de nom (elle peut ne pas exister encore : LateUpdate réessaie)
        TrouverEtiquette();
        etiquetteNom?.DefinirSuffixe(profil == Profil.Aucun ? "" : $" ({Nom(profil)})");
    }

    Renderer CreerCasque()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "CasqueChantier";
        Destroy(go.GetComponent<Collider>());          // décor seulement, ne doit rien bloquer
        go.transform.SetParent(tete, false);
        go.transform.localPosition = new Vector3(0f, 0.11f, 0f);
        go.transform.localScale = new Vector3(0.24f, 0.13f, 0.27f);
        return go.GetComponent<Renderer>();
    }

    void TrouverEtiquette()
    {
        if (etiquetteNom != null) return;
        foreach (var tag in FindObjectsByType<PlayerNameTag>(FindObjectsSortMode.None))
            if (tag.playerId == OwnerClientId) { etiquetteNom = tag; break; }
    }

    void LateUpdate()
    {
        // L'étiquette de nom est créée par le template après le spawn : on la rattrape
        if (IsSpawned && etiquetteNom == null && ProfilActuel.Value != Profil.Aucun)
        {
            TrouverEtiquette();
            etiquetteNom?.DefinirSuffixe($" ({Nom(ProfilActuel.Value)})");
        }
    }

    // ---------------------------------------------------------------- B4
    // Serveur : le client clientId est-il chef d'atelier ? (sert aux actions réservées)
    public static bool EstChef(ulong clientId)
    {
        var reseau = NetworkManager.Singleton;
        if (reseau == null || !reseau.IsServer) return false;
        if (!reseau.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject == null) return false;
        var profil = client.PlayerObject.GetComponent<ProfilJoueur>();
        return profil != null && profil.ProfilActuel.Value == Profil.ChefAtelier;
    }

    // Client : le joueur de CE PC est-il chef ? (confort uniquement, la règle reste au serveur)
    public static bool LocalEstChef =>
        Local != null && Local.ProfilActuel.Value == Profil.ChefAtelier;

    // ---------------------------------------------------------------- B3
    // Position du joueur vue par le serveur (la tête suit le casque, synchronisée par le template)
    public Vector3 PositionJoueur => tete != null ? tete.position : transform.position;

    // Appelé par le SERVEUR (ZoneReservee) : seul le PC du joueur peut déplacer son XR Origin,
    // donc le serveur lui envoie l'ordre de revenir à l'entrée de la zone.
    public void RenvoyerHorsZone(Vector3 position, Quaternion rotation, string zone)
    {
        if (IsServer) RenvoyerRpc(position, rotation, new FixedString128Bytes(zone));
    }

    [Rpc(SendTo.Owner)]
    void RenvoyerRpc(Vector3 position, Quaternion rotation, FixedString128Bytes zone)
    {
        PlayerHudNotification.Instance?.ShowText($"Zone réservée au chef d'atelier : {zone}", 3f);
        var teleport = FindAnyObjectByType<TeleportationProvider>();
        if (teleport == null) return;
        teleport.QueueTeleportRequest(new TeleportRequest
        {
            destinationPosition = position,
            destinationRotation = rotation,
            matchOrientation = MatchOrientation.TargetUpAndForward
        });
    }

    public static string Nom(Profil profil) => profil switch
    {
        Profil.ChefAtelier => "Chef d'atelier",
        Profil.Operateur => "Opérateur",
        _ => "Aucun"
    };
}
