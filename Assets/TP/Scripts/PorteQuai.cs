using Unity.Netcode;
using UnityEngine;

// TP1 - A5. Porte du quai.
// Même schéma que MachineReseau (TD2 B2) et la lampe (TD1 V-B2) :
// - l'état (ouverte / fermée) est une NetworkVariable que seul le serveur modifie ;
// - le bouton appelle une méthode publique qui envoie une demande au serveur (RPC) ;
// - chaque PC anime la porte localement à partir de l'état reçu (pas de NetworkTransform).
public class PorteQuai : NetworkBehaviour
{
    public NetworkVariable<bool> Ouverte = new(false);

    [SerializeField] Transform[] panneaux;         // les panneaux de la porte qui montent
    [SerializeField] float hauteurOuverture = 3f;  // en mètres
    [SerializeField] float vitesse = 1.5f;         // en m/s

    Vector3[] positionsFermees;

    void Awake()
    {
        positionsFermees = new Vector3[panneaux.Length];
        for (int i = 0; i < panneaux.Length; i++)
            positionsFermees[i] = panneaux[i].localPosition;
    }

    public override void OnNetworkSpawn()
    {
        // Retardataire : on se place directement dans l'état courant (comme MachineReseau)
        if (Ouverte.Value)
            for (int i = 0; i < panneaux.Length; i++)
                panneaux[i].localPosition = positionsFermees[i] + Vector3.up * hauteurOuverture;
    }

    // Appelé par le bouton (événement Select Entered du XR Simple Interactable)
    public void BoutonPresse() => BasculerRpc();

    [Rpc(SendTo.Server)]
    void BasculerRpc(RpcParams p = default)
    {
        Ouverte.Value = !Ouverte.Value;
        Debug.Log($"Porte {(Ouverte.Value ? "ouverte" : "fermée")} par le client {p.Receive.SenderClientId}");
    }

    // Animation locale, dérivée de l'état réseau
    void Update()
    {
        Vector3 decalage = Ouverte.Value ? Vector3.up * hauteurOuverture : Vector3.zero;
        for (int i = 0; i < panneaux.Length; i++)
            panneaux[i].localPosition = Vector3.MoveTowards(panneaux[i].localPosition,
                positionsFermees[i] + decalage, vitesse * Time.deltaTime);
    }
}
