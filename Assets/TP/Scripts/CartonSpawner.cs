using Unity.Netcode;
using UnityEngine;

// TP1 - A3. Bouton du quai de réception : fait apparaître un carton.
// Même schéma que MachineReseau (TD2 B2) et la lampe (TD1 V-B2) :
// le bouton appelle une méthode publique, qui envoie une demande au serveur par RPC ;
// c'est le serveur qui agit (ici : Instantiate + Spawn).
// Note (sujet v2) : le template (v2.1+) fournit aussi un NetworkInteractableSpawner
// (Assets/VRMPAssets/Scripts/Network/NetworkInteractableSpawner) ; ce script en est
// une version simplifiée déclenchée par un bouton (le spawner du template, lui, est un
// distributeur qui recrée un objet dès que le précédent est retiré de son emplacement).
public class CartonSpawner : NetworkBehaviour
{
    [SerializeField] NetworkObject prefabCarton;   // Carton_Reseau (dans la liste des prefabs réseau)
    [SerializeField] Transform pointApparition;    // sur le quai de réception

    // Appelé par le bouton (événement Select Entered du XR Simple Interactable)
    public void BoutonPresse() => DemanderCartonRpc();

    [Rpc(SendTo.Server)]
    void DemanderCartonRpc(RpcParams p = default)
    {
        var carton = Instantiate(prefabCarton, pointApparition.position, pointApparition.rotation);
        carton.Spawn();
        Debug.Log($"Carton créé par le serveur, demandé par le client {p.Receive.SenderClientId}");
    }
}
