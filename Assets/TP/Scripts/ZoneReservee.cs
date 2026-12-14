using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// TP1 - B3. Zone réservée au chef d'atelier (bureau du chef, stockage haut).
// À poser sur une dalle de sol (cube aplati) qui porte un BoxCollider et une Teleportation Area.
// La dalle est un peu au-dessus du sol de l'usine : le rayon de téléportation la touche en premier.
//  - Côté client (confort) : la Teleportation Area n'est active que si le joueur local est chef.
//    Désactivée, la dalle bloque le rayon : un opérateur ne peut pas viser la zone.
//  - Côté serveur (règle) : si un joueur qui n'est pas chef se trouve quand même dans la zone,
//    le serveur l'avertit et le renvoie à l'entrée (ProfilJoueur.RenvoyerHorsZone).
public class ZoneReservee : MonoBehaviour
{
    [SerializeField] string nomZone = "Bureau du chef";
    [SerializeField] TeleportationArea zoneTeleportation;
    [SerializeField, Tooltip("Où renvoyer un joueur entré sans droit (position et orientation).")]
    Transform entree;
    [SerializeField, Tooltip("Hauteur (m) du volume contrôlé au-dessus de la dalle.")]
    float hauteur = 2.5f;
    [SerializeField, Tooltip("Délai (s) avant de renvoyer de nouveau le même joueur.")]
    float delaiRenvoi = 1.5f;

    readonly Dictionary<ulong, float> prochainRenvoi = new();

    void Awake()
    {
        if (zoneTeleportation == null) zoneTeleportation = GetComponent<TeleportationArea>();
    }

    void Update()
    {
        // ---- Côté client : la téléportation vers la zone n'est proposée qu'au chef
        bool estChef = ProfilJoueur.Local != null &&
                       ProfilJoueur.Local.ProfilActuel.Value == Profil.ChefAtelier;
        if (zoneTeleportation != null && zoneTeleportation.enabled != estChef)
            zoneTeleportation.enabled = estChef;

        // ---- Côté serveur : c'est lui qui fait respecter la règle
        var reseau = NetworkManager.Singleton;
        if (reseau == null || !reseau.IsServer || entree == null) return;

        foreach (var client in reseau.ConnectedClientsList)
        {
            if (client.PlayerObject == null) continue;
            var profil = client.PlayerObject.GetComponent<ProfilJoueur>();
            if (profil == null || profil.ProfilActuel.Value == Profil.ChefAtelier) continue;
            if (!Contient(profil.PositionJoueur)) continue;

            prochainRenvoi.TryGetValue(client.ClientId, out float t);
            if (Time.time < t) continue;
            prochainRenvoi[client.ClientId] = Time.time + delaiRenvoi;

            Debug.Log($"[Zone] Le client {client.ClientId} ({ProfilJoueur.Nom(profil.ProfilActuel.Value)}) " +
                      $"est dans « {nomZone} » : renvoyé à l'entrée.");
            profil.RenvoyerHorsZone(entree.position, entree.rotation, nomZone);
        }
    }

    // Le point est-il au-dessus de la dalle, dans la hauteur contrôlée ?
    // La dalle est un cube aplati : dans son repère local, elle va de -0,5 à 0,5 en X et en Z.
    bool Contient(Vector3 positionMonde)
    {
        Vector3 local = transform.InverseTransformPoint(positionMonde);
        if (Mathf.Abs(local.x) > 0.5f || Mathf.Abs(local.z) > 0.5f) return false;
        float dessus = transform.position.y;
        return positionMonde.y >= dessus - 0.5f && positionMonde.y <= dessus + hauteur;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.25f);
        Gizmos.matrix = Matrix4x4.TRS(transform.position + Vector3.up * hauteur / 2f, transform.rotation,
                                      new Vector3(transform.lossyScale.x, hauteur, transform.lossyScale.z));
        Gizmos.DrawCube(Vector3.zero, Vector3.one);
        Gizmos.matrix = Matrix4x4.identity;
        if (entree != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawSphere(entree.position, 0.15f);
            Gizmos.DrawRay(entree.position, entree.forward * 0.6f);
        }
    }
}
