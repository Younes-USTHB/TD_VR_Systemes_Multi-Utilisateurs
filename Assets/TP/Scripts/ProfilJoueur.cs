using Unity.Netcode;
using UnityEngine;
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

    public override void OnNetworkSpawn()
    {
        if (IsOwner) Local = this;
        ProfilActuel.OnValueChanged += ProfilChange;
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

    void ProfilChange(Profil ancien, Profil nouveau)
    {
        if (IsOwner)
            PlayerHudNotification.Instance?.ShowText($"Profil : {Nom(nouveau)}", 3f);
    }

    public static string Nom(Profil profil) => profil switch
    {
        Profil.ChefAtelier => "Chef d'atelier",
        Profil.Operateur => "Opérateur",
        _ => "Aucun"
    };
}
